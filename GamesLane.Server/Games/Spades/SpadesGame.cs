using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Tricks;

namespace GamesLane.Server.Games.Spades;

/// <summary>
/// Spades rules for one game (see <see cref="ISpadesGame"/>). <c>shuffle</c> shuffles the deck before each deal (see
/// <see cref="TrickTakingGame"/>). Player 3 deals the first hand, so player 0 bids first and leads. The tricks of a Nil
/// bidder do not count for their partner's bid; they are bags of their team. With the exchange, a Blind Nil bidder whose
/// partner did not also bid Blind Nil may give the partner 2 cards after the bids, and the partner gives 2 back (any of
/// their cards, those just received too).
/// </summary>
public class SpadesGame : TrickTakingGame, ISpadesGame
{
    private const int Teams = 2;

    private readonly int[] _scores = new int[Teams];
    private readonly int[] _bags = new int[Teams];
    private readonly SpadesBid?[] _bids = new SpadesBid?[PlayerCount];
    private readonly bool[] _looked = new bool[PlayerCount];
    private readonly int[] _toGive = new int[PlayerCount];
    private readonly DrawnCards<Card> _drawnCards = new();

    /// <summary>
    /// Deals the first hand.
    /// </summary>
    public SpadesGame(SpadesRules? rules = null, Action<Card[]>? shuffle = null) : base(shuffle)
    {
        Rules = rules ?? new SpadesRules();
        Dealer = PlayerCount - 1;
        StartHand();
    }

    /// <inheritdoc />
    public SpadesRules Rules { get; }

    /// <inheritdoc />
    public SpadesPhase Phase { get; private set; }

    /// <inheritdoc />
    public int Dealer { get; private set; }

    /// <inheritdoc />
    public int Bidder { get; private set; }

    /// <inheritdoc />
    public bool SpadesBroken { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<int> Scores => _scores;

    /// <inheritdoc />
    public IReadOnlyList<int> Bags => _bags;

    /// <inheritdoc />
    public SpadesHandResult? LastResult { get; private set; }

    /// <inheritdoc />
    public int? Winner { get; private set; }

    /// <inheritdoc />
    public override bool IsOver => Phase == SpadesPhase.GameOver;

    /// <inheritdoc />
    public override IReadOnlyList<int> AwaitedPlayers => Phase switch
    {
        SpadesPhase.Bidding => [Bidder],
        SpadesPhase.Exchanging => [.. Enumerable.Range(0, PlayerCount).Where(p => _toGive[p] > 0)],
        _ => base.AwaitedPlayers,
    };

    /// <inheritdoc />
    protected override Suit? Trump => Suit.Spades;

    /// <inheritdoc />
    protected override bool IsHandOver => Phase == SpadesPhase.HandOver;

    /// <inheritdoc />
    public SpadesBid? BidOf(int player) => _bids[player];

    /// <inheritdoc />
    public bool HasLooked(int player) => _looked[player];

    /// <inheritdoc />
    public bool CanBidBlind(int player) => Rules.BlindNil
        && (!Rules.BlindNilOnlyBehind || _scores[SpadesRules.TeamOf(player)] <= _scores[1 - SpadesRules.TeamOf(player)] - SpadesRules.BlindNilBehind);

    /// <inheritdoc />
    public int ToGive(int player) => _toGive[player];

    /// <inheritdoc />
    public IReadOnlyList<Card> DrawnCards(int player) => _drawnCards.In(player, Hand(player));

    /// <inheritdoc />
    public bool TryLook(int player, out string? error)
    {
        CheckPlayer(player);
        error = Phase != SpadesPhase.Bidding ? "The bidding is over" : null;
        if (error is null && !_looked[player])
        {
            _looked[player] = true;
            Actions++;
        }

        return error is null;
    }

    /// <inheritdoc />
    public bool TryBid(int player, int tricks, bool blind, out string? error)
    {
        CheckPlayer(player);
        error = Phase == SpadesPhase.GameOver ? "The game is over"
            : Phase != SpadesPhase.Bidding ? "The bidding is over"
            : player != Bidder ? "It is not your turn to bid"
            : tricks is < 0 or > HandSize ? $"Bid 1 to {HandSize} tricks"
            : tricks == 0 && !Rules.Nil ? $"Bid 1 to {HandSize} tricks"
            : blind && (tricks != 0 || !Rules.BlindNil) ? "Only Nil can be bid blind"
            : blind && !CanBidBlind(player) ? "Blind Nil only when your team is 100 or more points behind"
            : blind && _looked[player] ? "You have looked at your cards: Blind Nil is no longer possible"
            : null;
        if (error is not null)
        {
            return false;
        }

        _bids[player] = new SpadesBid(tricks, blind);
        _looked[player] = true;
        Actions++;
        Bidder = (player + 1) % PlayerCount;
        if (_bids.All(b => b is not null))
        {
            for (var p = 0; p < PlayerCount; p++)
            {
                _toGive[p] = Rules.BlindNilExchange && _bids[p]!.Blind && !_bids[Partner(p)]!.Blind ? SpadesRules.ExchangeCount : 0;
            }

            if (_toGive.Any(n => n > 0))
            {
                Phase = SpadesPhase.Exchanging;
            }
            else
            {
                StartPlaying();
            }
        }

        return true;
    }

    /// <inheritdoc />
    public bool TryExchange(int player, IReadOnlyList<Card> cards, out string? error)
    {
        CheckPlayer(player);
        var hand = Hand(player);
        var blind = _bids[player]?.Blind ?? false;
        error = Phase == SpadesPhase.GameOver ? "The game is over"
            : Phase != SpadesPhase.Exchanging ? "The cards are not being exchanged now"
            : _toGive[player] == 0 ? "You have no cards to give now"
            : (cards.Count != SpadesRules.ExchangeCount && !(blind && cards.Count == 0)) || cards.Distinct().Count() != cards.Count
                ? $"Choose {SpadesRules.ExchangeCount} cards to give"
            : !cards.All(hand.Contains) ? "You do not have those cards"
            : null;
        if (error is not null)
        {
            return false;
        }

        _toGive[player] = 0;
        if (cards.Count > 0)
        {
            var partner = Partner(player);
            TakeFromHand(player, cards);
            AddToHand(partner, cards);
            _drawnCards.Give(partner, cards);
            if (blind)
            {
                _toGive[partner] = SpadesRules.ExchangeCount;
            }
        }

        Actions++;
        if (_toGive.All(n => n == 0))
        {
            StartPlaying();
        }

        return true;
    }

    /// <inheritdoc />
    protected override string? RuleError(int player, Card card) =>
        Trick.Count == 0 && card.Suit == Suit.Spades && !SpadesBroken && Hand(player).Any(c => c.Suit != Suit.Spades)
            ? "Spades are not broken yet"
            : null;

    /// <inheritdoc />
    protected override void OnCardPlayed(int player, Card card)
    {
        _drawnCards.Acting(player);
        SpadesBroken |= card.Suit == Suit.Spades;
    }

    /// <summary>
    /// Scores the hand for each team, then ends the game once a team has 500 or more, or with a losing score is at it or
    /// below, and the scores differ: the higher score wins.
    /// </summary>
    protected override void OnHandPlayed()
    {
        var nils = Enumerable.Range(0, PlayerCount).Where(p => _bids[p]!.IsNil)
            .Select(p => new SpadesNilResult(p, _bids[p]!.Blind, TricksWon[p] == 0)).ToArray();
        var teams = Enumerable.Range(0, Teams).Select(ScoreTeam).ToArray();
        LastResult = new SpadesHandResult(teams, nils);
        Actions++;
        var decided = (_scores.Max() >= SpadesRules.Target || (Rules.LosingScore is { } losing && _scores.Min() <= losing))
            && _scores[0] != _scores[1];
        Winner = decided ? (_scores[0] > _scores[1] ? 0 : 1) : null;
        Phase = decided ? SpadesPhase.GameOver : SpadesPhase.HandOver;
    }

    /// <inheritdoc />
    protected override void StartHand()
    {
        Dealer = HandNumber == 0 ? Dealer : (Dealer + 1) % PlayerCount;
        Deal();
        SpadesBroken = false;
        Array.Fill(_bids, null);
        Array.Clear(_toGive);
        _drawnCards.Clear();
        for (var p = 0; p < PlayerCount; p++)
        {
            _looked[p] = !CanBidBlind(p);
        }

        Phase = SpadesPhase.Bidding;
        Bidder = (Dealer + 1) % PlayerCount;
    }

    /// <summary>
    /// A team's points for the hand: its bid (without Nil bids) against the tricks of its other members, with the bags,
    /// the Nil bids and the bag penalty.
    /// </summary>
    private SpadesTeamResult ScoreTeam(int team)
    {
        var members = Enumerable.Range(0, PlayerCount).Where(p => SpadesRules.TeamOf(p) == team).ToArray();
        var bidders = members.Where(p => !_bids[p]!.IsNil).ToArray();
        var bid = bidders.Sum(p => _bids[p]!.Tricks);
        var tricks = bidders.Sum(p => TricksWon[p]);
        var made = tricks >= bid;
        var newBags = (made ? tricks - bid : 0) + members.Where(p => _bids[p]!.IsNil).Sum(p => TricksWon[p]);
        var points = (made ? bid * SpadesRules.PointsPerTrick : -bid * SpadesRules.PointsPerTrick) + newBags;
        foreach (var nil in members.Where(p => _bids[p]!.IsNil))
        {
            var value = _bids[nil]!.Blind ? SpadesRules.BlindNilPoints : SpadesRules.NilPoints;
            points += TricksWon[nil] == 0 ? value : -value;
        }

        _bags[team] += newBags;
        var penalty = _bags[team] >= SpadesRules.BagLimit;
        if (penalty)
        {
            _bags[team] -= SpadesRules.BagLimit;
            points -= SpadesRules.BagPenalty;
        }

        _scores[team] += points;
        return new SpadesTeamResult(team, bid, tricks, made, points, newBags, penalty, _scores[team], _bags[team]);
    }

    // The player on the dealer's left leads the first trick.
    private void StartPlaying()
    {
        Phase = SpadesPhase.Playing;
        StartPlay((Dealer + 1) % PlayerCount);
    }

    private static int Partner(int player) => (player + 2) % PlayerCount;

    private static void CheckPlayer(int player)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(player);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(player, PlayerCount);
    }
}
