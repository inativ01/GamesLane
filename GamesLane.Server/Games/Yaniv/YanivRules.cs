using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Games.Yaniv;

/// <summary>
/// When a Yaniv game ends.
/// </summary>
public enum YanivEndMode
{
    /// <summary>One round: its winner wins the game.</summary>
    OneRound,

    /// <summary>Round after round: a player whose points go above the target is out; the last player left wins.</summary>
    Score,
}

/// <summary>
/// What a Yaniv game is waiting for.
/// </summary>
public enum YanivPhase
{
    /// <summary>The player to play discards and takes a card, or calls Yaniv.</summary>
    Playing,

    /// <summary>A round of a game to a score target has ended; the next round can start.</summary>
    RoundOver,

    /// <summary>The game has ended.</summary>
    GameOver,
}

/// <summary>
/// A player's turn: the cards they discarded (a straight from lowest to highest), and whether they took the open pile's
/// top card (<see cref="Taken"/>) or a card from the closed pile. <see cref="Skipped"/> when an absent player's turn was
/// skipped; <see cref="Passed"/> when the player passed their last turn after a Yaniv call.
/// </summary>
public record YanivTurn(int Player, Card[] Cards, bool TookOpen, Card[] Taken, bool Skipped = false, bool Passed = false);

/// <summary>
/// A player at the end of a round: their cards, their hand score, the points they gained (with the Assaf penalty), whether
/// the bonus took points off and how many (<see cref="BonusPoints"/>), their points after the round, and whether they are out.
/// </summary>
public record YanivRoundPlayer(int Player, Card[] Cards, int HandScore, int Points, bool Bonus, int BonusPoints, int Score, bool IsOut);

/// <summary>
/// The end of a round: who called Yaniv, who won the round (the caller, or the lowest hand if the caller was Assaf), and
/// each player who played it.
/// </summary>
public record YanivRoundResult(int Caller, int Winner, bool Assaf, YanivRoundPlayer[] Players);

/// <summary>
/// The scores at which the bonus applies when a player lands on them exactly.
/// </summary>
public enum YanivBonusAt
{
    /// <summary>A multiple of 100 (100, 200, 300).</summary>
    Hundreds,

    /// <summary>A multiple of 50.</summary>
    Fifties,
}

/// <summary>
/// What the bonus takes off a score.
/// </summary>
public enum YanivBonusBy
{
    /// <summary>Half the score.</summary>
    Half,

    /// <summary>50 points.</summary>
    Fifty,
}

/// <summary>
/// The rules of a game, from its options: when it ends, the points that put a player out (with <see cref="YanivEndMode.Score"/>),
/// the highest hand score with which a player may call Yaniv, whether every other player then plays one last turn
/// (<see cref="ExtraTurns"/>), whether the caller wins a tie (<see cref="CallerWinsTies"/>, else the caller is Assaf when
/// another hand is as low), whether jokers stand for cards in a set of the same value as well as in a straight, and the
/// bonus of a player who lands exactly on a score (with <see cref="YanivEndMode.Score"/>).
/// </summary>
public record YanivRules(
    YanivEndMode End = YanivEndMode.Score,
    int Target = 200,
    int CallLimit = 5,
    bool ExtraTurns = false,
    bool CallerWinsTies = false,
    bool JokersInSets = false,
    YanivBonusAt BonusAt = YanivBonusAt.Hundreds,
    YanivBonusBy BonusBy = YanivBonusBy.Half)
{
    /// <summary>The fewest players.</summary>
    public const int MinPlayers = 2;

    /// <summary>The most players.</summary>
    public const int MaxPlayers = 5;

    /// <summary>The cards dealt to each player.</summary>
    public const int HandSize = 5;

    /// <summary>The points added to the hand score of a caller who is Assaf.</summary>
    public const int AssafPenalty = 30;

    /// <summary>The points taken off by the bonus <see cref="YanivBonusBy.Fifty"/>.</summary>
    public const int BonusPoints = 50;

    /// <summary>
    /// The points the bonus takes off <paramref name="score"/>, a score reached this round, or 0 when it does not apply.
    /// </summary>
    public int BonusFor(int score) =>
        End != YanivEndMode.Score || score <= 0 || score % (BonusAt == YanivBonusAt.Hundreds ? 100 : 50) != 0 ? 0
        : BonusBy == YanivBonusBy.Half ? score - score / 2
        : BonusPoints;
}

/// <summary>
/// The options of Yaniv.
/// </summary>
public static class YanivOptions
{
    /// <summary>The key of the option for when the game ends.</summary>
    public const string End = "end";

    /// <summary>The key of the score target option (with <see cref="YanivEndMode.Score"/>).</summary>
    public const string Target = "target";

    /// <summary>The key of the option for the highest hand score with which a player may call Yaniv.</summary>
    public const string CallLimit = "callLimit";

    /// <summary>The key of the option for the last turns after a Yaniv call.</summary>
    public const string ExtraTurns = "extraTurns";

    /// <summary>The key of the option for a tie with the caller.</summary>
    public const string Tie = "tie";

    /// <summary>The key of the option for where jokers can be used.</summary>
    public const string Jokers = "jokers";

    /// <summary>The key of the option for the scores the bonus applies at (with <see cref="YanivEndMode.Score"/>).</summary>
    public const string BonusAt = "bonusAt";

    /// <summary>The key of the option for what the bonus takes off (with <see cref="YanivEndMode.Score"/>).</summary>
    public const string BonusBy = "bonusBy";

    private const string CallerWins = "CallerWins";
    private const string StraightOrSet = "StraightOrSet";

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            End,
            "Game end",
            [
                new GameOptionChoice(nameof(YanivEndMode.OneRound), "One round", "The winner of the round wins the game"),
                new GameOptionChoice(nameof(YanivEndMode.Score), "Score target",
                    "Round after round, each player gains their hand score. Above the target, a player is out; the last player left wins"),
            ],
            nameof(YanivEndMode.Score)),
        new GameOption(
            Target,
            "Score target",
            [.. new[] { 100, 150, 200, 300 }.Select(n => new GameOptionChoice(n.ToString(), $"{n} points"))],
            "200",
            ShownWhen: new GameOptionCondition(End, nameof(YanivEndMode.Score))),
        new GameOption(
            CallLimit,
            "Call Yaniv with",
            [
                new GameOptionChoice("5", "5 points or less"),
                new GameOptionChoice("7", "7 points or less"),
            ],
            "5"),
        new GameOption(
            ExtraTurns,
            "After Yaniv",
            [
                new GameOptionChoice("No", "The round ends at once", "The hands are shown as soon as Yaniv is called"),
                new GameOptionChoice("Yes", "Everyone plays one last turn",
                    "Every other player plays one more turn, or passes to keep their hand"),
            ],
            "No"),
        new GameOption(
            Tie,
            "A tie with the caller",
            [
                new GameOptionChoice("CallerLoses", "The caller loses",
                    "When another hand is as low as the caller's or lower, the caller is Assaf and gets 30 extra points"),
                new GameOptionChoice(CallerWins, "The caller wins", "The caller is Assaf only when another hand is lower"),
            ],
            "CallerLoses"),
        new GameOption(
            Jokers,
            "Jokers",
            [
                new GameOptionChoice("Straight", "Only in a straight", "A joker stands for any card in a straight"),
                new GameOptionChoice(StraightOrSet, "In a straight or a set",
                    "A joker stands for any card in a straight or in 2 to 4 cards of the same value"),
            ],
            "Straight"),
        new GameOption(
            BonusAt,
            "Bonus at a score of exactly",
            [
                new GameOptionChoice(nameof(YanivBonusAt.Hundreds), "A multiple of 100"),
                new GameOptionChoice(nameof(YanivBonusAt.Fifties), "A multiple of 50"),
            ],
            nameof(YanivBonusAt.Hundreds),
            ShownWhen: new GameOptionCondition(End, nameof(YanivEndMode.Score))),
        new GameOption(
            BonusBy,
            "Bonus",
            [
                new GameOptionChoice(nameof(YanivBonusBy.Half), "Half the score", "The score is halved, for example 200 becomes 100"),
                new GameOptionChoice(nameof(YanivBonusBy.Fifty), "50 points off", "50 points come off the score"),
            ],
            nameof(YanivBonusBy.Half),
            ShownWhen: new GameOptionCondition(End, nameof(YanivEndMode.Score))),
    ];

    /// <summary>
    /// The rules for the chosen options (as kept by the session, with every option present and valid).
    /// </summary>
    public static YanivRules RulesFrom(IReadOnlyDictionary<string, string> options) => new(
        Enum.TryParse<YanivEndMode>(options.GetValueOrDefault(End), out var end) ? end : YanivEndMode.Score,
        int.TryParse(options.GetValueOrDefault(Target), out var target) ? target : 200,
        int.TryParse(options.GetValueOrDefault(CallLimit), out var limit) ? limit : 5,
        options.GetValueOrDefault(ExtraTurns) == "Yes",
        options.GetValueOrDefault(Tie) == CallerWins,
        options.GetValueOrDefault(Jokers) == StraightOrSet,
        Enum.TryParse<YanivBonusAt>(options.GetValueOrDefault(BonusAt), out var at) ? at : YanivBonusAt.Hundreds,
        Enum.TryParse<YanivBonusBy>(options.GetValueOrDefault(BonusBy), out var by) ? by : YanivBonusBy.Half);
}
