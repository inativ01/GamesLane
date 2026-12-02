using GamesLane.Server.Data;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Users;

/// <summary>
/// Access granted by a user's database-backed level.
/// </summary>
public static class UserLevelRules
{
    /// <summary>
    /// The games named in the <c>PremiumGames</c> table, leaving out names that are not a <see cref="GameType"/>.
    /// </summary>
    public static IReadOnlySet<GameType> ParseGames(IEnumerable<string> names) =>
        names.Where(name => Enum.TryParse<GameType>(name, out var type) && type.ToString() == name)
            .Select(Enum.Parse<GameType>)
            .ToHashSet();

    /// <summary>
    /// Whether a user can open the admin page and the all-cards page.
    /// </summary>
    public static bool IsAdmin(UserLevel? level) => level == UserLevel.Admin;

    /// <summary>
    /// Whether a user can start or join a public game of this type: any game, except the
    /// <paramref name="premiumGames"/> only for Premium and Admin users.
    /// </summary>
    public static bool CanStart(UserLevel? level, GameType gameType, IReadOnlySet<GameType> premiumGames) =>
        !premiumGames.Contains(gameType) || level is UserLevel.Premium or UserLevel.Admin;
}
