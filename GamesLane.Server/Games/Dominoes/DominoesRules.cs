namespace GamesLane.Server.Games.Dominoes;

/// <summary>
/// The kind of dominoes game.
/// </summary>
public enum DominoesStyle
{
    /// <summary>A player who cannot play passes.</summary>
    Block,

    /// <summary>A player who cannot play draws from the boneyard until they can.</summary>
    Draw,

    /// <summary>As <see cref="Draw"/>, and a play that makes the open ends add up to a multiple of 5 scores them.</summary>
    AllFives,

}

/// <summary>
/// What a dominoes game is waiting for.
/// </summary>
public enum DominoesPhase
{
    /// <summary>The player whose turn it is plays, draws or passes.</summary>
    Playing,

    /// <summary>A round has ended; the next one can be dealt.</summary>
    RoundOver,

    /// <summary>The game has ended.</summary>
    GameOver,
}

/// <summary>
/// What a player did on their turn.
/// </summary>
public enum DominoesActionKind
{
    Played,
    Drew,
    Passed,
    Skipped,
}

/// <summary>
/// The last action: who, what, the tile played (or null), where (see <see cref="IDominoesGame.TryPlay"/>), and the points
/// it scored (All Fives).
/// </summary>
public record DominoesAction(int Player, DominoesActionKind Kind, Tile? Tile = null, int Target = 0, int Points = 0);

/// <summary>
/// The end of round <see cref="Round"/>: the player who played their last tile (null when the round was blocked: nobody
/// could play), each player's tiles left and their pips, the points each side gained, and each side's score after the
/// round. (In All Fives, a game that reaches its target during a round ends without a result for that round.)
/// </summary>
public record DominoesRoundResult(int Round, int? Domino, bool Blocked, Tile[][] Hands, int[] Pips, int[] Points, int[] Scores);

/// <summary>
/// The rules of a game, from its options: the style, teams, score target, tile set and spinner.
/// </summary>
public record DominoesRules(
    DominoesStyle Style = DominoesStyle.Draw,
    bool Teams = false,
    int Target = 100,
    int Set = 6,
    bool? Spinner = null)
{
    /// <summary>The fewest players.</summary>
    public const int MinPlayers = 2;

    /// <summary>The largest supported player count.</summary>
    public const int MaximumPlayers = 8;

    /// <summary>Whether a player who cannot play draws from the boneyard.</summary>
    public bool Draws => Style != DominoesStyle.Block;

    /// <summary>The highest double of the set.</summary>
    public int Highest => Set;

    /// <summary>The most players of this style.</summary>
    public int MaxPlayers => Teams || Set == 6 ? 4 : Style == DominoesStyle.Draw ? 6 : 8;

    /// <summary>Whether the first double can be played on all four sides.</summary>
    public bool HasSpinner => Spinner ?? Style == DominoesStyle.AllFives;

    /// <summary>The tiles dealt to each of <paramref name="players"/> players.</summary>
    public int HandSize(int players) => Set == 6 ? (players == 2 ? 7 : 5)
        : players == 2 ? 10 : players <= 4 ? 7 : players <= 6 ? 6 : 5;
}

/// <summary>
/// The options of dominoes.
/// </summary>
public static class DominoesOptions
{
    /// <summary>The key of the style option.</summary>
    public const string Style = "style";

    /// <summary>The key of the teams option (line styles).</summary>
    public const string Teams = "teams";

    /// <summary>The key of the score target option (line styles).</summary>
    public const string Target = "target";

    /// <summary>The key of the tile set option.</summary>
    public const string Set = "set";

    /// <summary>The key of the spinner option.</summary>
    public const string Spinner = "spinner";

    private static readonly GameOptionCondition WhenLine =
        new(Style, nameof(DominoesStyle.Block), nameof(DominoesStyle.Draw), nameof(DominoesStyle.AllFives));

    /// <summary>
    /// All options, in the order they are shown.
    /// </summary>
    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Style,
            "Style",
            [
                new GameOptionChoice(nameof(DominoesStyle.Draw), "Draw",
                    "Match an end of the line. Can't play? Draw from the boneyard until you can"),
                new GameOptionChoice(nameof(DominoesStyle.Block), "Block", "Match an end of the line. Can't play? Pass"),
                new GameOptionChoice(nameof(DominoesStyle.AllFives), "All Fives",
                    "As Draw, and when the open ends add up to 5, 10, 15 … you score them"),
            ],
            nameof(DominoesStyle.Draw)),
        new GameOption(
            Set,
            "Tile set",
            [
                new GameOptionChoice("6", "Double-six"),
                new GameOptionChoice("9", "Double-nine"),
            ],
            "6"),
        new GameOption(
            Spinner,
            "Spinner",
            [
                new GameOptionChoice("Yes", "Yes"),
                new GameOptionChoice("No", "No"),
            ],
            "No",
            DefaultBy: new GameOptionDefaultBy(Style, new Dictionary<string, string> { [nameof(DominoesStyle.AllFives)] = "Yes" })),
        new GameOption(
            Teams,
            "Teams",
            [
                new GameOptionChoice("No", "Every player for themselves"),
                new GameOptionChoice("Yes", "Partners", "With 4 players: two teams, partners sitting across"),
            ],
            "No",
            ShownWhen: WhenLine),
        new GameOption(
            Target,
            "Score target",
            [.. new[] { 100, 150, 250 }.Select(n => new GameOptionChoice(n.ToString(), $"{n} points"))],
            "100",
            ShownWhen: WhenLine),
    ];

    /// <summary>
    /// The rules for the chosen options (as kept by the session, with every option present and valid).
    /// </summary>
    public static DominoesRules RulesFrom(IReadOnlyDictionary<string, string> options) => new(
        Enum.TryParse<DominoesStyle>(options.GetValueOrDefault(Style), out var style) ? style : DominoesStyle.Draw,
        options.GetValueOrDefault(Teams) == "Yes",
        int.TryParse(options.GetValueOrDefault(Target), out var target) ? target : 100,
        options.GetValueOrDefault(Set) == "9" ? 9 : 6,
        options.GetValueOrDefault(Spinner) switch { "Yes" => true, "No" => false, _ => null });
}
