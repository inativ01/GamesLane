using GamesLane.Server.Data;

namespace GamesLane.Server.Moderation;

/// <summary>
/// Where the reports, the blocked users and the admins' sanctions are kept (the database). Users are given as the game hub
/// knows them, e.g. <c>user:guest:...</c>.
/// </summary>
public interface IModerationRepository
{
    /// <summary>
    /// Every sanction.
    /// </summary>
    Task<IReadOnlyList<UserSanction>> GetSanctionsAsync();

    /// <summary>
    /// Saves a sanction, replacing the user's previous one.
    /// </summary>
    Task SaveSanctionAsync(UserSanction sanction);

    /// <summary>
    /// The users <paramref name="blockerKey"/> blocked, latest first, with each person once for every user key they had.
    /// </summary>
    Task<IReadOnlyList<UserBlock>> GetBlocksAsync(string blockerKey);

    /// <summary>
    /// The users who blocked <paramref name="blockedKey"/>.
    /// </summary>
    Task<IReadOnlyList<string>> GetBlockersAsync(string blockedKey);

    /// <summary>
    /// Adds a block. Returns false if the user had already blocked the other.
    /// </summary>
    Task<bool> AddBlockAsync(UserBlock block);

    /// <summary>
    /// Ends one of <paramref name="blockerKey"/>'s blocks, with the others of the same person (<see cref="UserBlock.GroupId"/>).
    /// </summary>
    Task RemoveBlockAsync(string blockerKey, Guid id);

    /// <summary>
    /// Copies the blocks by and of <paramref name="fromKey"/> to <paramref name="toKey"/>, the same person after logging in
    /// or out.
    /// </summary>
    Task CopyBlocksAsync(string fromKey, string toKey, DateTimeOffset now);

    /// <summary>
    /// Adds <paramref name="toKey"/>, the same person as <paramref name="fromKey"/> after logging in or out, to the reports
    /// by and of them.
    /// </summary>
    Task LinkReportsAsync(string fromKey, string toKey);

    /// <summary>
    /// Deletes the blocks by and of a user whose account is deleted.
    /// </summary>
    Task DeleteBlocksAsync(string userKey);

    /// <summary>
    /// Adds a report.
    /// </summary>
    Task AddReportAsync(UserReport report);

    /// <summary>
    /// How many reports <paramref name="reporterKey"/> sent since <paramref name="since"/>, also before logging in or out.
    /// </summary>
    Task<int> CountReportsAsync(string reporterKey, DateTimeOffset since);

    /// <summary>
    /// The numbers of the chat messages <paramref name="reporterKey"/> reported in a session, also before logging in or out.
    /// </summary>
    Task<IReadOnlyList<int>> GetReportedMessagesAsync(string reporterKey, string sessionId);

    /// <summary>
    /// The report with this ID, or null.
    /// </summary>
    Task<UserReport?> FindReportAsync(Guid id);

    /// <summary>
    /// Every open report, oldest first, then the latest <paramref name="resolved"/> resolved ones.
    /// </summary>
    Task<IReadOnlyList<UserReport>> GetReportsAsync(int resolved);

    /// <summary>
    /// How many reports are open.
    /// </summary>
    Task<int> CountOpenReportsAsync();

    /// <summary>
    /// Marks a report as resolved, and with <paramref name="allOfUser"/> every open report of the same person.
    /// </summary>
    Task ResolveAsync(UserReport report, ReportResolution resolution, bool allOfUser, DateTimeOffset now);

    /// <summary>
    /// The Admin users.
    /// </summary>
    Task<IReadOnlyList<string>> GetAdminKeysAsync();

    /// <summary>
    /// Replaces a saved user's display name, deletes their picture and gives them the default icon.
    /// </summary>
    Task ResetProfileAsync(Guid userId, string name, string icon);

    /// <summary>
    /// Deletes the reports resolved before <paramref name="resolvedBefore"/>, the blocks of saved users who no longer
    /// exist, and guests' blocks made before <paramref name="guestBlocksBefore"/>. Returns how many were deleted.
    /// </summary>
    Task<int> CleanUpAsync(DateTimeOffset resolvedBefore, DateTimeOffset guestBlocksBefore);
}
