namespace GamesLane.Server.Games.TileRummy;

/// <summary>
/// The table and rack of the player to play as they were before one of their changes, to undo it.
/// </summary>
public record TileRummyDraft(List<List<RummyTile>> Table, List<RummyTile> Hand);

/// <summary>
/// Tile Rummy rules for one game (see <see cref="ITileRummyGame"/>). <c>shuffle</c> shuffles the tiles before each deal,
/// which gives player 0 the first 14 tiles, player 1 the next, and so on, and leaves the rest as the pool, drawn from the
/// start (for tests). Player 0 starts the first round, the next player each round after. The table keeps its sets in the
/// order they were made; a valid set is kept in order (see <see cref="TileRummyTiles.TryArrange"/>), a new tile goes at
/// the end of an unfinished one.
/// </summary>
public partial class TileRummyGame : ITileRummyGame
{
    /// <summary>A new set, as a target of <see cref="TryMove"/>.</summary>
    public const int NewSet = -1;

    /// <summary>The player's rack, as a target of <see cref="TryMove"/>.</summary>
    public const int ToRack = -2;

    private Action<RummyTile[]> _shuffle;
    private readonly List<RummyTile>[] _hands;
    private readonly List<RummyTile> _pool = [];
    private List<List<RummyTile>> _table = [];
    private List<List<RummyTile>> _turnTable = [];
    private List<RummyTile> _turnHand = [];
    private readonly List<TileRummyDraft> _history = [];
    private readonly bool[] _opened;
    private readonly int[] _scores;
    private readonly List<int> _winners = [];
    private List<RummyTile> _lastPlayed = [];
    private int _starter;
    private int _passes;

    /// <summary>
    /// Deals the first round for <paramref name="players"/> players (2 to 4).
    /// </summary>
    public TileRummyGame(int players, TileRummyRules? rules = null, Action<RummyTile[]>? shuffle = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(players, TileRummyRules.MinPlayers);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(players, TileRummyRules.MaxPlayers);
        Rules = rules ?? new TileRummyRules();
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        _hands = [.. Enumerable.Range(0, players).Select(_ => new List<RummyTile>())];
        _opened = new bool[players];
        _scores = new int[players];
        Deal();
    }

    /// <summary>
    /// Gives a game loaded from a save its shuffle again (see the constructor).
    /// </summary>
    internal void Reattach(Action<RummyTile[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <inheritdoc />
    public TileRummyRules Rules { get; }

    /// <inheritdoc />
    public int Players => _hands.Length;

    /// <inheritdoc />
    public int RoundNumber { get; private set; }

    /// <inheritdoc />
    public TileRummyPhase Phase { get; private set; }

    /// <inheritdoc />
    public int Turn { get; private set; }

    /// <inheritdoc />
    public int TurnNumber { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<IReadOnlyList<RummyTile>> Table => _table;

    /// <inheritdoc />
    public bool HasChanges =>
        !_hands[Turn].ToHashSet().SetEquals(_turnHand) || _table.Count != _turnTable.Count
        || _table.Zip(_turnTable).Any(sets => !sets.First.ToHashSet().SetEquals(sets.Second));

    /// <inheritdoc />
    public bool CanUndo => _history.Count > 0;

    /// <inheritdoc />
    public IReadOnlyList<RummyTile> Played => Phase == TileRummyPhase.Playing ? [.. _turnHand.Except(_hands[Turn])] : [];

    /// <inheritdoc />
    public int DraftValue
    {
        get
        {
            var played = Played.ToHashSet();
            return _table.Where(set => set.All(played.Contains))
                .Sum(set => TileRummyTiles.TryArrange(set, out _, out var value) ? value : 0);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<RummyTile> LastPlayed => _lastPlayed;

    /// <inheritdoc />
    public int PoolCount => _pool.Count;

    /// <inheritdoc />
    public IReadOnlyList<RummyTile> Hand(int player) => _hands[player];

    /// <inheritdoc />
    public bool HasOpened(int player) => _opened[player];

    /// <inheritdoc />
    public IReadOnlyList<int> Scores => _scores;

    /// <inheritdoc />
    public TileRummyAction? LastAction { get; private set; }

    /// <inheritdoc />
    public int Actions { get; private set; }

    /// <inheritdoc />
    public TileRummyRoundResult? LastResult { get; private set; }

    /// <inheritdoc />
    public bool IsOver => Phase == TileRummyPhase.GameOver;

    /// <inheritdoc />
    public IReadOnlyList<int> Winners => _winners;

    /// <inheritdoc />
    public bool TryMove(int player, RummyTile tile, int target, out string? error)
    {
        if (!TryCheckTurn(player, out error))
        {
            return false;
        }

        var hand = _hands[player];
        var inHand = hand.Contains(tile);
        var from = _table.FindIndex(set => set.Contains(tile));
        var mustOpen = !_opened[player] && Rules.Opening > 0;
        error = !inHand && from < 0 ? "You do not have that tile."
            : target < ToRack || target >= _table.Count ? "That set is not on the table."
            : (from >= 0 && target == from) || (target == ToRack && inHand) ? "That tile is already there."
            : target == ToRack && !_turnHand.Contains(tile) ? "Tiles on the table stay on the table."
            : mustOpen && (!_turnHand.Contains(tile) || (target >= 0 && !_table[target].All(_turnHand.Contains)))
                ? "Make your first play with your own tiles, in new sets."
            : null;
        if (error is not null)
        {
            return false;
        }

        _history.Add(new TileRummyDraft(Copy(_table), [.. hand]));
        if (inHand)
        {
            hand.Remove(tile);
        }
        else
        {
            _table[from].Remove(tile);
        }

        if (target == ToRack)
        {
            SetHand(player, hand.Append(tile));
        }
        else if (target == NewSet)
        {
            _table.Add([tile]);
        }
        else
        {
            _table[target].Add(tile);
        }

        Tidy();
        return true;
    }
}
