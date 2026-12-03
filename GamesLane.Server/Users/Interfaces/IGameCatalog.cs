using GamesLane.Server.Sessions;

namespace GamesLane.Server.Users;

/// <summary>
/// The <c>Games</c> table as read: each game's sort priority (games without a row are left out), and the games only
/// Premium and Admin users can find and start.
/// </summary>
public record GameCatalogSnapshot(IReadOnlyDictionary<GameType, int> SortPriorities, IReadOnlySet<GameType> Premium);

/// <summary>
/// The games' settings, from the <c>Games</c> table.
/// </summary>
public interface IGameCatalog
{
    /// <summary>
    /// The games' settings, read again from the database at most once every <see cref="GameCatalog.RefreshInterval"/>.
    /// </summary>
    Task<GameCatalogSnapshot> GetAsync();
}
