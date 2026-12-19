using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Spit;

namespace GamesLane.Server.Games.Speed;

/// <summary>
/// Speed rules for one game. <c>shuffle</c> shuffles the 52 cards before the deal, and the new side piles (for tests).
/// Each player gets <see cref="SpeedSettings.PlayerCards"/> cards (player 0 the first ones), of which the first 5 are the
/// hand and the rest the draw pile, drawn from its end; the cards left make the two side piles, turned up from their ends
/// onto the centre piles. A player draws a card by hand, or the hand is filled up to 5 from the draw pile after every card
/// played (see <see cref="SpeedSettings.DrawByHand"/>).
/// </summary>
public class SpeedGame : ISpeedGame
{
    private const int Players = SpeedRules.Players;

    private readonly SpeedSettings _settings;
    private Action<Card[]> _shuffle;
    private readonly List<Card>[] _centre = [[], []];
    private readonly bool[] _called = new bool[Players];
    private readonly List<Card>[] _hands = [[], []];
    private readonly List<Card>[] _draw = [[], []];
    private readonly List<Card>[] _side = [[], []];

    /// <summary>
    /// Deals the cards.
    /// </summary>
    public SpeedGame(Action<Card[]>? shuffle = null, SpeedSettings? settings = null)
    {
        _settings = settings ?? new SpeedSettings();
        _shuffle = shuffle ?? Random.Shared.Shuffle;
        var deck = new[] { Suit.Clubs, Suit.Diamonds, Suit.Hearts, Suit.Spades }
            .SelectMany(suit => Enumerable.Range(Card.Two, Card.Ace - Card.Two + 1).Select(rank => new Card(rank, suit)))
            .ToArray();
        _shuffle(deck);
        Shuffles++;
        for (var p = 0; p < Players; p++)
        {
            var cards = deck.AsSpan(p * _settings.PlayerCards, _settings.PlayerCards);
            _hands[p].AddRange(cards[..SpeedRules.HandSize]);
            _draw[p].AddRange(cards[SpeedRules.HandSize..]);
        }

        _side[0].AddRange(deck[(Players * _settings.PlayerCards)..^_settings.SidePile]);
        _side[1].AddRange(deck[^_settings.SidePile..]);
    }

    /// <summary>
    /// Gives a game loaded from a save its shuffle again (see the constructor).
    /// </summary>
    internal void Reattach(Action<Card[]>? shuffle) => _shuffle = shuffle ?? Random.Shared.Shuffle;

    /// <inheritdoc />
    public SpeedPhase Phase { get; private set; }

    /// <inheritdoc />
    public DateTimeOffset? FlipAt { get; private set; }

    /// <inheritdoc />
    public int Countdowns { get; private set; }

    /// <inheritdoc />
    public int Actions { get; private set; }

    /// <inheritdoc />
    public int Shuffles { get; private set; }

    /// <inheritdoc />
    public SpeedPlay? LastPlay { get; private set; }

    /// <inheritdoc />
    public int? Winner { get; private set; }

    /// <inheritdoc />
    public bool IsOver => Phase == SpeedPhase.Over;

    /// <inheritdoc />
    public bool DrawByHand => _settings.DrawByHand;

    /// <inheritdoc />
    public int Points => Winner is { } winner ? CardCount(1 - winner) : 0;

    /// <inheritdoc />
    public bool IsStuck => Phase == SpeedPhase.Playing && !CanPlay(0) && !CanPlay(1) && !CanDraw(0) && !CanDraw(1);

    /// <inheritdoc />
    public IReadOnlyList<Card> Centre(int pile) => _centre[pile];

    /// <inheritdoc />
    public bool HasCalled(int player) => _called[player];

    /// <inheritdoc />
    public int CardCount(int player) => _hands[player].Count + _draw[player].Count;

    /// <inheritdoc />
    public IReadOnlyList<Card> Hand(int player) => _hands[player];

    /// <inheritdoc />
    public int DrawCount(int player) => _draw[player].Count;

    /// <inheritdoc />
    public int SideCount(int pile) => _side[pile].Count;

    /// <inheritdoc />
    public bool CanPlay(int player) =>
        Phase == SpeedPhase.Playing
        && _hands[player].Any(card => _centre.Any(c => c.Count > 0 && SpitCards.Fits(card, c[^1])));

    /// <inheritdoc />
    public bool CanDraw(int player) =>
        Phase == SpeedPhase.Playing && _settings.DrawByHand && _hands[player].Count < SpeedRules.HandSize && _draw[player].Count > 0;

    /// <inheritdoc />
    public bool TryCall(int player, DateTimeOffset now, out string? error)
    {
        error = Phase switch
        {
            SpeedPhase.Countdown => "The cards are about to turn up",
            SpeedPhase.Over => "The game is over",
            _ when _called[player] => "Waiting for the other player",
            SpeedPhase.Playing when !IsStuck => CanPlay(0) || CanPlay(1) ? "A card can still be played" : "A card can still be drawn",
            _ => null,
        };
        if (error is not null)
        {
            return false;
        }

        _called[player] = true;
        if (_called.All(c => c))
        {
            (Phase, FlipAt) = (SpeedPhase.Countdown, now + SpeedRules.Countdown);
            Countdowns++;
        }

        return true;
    }

    /// <inheritdoc />
    public bool Update(DateTimeOffset now)
    {
        if (Phase != SpeedPhase.Countdown || now < FlipAt)
        {
            return false;
        }

        (Phase, FlipAt) = (SpeedPhase.Playing, null);
        Array.Clear(_called);
        if (_side.Any(s => s.Count == 0))
        {
            RefillSides();
        }

        for (var i = 0; i < Players; i++)
        {
            MoveTop(_side[i], _centre[i]);
        }

        return true;
    }

    /// <inheritdoc />
    public bool TryPlay(int player, Card card, int pile, out string? error)
    {
        error = Phase switch
        {
            SpeedPhase.Ready => "Call Flip to start",
            SpeedPhase.Countdown => "Wait for the cards to turn up",
            SpeedPhase.Over => "The game is over",
            _ when pile is < 0 or >= Players || _centre[pile].Count == 0 => "Play on a centre pile",
            _ when !_hands[player].Contains(card) => "You do not have that card",
            _ when !SpitCards.Fits(card, _centre[pile][^1]) => "Play a card one rank above or below the top card",
            _ => null,
        };
        if (error is not null)
        {
            return false;
        }

        _hands[player].Remove(card);
        while (!_settings.DrawByHand && _hands[player].Count < SpeedRules.HandSize && _draw[player].Count > 0)
        {
            MoveTop(_draw[player], _hands[player]);
        }

        _centre[pile].Add(card);
        LastPlay = new SpeedPlay(player, card, pile);
        Actions++;
        if (CardCount(player) == 0)
        {
            (Phase, Winner) = (SpeedPhase.Over, player);
        }

        return true;
    }

    /// <inheritdoc />
    public bool TryDraw(int player, out string? error)
    {
        error = Phase switch
        {
            SpeedPhase.Ready => "Call Flip to start",
            SpeedPhase.Countdown => "Wait for the cards to turn up",
            SpeedPhase.Over => "The game is over",
            _ when !_settings.DrawByHand => "Cards are drawn for you",
            _ when _hands[player].Count >= SpeedRules.HandSize => "Your hand is full",
            _ when _draw[player].Count == 0 => "Your draw pile is empty",
            _ => null,
        };
        if (error is not null)
        {
            return false;
        }

        MoveTop(_draw[player], _hands[player]);
        Actions++;
        return true;
    }

    /// <summary>
    /// Shuffles the centre piles' cards but their top ones, with what is left of the side piles, into two new side piles.
    /// </summary>
    private void RefillSides()
    {
        var cards = _centre.SelectMany(c => c.Take(Math.Max(0, c.Count - 1))).Concat(_side.SelectMany(s => s)).ToArray();
        foreach (var centre in _centre.Where(c => c.Count > 1))
        {
            centre.RemoveRange(0, centre.Count - 1);
        }

        _shuffle(cards);
        Shuffles++;
        var half = (cards.Length + 1) / 2;
        _side[0].Clear();
        _side[0].AddRange(cards[..half]);
        _side[1].Clear();
        _side[1].AddRange(cards[half..]);
    }

    private static void MoveTop(List<Card> from, List<Card> to)
    {
        if (from.Count > 0)
        {
            to.Add(from[^1]);
            from.RemoveAt(from.Count - 1);
        }
    }
}
