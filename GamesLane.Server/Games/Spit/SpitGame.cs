using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Spit;

/// <summary>
/// Spit / Speed rules for one game. <c>shuffle</c> shuffles the 52 cards before the first deal, and in Spit each player's
/// cards before every later deal; it also shuffles Speed's new side piles (for tests).
/// Spit: player 0 gets the first 26 cards and player 1 the rest. A player's cards are dealt in rows, as in patience: the
/// first to each of the 5 stock piles, the next to piles 2 to 5, and so on, so pile 1 has 1 card and pile 5 has 5; the
/// top card of each pile is face up, and the rest of the cards are the spit cards, turned up from the end of the list.
/// A player with 15 cards or fewer has no spit cards (fewer than 15 do not fill the row), and the deal has one centre
/// pile, the other player's. A face-down card left on top of a stock pile stays face down until its player turns it up.
/// Speed: each player gets 20 cards (player 0 the first 20), of which the first 5 are the hand and the rest the draw pile,
/// drawn from its end; the last 12 cards make the two side piles of 6, turned up from their ends onto the centre piles.
/// The hand is filled up to 5 from the draw pile after every card played.
/// </summary>
public partial class SpitGame : ISpitGame
{
    private const int Players = SpitRules.Players;

    private Action<Card[]> _shuffle;
    private readonly List<Card>[] _centre = [[], []];
    private readonly bool[] _called = new bool[Players];
    private readonly List<Card>[][] _stock;
    private readonly int[][] _faceUp;
    private readonly List<Card>[] _spit = [[], []];
    private readonly List<Card>[] _hands = [[], []];
    private readonly List<Card>[] _draw = [[], []];
    private readonly List<Card>[] _side = [[], []];
    private int? _firstOut;

    /// <summary>
    /// Deals the first deal.
    /// </summary>
    public SpitGame(SpitRules? rules = null, Action<Card[]>? shuffle = null)
    {
        Rules = rules ?? new SpitRules();
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        _stock = [.. Enumerable.Range(0, Players).Select(_ => Enumerable.Range(0, SpitRules.StockPiles).Select(_ => new List<Card>()).ToArray())];
        _faceUp = [.. Enumerable.Range(0, Players).Select(_ => new int[SpitRules.StockPiles])];

        var deck = new[] { Suit.Clubs, Suit.Diamonds, Suit.Hearts, Suit.Spades }
            .SelectMany(suit => Enumerable.Range(Card.Two, Card.Ace - Card.Two + 1).Select(rank => new Card(rank, suit)))
            .ToArray();
        _shuffle(deck);
        Shuffles++;
        if (Rules.Style == SpitStyle.Speed)
        {
            for (var p = 0; p < Players; p++)
            {
                var cards = deck.AsSpan(p * SpitRules.SpeedCards, SpitRules.SpeedCards);
                _hands[p].AddRange(cards[..SpitRules.HandSize]);
                _draw[p].AddRange(cards[SpitRules.HandSize..]);
            }

            _side[0].AddRange(deck[(Players * SpitRules.SpeedCards)..^SpitRules.SidePile]);
            _side[1].AddRange(deck[^SpitRules.SidePile..]);
        }
        else
        {
            LayOut(0, deck[..(deck.Length / 2)]);
            LayOut(1, deck[(deck.Length / 2)..]);
            SetOnePile();
        }
    }

    /// <summary>
    /// Gives a game loaded from a save its shuffle again (see the constructor).
    /// </summary>
    internal void Reattach(Action<Card[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <inheritdoc />
    public SpitRules Rules { get; }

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
    public int? OnePile { get; private set; }

    /// <inheritdoc />
    public SpitDealResult? LastDeal { get; private set; }

    /// <inheritdoc />
    public int? Winner { get; private set; }

    /// <inheritdoc />
    public bool IsOver => Phase == SpitPhase.Over;

    /// <inheritdoc />
    public bool IsStuck => Phase == SpitPhase.Playing && !CanPlay(0) && !CanPlay(1);

    private bool IsSpeed => Rules.Style == SpitStyle.Speed;

    /// <inheritdoc />
    public IReadOnlyList<Card> Centre(int pile) => _centre[pile];

    /// <inheritdoc />
    public bool HasCalled(int player) => _called[player];

    /// <inheritdoc />
    public int CardCount(int player) => IsSpeed ? _hands[player].Count + _draw[player].Count : StockCount(player) + _spit[player].Count;

    /// <inheritdoc />
    public IReadOnlyList<Card> Stock(int player, int pile) => _stock[player][pile];

    /// <inheritdoc />
    public int FaceUp(int player, int pile) => _faceUp[player][pile];

    /// <inheritdoc />
    public int SpitCount(int player) => _spit[player].Count;

    /// <inheritdoc />
    public IReadOnlyList<Card> Hand(int player) => _hands[player];

    /// <inheritdoc />
    public int DrawCount(int player) => _draw[player].Count;

    /// <inheritdoc />
    public int SideCount(int pile) => _side[pile].Count;

    /// <inheritdoc />
    public bool CanPlay(int player)
    {
        if (Phase != SpitPhase.Playing)
        {
            return false;
        }

        var tops = _centre.Where(c => c.Count > 0).Select(c => c[^1]).ToArray();
        var cards = IsSpeed ? _hands[player] : Enumerable.Range(0, SpitRules.StockPiles).Where(i => _faceUp[player][i] > 0).Select(i => _stock[player][i][^1]);
        return cards.Any(card => tops.Any(top => SpitCards.Fits(card, top))) || (!IsSpeed && HasRevealingMove(player));
    }
}
