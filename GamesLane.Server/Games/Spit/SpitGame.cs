using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

/// <summary>
/// Spit rules for one game. <c>shuffle</c> shuffles the 52 cards before the first deal, and each player's cards before
/// every later deal (for tests).
/// Player 0 gets the first 26 cards and player 1 the rest. A player's cards are dealt in rows, as in patience: the
/// first to each of the 5 stock piles, the next to piles 2 to 5, and so on, so pile 1 has 1 card and pile 5 has 5; the
/// top card of each pile is face up, and the rest of the cards are the spit cards, turned up from the end of the list.
/// A player with 15 cards or fewer has no spit cards (fewer than 15 do not fill the row), and the deal has one centre
/// pile, the other player's. A face-down card left on top of a stock pile stays face down until its player turns it up.
/// </summary>
public partial class SpitGame : ISpitGame
{
    private const int Players = SpitRules.Players;

    private readonly SpitSettings _settings;
    private Action<Card[]> _shuffle;
    private readonly int[] _claims = [-1, -1];
    private readonly List<Card>[] _centre = [[], []];
    private readonly bool[] _called = new bool[Players];
    private readonly List<Card>[][] _stock;
    private readonly int[][] _faceUp;
    private readonly List<Card>[] _spit = [[], []];
    private int? _firstOut;

    /// <summary>
    /// Deals the first deal.
    /// </summary>
    public SpitGame(Action<Card[]>? shuffle = null, SpitSettings? settings = null)
    {
        _settings = settings ?? new SpitSettings();
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        _stock = [.. Enumerable.Range(0, Players).Select(_ => Enumerable.Range(0, SpitRules.StockPiles).Select(_ => new List<Card>()).ToArray())];
        _faceUp = [.. Enumerable.Range(0, Players).Select(_ => new int[SpitRules.StockPiles])];

        var deck = new[] { Suit.Clubs, Suit.Diamonds, Suit.Hearts, Suit.Spades }
            .SelectMany(suit => Enumerable.Range(Card.Two, Card.Ace - Card.Two + 1).Select(rank => new Card(rank, suit)))
            .ToArray();
        _shuffle(deck);
        Shuffles++;
        LayOut(0, deck[..(deck.Length / 2)]);
        LayOut(1, deck[(deck.Length / 2)..]);
        SetOnePile();
    }

    /// <summary>
    /// Gives a game loaded from a save its shuffle again (see the constructor).
    /// </summary>
    internal void Reattach(Action<Card[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <inheritdoc />
    public SpitPhase Phase { get; private set; }

    /// <inheritdoc />
    public int Deal { get; private set; } = 1;

    /// <inheritdoc />
    public DateTimeOffset? FlipAt { get; private set; }

    /// <inheritdoc />
    public int Countdowns { get; private set; }

    /// <inheritdoc />
    public int Actions { get; private set; }

    /// <inheritdoc />
    public int Shuffles { get; private set; }

    /// <inheritdoc />
    public SpitPlay? LastPlay { get; private set; }

    /// <inheritdoc />
    public int? Chooser { get; private set; }

    /// <inheritdoc />
    public bool Slap => _settings.Slap;

    /// <inheritdoc />
    public bool SameRankMoves => _settings.SameRankMoves;

    /// <inheritdoc />
    public int? FirstOut => _firstOut;

    /// <inheritdoc />
    public DateTimeOffset? ClaimEndsAt { get; private set; }

    /// <inheritdoc />
    public int? ClaimedBy(int pile) => Array.IndexOf(_claims, pile) is var player and >= 0 ? player : null;

    /// <inheritdoc />
    public bool HasTaken(int player) => _claims[player] >= 0;

    /// <inheritdoc />
    public int? OnePile { get; private set; }

    /// <inheritdoc />
    public SpitDealResult? LastDeal { get; private set; }

    /// <inheritdoc />
    public int? Winner { get; private set; }

    /// <inheritdoc />
    public bool IsOver => Phase == SpitPhase.Over;

    /// <inheritdoc />
    public bool IsStuck => Phase == SpitPhase.Playing && !CanPlay(0) && !CanPlay(1);

    /// <inheritdoc />
    public IReadOnlyList<Card> Centre(int pile) => _centre[pile];

    /// <inheritdoc />
    public bool HasCalled(int player) => _called[player];

    /// <inheritdoc />
    public int CardCount(int player) => StockCount(player) + _spit[player].Count;

    /// <inheritdoc />
    public IReadOnlyList<Card> Stock(int player, int pile) => _stock[player][pile];

    /// <inheritdoc />
    public int FaceUp(int player, int pile) => _faceUp[player][pile];

    /// <inheritdoc />
    public int SpitCount(int player) => _spit[player].Count;

    /// <inheritdoc />
    public bool CanPlay(int player)
    {
        if (Phase != SpitPhase.Playing)
        {
            return false;
        }

        var tops = _centre.Where(c => c.Count > 0).Select(c => c[^1]).ToArray();
        var cards = Enumerable.Range(0, SpitRules.StockPiles).Where(i => _faceUp[player][i] > 0).Select(i => _stock[player][i][^1]);
        return cards.Any(card => tops.Any(top => SpitCards.Fits(card, top))) || HasRevealingMove(player);
    }
}
