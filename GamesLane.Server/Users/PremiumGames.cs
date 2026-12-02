using GamesLane.Server.Data;
using GamesLane.Server.Sessions;
using Microsoft.EntityFrameworkCore;

namespace GamesLane.Server.Users;

/// <summary>
/// Reads the premium games from the database and keeps them for <see cref="RefreshInterval"/>, so a change in the table
/// takes effect within a minute, without a restart. Each read uses its own database context, so it can be a singleton.
/// If the database cannot be read, the games last read are kept (none before the first read).
/// </summary>
public class PremiumGames(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<PremiumGames> logger) : IPremiumGames
{
    /// <summary>How long the games read are kept.</summary>
    public static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

    private sealed record Snapshot(IReadOnlySet<GameType> Games, DateTimeOffset ReadAt);

    private Snapshot? _snapshot;

    /// <inheritdoc />
    public async Task<IReadOnlySet<GameType>> GetAsync()
    {
        var now = timeProvider.GetUtcNow();
        var snapshot = _snapshot;
        if (snapshot is not null && now - snapshot.ReadAt < RefreshInterval)
        {
            return snapshot.Games;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<GamesLaneDbContext>();
            var names = await db.PremiumGames.AsNoTracking().Select(g => g.GameType).ToListAsync();
            var games = UserLevelRules.ParseGames(names);
            _snapshot = new Snapshot(games, now);
            return games;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read the premium games.");
            return snapshot?.Games ?? new HashSet<GameType>();
        }
    }
}
