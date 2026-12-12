using GamesLane.Server.Games;

namespace GamesLane.Server.Games.Canasta;

/// <summary>
/// The scoring target for a Canasta game.
/// </summary>
public record CanastaRules(int Target = 5000);

/// <summary>
/// The choices for a Canasta game.
/// </summary>
public static class CanastaOptions
{
    public const string Players = "players";
    public const string Target = "target";

    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Players,
            "Players",
            [
                new GameOptionChoice("4", "4 players (teams)"),
                new GameOptionChoice("2", "2 players"),
            ],
            "4"),
        new GameOption(
            Target,
            "Game target",
            [
                new GameOptionChoice("3000", "3,000 points"),
                new GameOptionChoice("5000", "5,000 points"),
                new GameOptionChoice("7000", "7,000 points"),
            ],
            "5000"),
    ];

    public static int PlayerCount(IReadOnlyDictionary<string, string> options) =>
        options.GetValueOrDefault(Players) == "2" ? 2 : 4;

    public static CanastaRules RulesFrom(IReadOnlyDictionary<string, string> options) =>
        new(int.TryParse(options.GetValueOrDefault(Target), out var target) ? target : 5000);
}
