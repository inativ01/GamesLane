using GamesLane.Server.Data;
using GamesLane.Server.Sessions;
using Microsoft.EntityFrameworkCore;

namespace GamesLane.Server.Users;

/// <summary>
/// Reads the games' settings and search keywords from the database and keeps them for <see cref="RefreshInterval"/>, so a change in the
/// tables takes effect within a minute, without a restart. Each read uses its own database context, so it can be a
/// singleton. If the database cannot be read, the settings last read are kept (none before the first read).
/// </summary>
public class GameCatalog(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<GameCatalog> logger) : IGameCatalog
{
    /// <summary>How long the settings read are kept.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

    private static readonly GameCatalogSnapshot Empty = new(new Dictionary<GameType, int>(), new HashSet<GameType>(),
        new Dictionary<GameType, IReadOnlyList<string>>());

    private sealed record Snapshot(GameCatalogSnapshot Catalog, DateTimeOffset ReadAt);

    private Snapshot? _snapshot;

    /// <inheritdoc />
    public async Task<GameCatalogSnapshot> GetAsync()
    {
        var now = timeProvider.GetUtcNow();
        var snapshot = _snapshot;
        if (snapshot is not null && now - snapshot.ReadAt < RefreshInterval)
        {
            return snapshot.Catalog;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GamesLaneDbContext>();
            var catalog = Parse(await db.Games.AsNoTracking().ToListAsync(), await db.GameKeywords.AsNoTracking().ToListAsync());
            _snapshot = new Snapshot(catalog, now);
            return catalog;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the games' settings.");
            return snapshot?.Catalog ?? Empty;
        }
    }

    /// <summary>
    /// The settings in <paramref name="rows"/> and the keywords in <paramref name="keywords"/>, leaving out rows whose
    /// name is not a <see cref="GameType"/> and blank keywords.
    /// </summary>
    public static GameCatalogSnapshot Parse(IEnumerable<Game> rows, IEnumerable<GameKeyword> keywords)
    {
        var games = rows
            .Where(row => IsGameType(row.GameType))
            .Select(row => (Type: Enum.Parse<GameType>(row.GameType), Row: row))
            .ToList();
        return new GameCatalogSnapshot(
            games.ToDictionary(game => game.Type, game => game.Row.SortPriority),
            games.Where(game => game.Row.IsPremium).Select(game => game.Type).ToHashSet(),
            keywords
                .Where(row => IsGameType(row.GameType) && !string.IsNullOrWhiteSpace(row.Keyword))
                .GroupBy(row => Enum.Parse<GameType>(row.GameType), row => row.Keyword.Trim())
                .ToDictionary(game => game.Key, IReadOnlyList<string> (game) => [.. game.Order(StringComparer.Ordinal)]));
    }

    private static bool IsGameType(string name) =>
        Enum.TryParse<GameType>(name, out var type) && Enum.IsDefined(type) && type.ToString() == name;
}
