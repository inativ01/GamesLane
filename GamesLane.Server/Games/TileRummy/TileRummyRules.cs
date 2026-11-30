namespace GamesLane.Server.Games.TileRummy;

/// <summary>
/// What a Tile Rummy game is waiting for.
/// </summary>
public enum TileRummyPhase
{
    /// <summary>The player whose turn it is changes the table, then ends their turn, or draws.</summary>
    Playing,

    /// <summary>A round has ended; the next one can be dealt.</summary>
    RoundOver,

    /// <summary>The game has ended.</summary>
    GameOver,
}

/// <summary>
/// How a turn ended.
/// </summary>
public enum TileRummyActionKind
{
    /// <summary>The player played tiles from their rack.</summary>
    Played,

    /// <summary>The player drew a tile.</summary>
    Drew,

    /// <summary>The player passed (the pool is empty).</summary>
    Passed,

    /// <summary>The turn timer ran out: the table went back as it was, and the player drew penalty tiles.</summary>
    TimedOut,

    /// <summary>The player was absent, and the others skipped their turn.</summary>
    Skipped,
}

/// <summary>
/// The last turn: who, how it ended, and how many tiles were played or drawn.
/// </summary>
public record TileRummyAction(int Player, TileRummyActionKind Kind, int Tiles = 0);

/// <summary>
/// The end of round <see cref="Round"/>: the player who played their last tile (null when nobody could: the pool ran out
/// and every player passed), each player's tiles left and what they count for, the points each gained (negative for a
/// loss), and each score after the round.
/// </summary>
public record TileRummyRoundResult(int Round, int? Winner, bool Blocked, RummyTile[][] Hands, int[] Penalties, int[] Points, int[] Scores);

/// <summary>
/// The rules of a game, from its options: the points a player's first play must be worth (0 for none), the score that
/// ends the game, and the seconds of a turn (0 for no timer).
/// </summary>
public record TileRummyRules(int Opening = 30, int Target = 100, int TurnSeconds = 120)
{
    /// <summary>The fewest players.</summary>
    public const int MinPlayers = 2;

    /// <summary>The most players.</summary>
    public const int MaxPlayers = 4;

    /// <summary>The tiles dealt to each player.</summary>
    public const int HandSize = 14;

    /// <summary>The tiles drawn when the turn timer runs out.</summary>
    public const int PenaltyTiles = 3;
}

/// <summary>
/// The options of Tile Rummy.
/// </summary>
public static class TileRummyOptions
{
    /// <summary>The key of the first play option.</summary>
    public const string Opening = "opening";

    /// <summary>The key of the score target option.</summary>
    public const string Target = "target";

    /// <summary>The key of the turn timer option.</summary>
    public const string Timer = "timer";

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Opening,
            "First play",
            [
                new GameOptionChoice("30", "30 points", "Each player's first play must add up to 30 points or more, from their own tiles."),
                new GameOptionChoice("50", "50 points", "Each player's first play must add up to 50 points or more, from their own tiles."),
                new GameOptionChoice("0", "Any", "Players may play any set at any time."),
            ],
            "30"),
        new GameOption(
            Target,
            "Score target",
            [.. new[] { 50, 100, 200 }.Select(n => new GameOptionChoice(n.ToString(), $"{n} points"))],
            "100"),
        new GameOption(
            Timer,
            "Turn timer",
            [
                new GameOptionChoice("60", "1 minute", "When time runs out, the table goes back as it was and the player draws 3 tiles."),
                new GameOptionChoice("120", "2 minutes", "When time runs out, the table goes back as it was and the player draws 3 tiles."),
                new GameOptionChoice("180", "3 minutes", "When time runs out, the table goes back as it was and the player draws 3 tiles."),
                new GameOptionChoice("0", "Off"),
            ],
            "120"),
    ];

    /// <summary>
    /// The rules for the chosen options (as kept by the session, with every option present and valid).
    /// </summary>
    public static TileRummyRules RulesFrom(IReadOnlyDictionary<string, string> options) => new(
        int.TryParse(options.GetValueOrDefault(Opening), out var opening) ? opening : 30,
        int.TryParse(options.GetValueOrDefault(Target), out var target) ? target : 100,
        int.TryParse(options.GetValueOrDefault(Timer), out var seconds) ? seconds : 120);
}
