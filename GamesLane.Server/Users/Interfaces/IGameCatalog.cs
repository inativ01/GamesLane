using GamesLane.Server.Sessions;

namespace GamesLane.Server.Users;

/// <summary>
/// The <c>Games</c> and <c>GameKeywords</c> tables as read: each game's sort priority (games without a row are left out),
/// the games only Premium and Admin users can find and start, and each game's search keywords (games without any are left out).
/// </summary>
public record GameCatalogSnapshot(IReadOnlyDictionary<GameType, int> SortPriorities, IReadOnlySet<GameType> Premium,
    IReadOnlyDictionary<GameType, IReadOnlyList<string>> Keywords);

/// <summary>
/// The games' settings and search keywords, from the <c>Games</c> and <c>GameKeywords</c> tables.
/// </summary>
public interface IGameCatalog
{
    /// <summary>
    /// The games' settings, read again from the database at most once every <see cref="GameCatalog.RefreshInterval"/>.
    /// </summary>
    Task<GameCatalogSnapshot> GetAsync();
}
