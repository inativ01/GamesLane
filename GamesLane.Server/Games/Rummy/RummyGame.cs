namespace GamesLane.Server.Games.Rummy;

/// <summary>
/// The table and hand of the player to play as they were before one of their changes, to undo it.
/// </summary>
public record RummyDraft(List<List<RummyCard>> Table, List<RummyCard> Hand);

/// <summary>
/// Rummy rules for one game (see <see cref="IRummyGame"/>). <c>shuffle</c> shuffles the cards before each deal, which
/// gives player 0 the first cards, player 1 the next, and so on; in Classic, the next card starts the discard pile; the
/// rest is the deck, drawn from the start (for tests). When the deck runs out in Classic, the discard pile but its top
/// card becomes a new deck, turned over or shuffled (see <see cref="RummyRules.ShuffleDiscards"/>). Player 0 starts the
/// first round, the next player each round after. The table keeps its sets in the order they were made; a valid set is
/// kept in order (see <see cref="RummyCards.TryArrange"/>), a new card goes at the end of an unfinished one.
/// </summary>
public partial class RummyGame : IRummyGame
{
    /// <summary>A new set, as a target of <see cref="TryMove"/>.</summary>
    public const int NewSet = -1;

    /// <summary>The player's hand, as a target of <see cref="TryMove"/>.</summary>
    public const int ToHand = -2;

    private Action<RummyCard[]> _shuffle;
    private readonly List<RummyCard>[] _hands;
    private readonly List<RummyCard> _deck = [];
    private readonly List<RummyCard> _discards = [];
    private List<List<RummyCard>> _table = [];
    private List<List<RummyCard>> _turnTable = [];
    private List<RummyCard> _turnHand = [];
    private readonly List<RummyDraft> _history = [];
    private readonly bool[] _opened;
    private readonly int[] _scores;
    private readonly List<int> _winners = [];
    private List<RummyCard> _lastPlayed = [];
    private readonly DrawnCards<RummyCard> _drawnCards = new();
    private RummyCard? _drawn;
    private bool _tookDiscard;
    private int _starter;
    private int _passes;

    /// <summary>
    /// Deals the first round for <paramref name="players"/> players (2 to the rules' most).
    /// </summary>
    public RummyGame(int players, RummyRules? rules = null, Action<RummyCard[]>? shuffle = null)
    {
        Rules = rules ?? new RummyRules();
        ArgumentOutOfRangeException.ThrowIfLessThan(players, RummyRules.MinPlayers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(players, Rules.MaxPlayers);
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        _hands = [.. Enumerable.Range(0, players).Select(_ => new List<RummyCard>())];
        _opened = new bool[players];
        _scores = new int[players];
        Deal();
    }

    /// <summary>
    /// Gives a game loaded from a save its shuffle again (see the constructor).
    /// </summary>
    internal void Reattach(Action<RummyCard[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <inheritdoc />
    public RummyRules Rules { get; }

    /// <inheritdoc />
    public int Players => _hands.Length;

    /// <inheritdoc />
    public int RoundNumber { get; private set; }

    /// <inheritdoc />
    public RummyPhase Phase { get; private set; }

    /// <inheritdoc />
    public int Turn { get; private set; }

    /// <inheritdoc />
    public int TurnNumber { get; private set; }

    /// <inheritdoc />
    public bool HasDrawn => _drawn is not null;

    /// <inheritdoc />
    public RummyCard? TookDiscard => _tookDiscard ? _drawn : null;

    /// <inheritdoc />
    public IReadOnlyList<RummyCard> DrawnCards(int player) => _drawnCards.Of(player);

    /// <inheritdoc />
    public IReadOnlyList<IReadOnlyList<RummyCard>> Table => _table;

    /// <inheritdoc />
    public bool HasChanges =>
        !_hands[Turn].ToHashSet().SetEquals(_turnHand) || _table.Count != _turnTable.Count
        || _table.Zip(_turnTable).Any(sets => !sets.First.ToHashSet().SetEquals(sets.Second));

    /// <inheritdoc />
    public bool CanUndo => _history.Count > 0;

    /// <inheritdoc />
    public IReadOnlyList<RummyCard> Played => Phase == RummyPhase.Playing ? [.. _turnHand.Except(_hands[Turn])] : [];

    /// <inheritdoc />
    public int DraftValue
    {
        get
        {
            var played = Played.ToHashSet();
            return _table.Where(set => set.All(played.Contains))
                .Sum(set => RummyCards.TryArrange(set, Rules.Values, Rules.AceHigh, out _, out var value) ? value : 0);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<RummyCard> LastPlayed => _lastPlayed;

    /// <inheritdoc />
    public int DeckCount => _deck.Count;

    /// <inheritdoc />
    public IReadOnlyList<RummyCard> Discards => _discards;

    /// <inheritdoc />
    public IReadOnlyList<RummyCard> Hand(int player) => _hands[player];

    /// <inheritdoc />
    public bool HasOpened(int player) => _opened[player];

    /// <inheritdoc />
    public IReadOnlyList<int> Scores => _scores;

    /// <inheritdoc />
    public RummyAction? LastAction { get; private set; }

    /// <inheritdoc />
    public int Actions { get; private set; }

    /// <inheritdoc />
    public RummyRoundResult? LastResult { get; private set; }

    /// <inheritdoc />
    public bool IsOver => Phase == RummyPhase.GameOver;

    /// <inheritdoc />
    public IReadOnlyList<int> Winners => _winners;

    /// <inheritdoc />
    public bool TryMove(int player, RummyCard card, int target, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        var hand = _hands[player];
        var inHand = hand.Contains(card);
        var from = _table.FindIndex(set => set.Contains(card));
        var mustOpen = !_opened[player] && (Rules.Opening > 0 || Rules.OpeningRequiresRun);
        var mine = _turnHand.Contains(card);
        error = Rules.HasDiscard && !HasDrawn ? "Draw a card first"
            : !inHand && from < 0 ? "You do not have that card"
            : target < ToHand || target >= _table.Count ? "That set is not on the table"
            : (from >= 0 && target == from) || (target == ToHand && inHand) ? "That card is already there"
            : !mine && (target == ToHand || Rules.HasDiscard) ? "The cards on the table stay where they are"
            : mustOpen && (!mine || (target >= 0 && !_table[target].All(_turnHand.Contains)))
                ? "Make your first play with your own cards, in new sets"
            : null;
        if (error is not null)
        {
            return false;
        }

        _history.Add(new RummyDraft(Copy(_table), [.. hand]));
        if (inHand)
        {
            hand.Remove(card);
        }
        else
        {
            _table[from].Remove(card);
        }

        if (target == ToHand)
        {
            SetHand(player, hand.Append(card));
        }
        else if (target == NewSet)
        {
            _table.Add([card]);
        }
        else
        {
            _table[target].Add(card);
        }

        Tidy();
        return true;
    }
}
