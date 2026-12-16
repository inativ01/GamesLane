using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Tricks;

namespace GamesLane.Server.Games.Hearts;

/// <summary>
/// Hearts rules for one game (see <see cref="IHeartsGame"/>). <c>shuffle</c> shuffles the deck before each deal (see
/// <see cref="TrickTakingGame"/>). Hearts cannot be led until one has been played, unless the leader holds only hearts;
/// what may be played on the first trick and how shooting the moon scores follow <see cref="Rules"/>.
/// </summary>
public class HeartsGame : TrickTakingGame, IHeartsGame
{
    private readonly int[] _scores = new int[PlayerCount];
    private readonly Card[]?[] _passed = new Card[]?[PlayerCount];
    private readonly Card[][] _received = [.. Enumerable.Range(0, PlayerCount).Select(_ => Array.Empty<Card>())];
    private readonly DrawnCards<Card> _drawnCards = new();
    private readonly List<int> _winners = [];

    /// <summary>
    /// Deals the first hand.
    /// </summary>
    public HeartsGame(HeartsRules? rules = null, Action<Card[]>? shuffle = null) : base(shuffle)
    {
        Rules = rules ?? new HeartsRules();
        StartHand();
    }

    /// <inheritdoc />
    public HeartsRules Rules { get; }

    /// <inheritdoc />
    public HeartsPhase Phase { get; private set; }

    /// <inheritdoc />
    public HeartsPass Pass { get; private set; }

    /// <inheritdoc />
    public bool HeartsBroken { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<int> Scores => _scores;

    /// <inheritdoc />
    public HeartsHandResult? LastResult { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<int> Winners => _winners;

    /// <inheritdoc />
    public int? MoonShooter { get; private set; }

    /// <inheritdoc />
    public override bool IsOver => Phase == HeartsPhase.GameOver;

    /// <inheritdoc />
    public override IReadOnlyList<int> AwaitedPlayers => Phase == HeartsPhase.Passing
        ? [.. Enumerable.Range(0, PlayerCount).Where(p => _passed[p] is null)]
        : Phase == HeartsPhase.MoonChoice ? [MoonShooter!.Value]
        : base.AwaitedPlayers;

    /// <inheritdoc />
    protected override Suit? Trump => null;

    /// <inheritdoc />
    protected override bool IsHandOver => Phase == HeartsPhase.HandOver;

    /// <inheritdoc />
    public int HandPoints(int player) => Won(player).Sum(HeartsRules.Points);

    /// <inheritdoc />
    public IReadOnlyList<Card>? Passed(int player) => _passed[player];

    /// <inheritdoc />
    public IReadOnlyList<Card> Received(int player) => _received[player];

    /// <inheritdoc />
    public IReadOnlyList<Card> DrawnCards(int player) => _drawnCards.In(player, Hand(player));

    /// <inheritdoc />
    public bool TryPass(int player, IReadOnlyList<Card> cards, out string? error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(player);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(player, PlayerCount);
        var hand = Hand(player);
        error = Phase == HeartsPhase.GameOver ? "The game is over"
            : Phase != HeartsPhase.Passing ? "The cards are not being passed now"
            : _passed[player] is not null ? "You have already passed your cards"
            : cards.Count != HeartsRules.PassCount || cards.Distinct().Count() != cards.Count ? $"Choose {HeartsRules.PassCount} cards to pass"
            : !cards.All(hand.Contains) ? "You do not have those cards"
            : null;
        if (error is not null)
        {
            return false;
        }

        _passed[player] = [.. cards];
        Actions++;
        if (_passed.All(p => p is not null))
        {
            ExchangeCards();
        }

        return true;
    }

    /// <inheritdoc />
    public bool TryChooseMoon(int player, bool addToOthers, out string? error)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(player);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(player, PlayerCount);
        error = Phase == HeartsPhase.GameOver ? "The game is over"
            : Phase != HeartsPhase.MoonChoice || player != MoonShooter ? "Only a player who shot the moon chooses how it scores"
            : null;
        if (error is not null)
        {
            return false;
        }

        Score(player, addToOthers);
        return true;
    }

    /// <inheritdoc />
    protected override string? RuleError(int player, Card card)
    {
        var hand = Hand(player);
        var firstTrick = TricksWon.Sum() == 0;
        if (Trick.Count == 0)
        {
            return firstTrick && card != HeartsRules.TwoOfClubs ? "Lead the 2♣"
                : card.Suit == Suit.Hearts && !HeartsBroken && hand.Any(c => c.Suit != Suit.Hearts) ? "Hearts are not broken yet"
                : null;
        }

        return firstTrick && Rules.NoPointsOnFirstTrick && HeartsRules.Points(card) > 0 && hand.Any(c => HeartsRules.Points(c) == 0)
            ? "No points on the first trick: play another card"
            : null;
    }

    /// <inheritdoc />
    protected override void OnCardPlayed(int player, Card card)
    {
        _drawnCards.Acting(player);
        HeartsBroken |= card.Suit == Suit.Hearts;
    }

    /// <summary>
    /// Scores the hand: each player gains the points they took, unless one took all 26 (shot the moon). Then, with
    /// <see cref="HeartsRules.ShooterChooses"/>, the game waits for the shooter's choice; otherwise every other player
    /// gains 26.
    /// </summary>
    protected override void OnHandPlayed()
    {
        var shooter = Array.IndexOf(Enumerable.Range(0, PlayerCount).Select(HandPoints).ToArray(), HeartsRules.AllPoints);
        if (shooter >= 0 && Rules.ShooterChooses)
        {
            MoonShooter = shooter;
            Phase = HeartsPhase.MoonChoice;
            Actions++;
            return;
        }

        Score(shooter >= 0 ? shooter : null, addToOthers: true);
    }

    /// <summary>
    /// Adds the hand's points to the scores: those each player took, or when <paramref name="moon"/> shot the moon, 26 for
    /// every other player (<paramref name="addToOthers"/>) or 26 off the shooter's score. Once a player has 100 or more,
    /// the game is over and the lowest score wins.
    /// </summary>
    private void Score(int? moon, bool addToOthers)
    {
        var points = Enumerable.Range(0, PlayerCount).Select(p => moon is null ? HandPoints(p)
            : p == moon ? (addToOthers ? 0 : -HeartsRules.AllPoints)
            : addToOthers ? HeartsRules.AllPoints : 0).ToArray();
        for (var p = 0; p < PlayerCount; p++)
        {
            _scores[p] += points[p];
        }

        MoonShooter = null;
        LastResult = new HeartsHandResult(
            [.. Enumerable.Range(0, PlayerCount).Select(p => new HeartsHandPlayer(p, points[p], _scores[p]))],
            moon);
        Actions++;
        if (_scores.Max() >= HeartsRules.Target)
        {
            _winners.AddRange(Enumerable.Range(0, PlayerCount).Where(p => _scores[p] == _scores.Min()));
            Phase = HeartsPhase.GameOver;
            return;
        }

        Phase = HeartsPhase.HandOver;
    }

    /// <inheritdoc />
    protected override void StartHand()
    {
        Deal();
        HeartsBroken = false;
        Array.Fill(_passed, null);
        Array.Fill(_received, []);
        _drawnCards.Clear();
        Pass = HeartsRules.PassFor(HandNumber);
        Phase = Pass == HeartsPass.Hold ? HeartsPhase.Playing : HeartsPhase.Passing;
        if (Pass == HeartsPass.Hold)
        {
            StartPlay(HolderOfTwoOfClubs());
        }
    }

    /// <summary>Each player gets the cards passed to them, and the holder of the 2♣ leads.</summary>
    private void ExchangeCards()
    {
        for (var p = 0; p < PlayerCount; p++)
        {
            TakeFromHand(p, _passed[p]!);
        }

        for (var p = 0; p < PlayerCount; p++)
        {
            var target = HeartsRules.PassTarget(p, Pass);
            _received[target] = [.. TrickCards.Sorted(_passed[p]!)];
            AddToHand(target, _passed[p]!);
            _drawnCards.Give(target, _passed[p]!);
        }

        Phase = HeartsPhase.Playing;
        StartPlay(HolderOfTwoOfClubs());
    }

    private int HolderOfTwoOfClubs() => Enumerable.Range(0, PlayerCount).First(p => Hand(p).Contains(HeartsRules.TwoOfClubs));
}
