using GamesLane.Server.Data;
using Microsoft.EntityFrameworkCore;

namespace GamesLane.Server.Moderation;

/// <summary>
/// Keeps the reports, blocks and sanctions in the database. Each call uses its own database context, so it can be used by
/// services that live as long as the server.
/// </summary>
public class ModerationRepository(IServiceScopeFactory scopeFactory) : IModerationRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<UserSanction>> GetSanctionsAsync() =>
        await Use(db => db.UserSanctions.AsNoTracking().ToListAsync());

    /// <inheritdoc />
    public Task SaveSanctionAsync(UserSanction sanction) =>
        Use(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "UserSanctions" ("UserKey", "BannedAt", "RemovedName", "RemovedIcon")
            VALUES ({sanction.UserKey}, {sanction.BannedAt}, {sanction.RemovedName}, {sanction.RemovedIcon})
            ON CONFLICT ("UserKey")
            DO UPDATE SET "BannedAt" = EXCLUDED."BannedAt", "RemovedName" = EXCLUDED."RemovedName", "RemovedIcon" = EXCLUDED."RemovedIcon"
            """));

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserBlock>> GetBlocksAsync(string blockerKey) =>
        await Use(db => db.UserBlocks.AsNoTracking().Where(b => b.BlockerKey == blockerKey).OrderByDescending(b => b.CreatedAt).ToListAsync());

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetBlockersAsync(string blockedKey) =>
        await Use(db => db.UserBlocks.Where(b => b.BlockedKey == blockedKey).Select(b => b.BlockerKey).ToListAsync());

    /// <inheritdoc />
    public async Task<bool> AddBlockAsync(UserBlock block) =>
        await Use(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "UserBlocks" ("Id", "BlockerKey", "BlockedKey", "BlockedName", "CreatedAt")
            VALUES ({block.Id}, {block.BlockerKey}, {block.BlockedKey}, {block.BlockedName}, {block.CreatedAt})
            ON CONFLICT ("BlockerKey", "BlockedKey") DO NOTHING
            """)) > 0;

    /// <inheritdoc />
    public Task RemoveBlockAsync(string blockerKey, Guid id) =>
        Use(db => db.UserBlocks.Where(b => b.BlockerKey == blockerKey && b.Id == id).ExecuteDeleteAsync());

    /// <inheritdoc />
    public Task CopyBlocksAsync(string fromKey, string toKey, DateTimeOffset now) =>
        Use(db => db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "UserBlocks" ("Id", "BlockerKey", "BlockedKey", "BlockedName", "CreatedAt")
            SELECT gen_random_uuid(), {toKey}, "BlockedKey", "BlockedName", {now} FROM "UserBlocks"
            WHERE "BlockerKey" = {fromKey} AND "BlockedKey" <> {toKey}
            UNION ALL
            SELECT gen_random_uuid(), "BlockerKey", {toKey}, "BlockedName", {now} FROM "UserBlocks"
            WHERE "BlockedKey" = {fromKey} AND "BlockerKey" <> {toKey}
            ON CONFLICT ("BlockerKey", "BlockedKey") DO NOTHING
            """));

    /// <inheritdoc />
    public Task DeleteBlocksAsync(string userKey) =>
        Use(db => db.UserBlocks.Where(b => b.BlockerKey == userKey || b.BlockedKey == userKey).ExecuteDeleteAsync());

    /// <inheritdoc />
    public Task AddReportAsync(UserReport report) => Use(db =>
    {
        db.UserReports.Add(report);
        return db.SaveChangesAsync();
    });

    /// <inheritdoc />
    public Task<int> CountReportsAsync(string reporterKey, DateTimeOffset since) =>
        Use(db => db.UserReports.CountAsync(r => r.ReporterKey == reporterKey && r.CreatedAt >= since));

    /// <inheritdoc />
    public async Task<IReadOnlyList<int>> GetReportedMessagesAsync(string reporterKey, string sessionId) =>
        await Use(db => db.UserReports.Where(r => r.ReporterKey == reporterKey && r.SessionId == sessionId && r.MessageNumber != null)
            .Select(r => r.MessageNumber!.Value).ToListAsync());

    /// <inheritdoc />
    public Task<UserReport?> FindReportAsync(Guid id) =>
        Use(db => db.UserReports.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id));

    /// <inheritdoc />
    public async Task<IReadOnlyList<UserReport>> GetReportsAsync(int resolved) => await Use(async db =>
    {
        var reports = await db.UserReports.AsNoTracking().Where(r => r.ResolvedAt == null).OrderBy(r => r.CreatedAt).ToListAsync();
        reports.AddRange(await db.UserReports.AsNoTracking().Where(r => r.ResolvedAt != null)
            .OrderByDescending(r => r.ResolvedAt).Take(resolved).ToListAsync());
        return reports;
    });

    /// <inheritdoc />
    public Task<int> CountOpenReportsAsync() => Use(db => db.UserReports.CountAsync(r => r.ResolvedAt == null));

    /// <inheritdoc />
    public Task ResolveAsync(UserReport report, ReportResolution resolution, bool allOfUser, DateTimeOffset now) =>
        Use(db => db.UserReports
            .Where(r => r.Id == report.Id || (allOfUser && r.ReportedKey == report.ReportedKey && r.ResolvedAt == null))
            .ExecuteUpdateAsync(r => r.SetProperty(x => x.ResolvedAt, now).SetProperty(x => x.Resolution, resolution)));

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetAdminKeysAsync() =>
        [.. (await Use(db => db.Users.Where(u => u.UserLevel == UserLevel.Admin).Select(u => u.Id).ToListAsync())).Select(id => $"user:{id}")];

    /// <inheritdoc />
    public Task ResetProfileAsync(Guid userId, string name, string icon) => Use(async db =>
    {
        await db.UserIcons.Where(i => i.UserId == userId).ExecuteDeleteAsync();
        return await db.Users.Where(u => u.Id == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.DisplayName, name).SetProperty(x => x.Icon, icon));
    });

    /// <inheritdoc />
    public Task<int> CleanUpAsync(DateTimeOffset resolvedBefore, DateTimeOffset guestBlocksBefore) => Use(async db =>
        await db.UserReports.Where(r => r.ResolvedAt < resolvedBefore).ExecuteDeleteAsync()
        + await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM "UserBlocks" b
            WHERE (b."BlockerKey" LIKE 'user:guest:%' AND b."CreatedAt" < {guestBlocksBefore})
               OR (b."BlockerKey" NOT LIKE 'user:guest:%' AND NOT EXISTS (SELECT 1 FROM "Users" u WHERE b."BlockerKey" = 'user:' || u."Id"::text))
            """));

    private async Task<T> Use<T>(Func<GamesLaneDbContext, Task<T>> action)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<GamesLaneDbContext>());
    }
}
