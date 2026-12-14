using GamesLane.Server.Games;

namespace GamesLane.Server.Games.Canasta;

/// <summary>
/// The rule set, after Pagat's names: Classic (Traditional) Canasta, or Modern American Canasta (four players).
/// </summary>
public enum CanastaVariant
{
    Classic,
    ModernAmerican,
}

/// <summary>
/// The rule set and the scoring target for a Canasta game.
/// </summary>
public record CanastaRules(int Target = 5000, CanastaVariant Variant = CanastaVariant.Classic)
{
    public const int ModernTarget = 8500;
}

/// <summary>
/// The choices for a Canasta game.
/// </summary>
public static class CanastaOptions
{
    public const string Players = "players";
    public const string Target = "target";
    public const string Variant = "rules";

    public static IReadOnlyList<GameOption> All { get; } =
    [
        new GameOption(
            Variant,
            "Rules",
            [
                new GameOptionChoice(nameof(CanastaVariant.Classic), "Classic (Traditional) Canasta",
                    "2 players, or 4 in partnerships, to 3,000, 5,000 or 7,000"),
                new GameOptionChoice(nameof(CanastaVariant.ModernAmerican), "Modern American Canasta",
                    "4 players in partnerships, to 8,500"),
            ],
            nameof(CanastaVariant.Classic)),
        new GameOption(
            Players,
            "Players",
            [
                new GameOptionChoice("4", "4 players (teams)"),
                new GameOptionChoice("2", "2 players"),
            ],
            "4",
            ShownWhen: new GameOptionCondition(Variant, nameof(CanastaVariant.Classic))),
        new GameOption(
            Target,
            "Game target",
            [
                new GameOptionChoice("3000", "3,000 points"),
                new GameOptionChoice("5000", "5,000 points"),
                new GameOptionChoice("7000", "7,000 points"),
            ],
            "5000",
            ShownWhen: new GameOptionCondition(Variant, nameof(CanastaVariant.Classic))),
    ];

    public static bool IsModern(IReadOnlyDictionary<string, string> options) =>
        options.GetValueOrDefault(Variant) == nameof(CanastaVariant.ModernAmerican);

    public static int PlayerCount(IReadOnlyDictionary<string, string> options) =>
        !IsModern(options) && options.GetValueOrDefault(Players) == "2" ? 2 : 4;

    public static CanastaRules RulesFrom(IReadOnlyDictionary<string, string> options) =>
        IsModern(options)
            ? new(CanastaRules.ModernTarget, CanastaVariant.ModernAmerican)
            : new(int.TryParse(options.GetValueOrDefault(Target), out var target) ? target : 5000);
}
