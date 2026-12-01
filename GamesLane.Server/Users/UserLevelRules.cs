using GamesLane.Server.Data;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Users;

/// <summary>
/// Access granted by a user's database-backed level.
/// </summary>
public static class UserLevelRules
{
    /// <summary>
    /// Games available to Premium and Admin users.
    /// </summary>
    public static IReadOnlySet<GameType> RestrictedGames { get; } = new HashSet<GameType> { GameType.Spades, GameType.Dominoes };

    /// <summary>
    /// Games available only to Admin users.
    /// </summary>
    public static IReadOnlySet<GameType> AdminOnlyGames { get; } = new HashSet<GameType> { GameType.Rummy };

    /// <summary>
    /// Whether a user can open the admin page and the all-cards page.
    /// </summary>
    public static bool IsAdmin(UserLevel? level) => level == UserLevel.Admin;

    /// <summary>
    /// Whether a user can start or join a public game of this type.
    /// </summary>
    public static bool CanStart(UserLevel? level, GameType gameType) =>
        AdminOnlyGames.Contains(gameType)
            ? IsAdmin(level)
            : !RestrictedGames.Contains(gameType) || level is UserLevel.Premium or UserLevel.Admin;
}
