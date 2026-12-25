using GamesLane.Server.Data;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Users;

/// <summary>
/// The cards a game can be played with, of the styles in <see cref="UserSettings"/>, and its default ones.
/// </summary>
public record GameCardStyles(string Default, IReadOnlyList<string> Styles);

/// <summary>
/// Which cards each user sees in each game: those they chose in the game, otherwise the ones they prefer in their profile,
/// otherwise (also when the game does not have them) the game's default ones. The pages have the same rule and the same
/// games (<c>GAME_CARDS</c> and <c>gameCards</c> in common.js, checked by a test).
/// </summary>
public static class CardPreferences
{
    private static readonly GameCardStyles CardsOnly = new(UserSettings.NewCards, [UserSettings.NewCards, UserSettings.ClassicCards]);

    private static readonly GameCardStyles CardsOrTiles = new(UserSettings.NewCards,
        [UserSettings.NewCards, UserSettings.ClassicCards, UserSettings.TileCards]);

    /// <summary>
    /// The games whose cards a user can choose. Poker Heist, Canasta and Spit have no tiles, which never overlap; Final
    /// Card always has its own cards.
    /// </summary>
    public static IReadOnlyDictionary<GameType, GameCardStyles> Games { get; } = new Dictionary<GameType, GameCardStyles>
    {
        [GameType.PokerHeist] = CardsOnly,
        [GameType.RichManPoorMan] = CardsOrTiles,
        [GameType.Yaniv] = CardsOrTiles,
        [GameType.Hearts] = CardsOrTiles,
        [GameType.Spades] = CardsOrTiles,
        [GameType.TileRummy] = CardsOrTiles with { Default = UserSettings.TileCards },
        [GameType.ClassicRummy] = CardsOrTiles,
        [GameType.Speed] = CardsOrTiles,
        [GameType.Spit] = CardsOnly,
        [GameType.Canasta] = CardsOnly,
    };

    /// <summary>
    /// The style <paramref name="game"/>'s cards are drawn in for a user with <paramref name="settings"/>. Without a game,
    /// or in one without a choice of cards, GamesLane cards.
    /// </summary>
    public static string StyleFor(UserSettings? settings, GameType? game)
    {
        if (game is not { } type || !Games.TryGetValue(type, out var cards))
        {
            return UserSettings.NewCards;
        }

        return new[] { settings?.GameCards?.GetValueOrDefault(type.ToString()), settings?.Cards }
            .FirstOrDefault(style => style is not null && cards.Styles.Contains(style)) ?? cards.Default;
    }

    /// <summary>
    /// Whether every change is of a game with a choice of cards, and to a style that game has or to "" (see <see cref="Merge"/>).
    /// </summary>
    public static bool AreValid(IReadOnlyDictionary<string, string> changes) =>
        changes.All(change => IsValid(change.Key, change.Value) || (change.Value == "" && Games.Any(entry => entry.Key.ToString() == change.Key)));

    /// <summary>The choices with the changes made: "" removes a game's choice, and games without a change keep theirs.</summary>
    public static IReadOnlyDictionary<string, string> Merge(IReadOnlyDictionary<string, string> chosen, IReadOnlyDictionary<string, string> changes) =>
        chosen.Where(choice => !changes.ContainsKey(choice.Key)).Concat(changes.Where(change => change.Value != ""))
            .ToDictionary(choice => choice.Key, choice => choice.Value);

    /// <summary>The choices as saved with the user, or null when there are none.</summary>
    public static string? Format(IReadOnlyDictionary<string, string> chosen) =>
        chosen.Count == 0 ? null : string.Join(',', chosen.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));

    /// <summary>The choices saved with the user, without any that are no longer valid.</summary>
    public static IReadOnlyDictionary<string, string> Parse(string? saved) =>
        (saved ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(choice => choice.Split('='))
            .Where(choice => choice.Length == 2 && IsValid(choice[0], choice[1]))
            .ToDictionary(choice => choice[0], choice => choice[1]);

    private static bool IsValid(string game, string style) =>
        Games.Any(entry => entry.Key.ToString() == game && entry.Value.Styles.Contains(style));
}
