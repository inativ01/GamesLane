using System.Collections.Concurrent;
using System.Security.Claims;
using GamesLane.Server.Auth;
using GamesLane.Server.Data;
using GamesLane.Server.Hubs;
using GamesLane.Server.Notifications;
using GamesLane.Server.Sessions;
using GamesLane.Server.Users;
using Microsoft.AspNetCore.SignalR;

namespace GamesLane.Server.Moderation;

/// <summary>
/// A user's report, from a game page: the reported player, the number of the reported chat message (null to report only the
/// player), why, and what the user adds in their own words. <see cref="Block"/> also blocks the player.
/// </summary>
public record ReportRequest(string? PlayerId, int? MessageNumber, ReportReason Reason, string? Details, bool Block);

/// <summary>
/// Keeps objectionable content and abusive users out: users report players and chat messages and block players, and admins
/// act on the reports by removing a message, a name or a picture, or banning the user. Every report, and every block (sent
/// as a report too), is notified to the admins' phones. The sanctions are kept in memory, and read again from the database
/// every <see cref="RefreshInterval"/>.
/// </summary>
public class ModerationService(
    IModerationRepository repository,
    IGameSessionStore store,
    IHubContext<GameHub> hub,
    ITurnNotifier turnNotifier,
    IDeviceTokenRepository devices,
    IPushSender sender,
    TimeProvider timeProvider,
    ILogger<ModerationService> logger)
{
    /// <summary>
    /// The message a session's connections receive with the player IDs of players their user blocked, when one enters.
    /// </summary>
    public const string PlayersBlocked = "PlayersBlocked";

    /// <summary>
    /// The message a session's connections receive with the numbers of chat messages an admin removed.
    /// </summary>
    public const string ChatMessagesRemoved = "ChatMessagesRemoved";

    /// <summary>
    /// The message the connections of a user receive once an admin banned them or removed their name: the page reloads.
    /// </summary>
    public const string AccountChanged = "AccountChanged";

    /// <summary>
    /// The error a banned user gets.
    /// </summary>
    public const string BannedError = "You can no longer use GamesLane, because you broke its terms of use";

    /// <summary>
    /// The name a user is shown with once theirs was removed.
    /// </summary>
    public const string ReplacementName = "Player";

    /// <summary>
    /// The most reports a user can send in an hour, blocks included.
    /// </summary>
    public const int ReportsPerHour = 20;

    private const int RecentMessageCount = 5;

    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMinutes(1);

    private readonly SemaphoreSlim _refreshing = new(1, 1);
    private ConcurrentDictionary<string, UserSanction> _sanctions = new();
    private DateTimeOffset _refreshedAt = DateTimeOffset.MinValue;

    /// <summary>
    /// Reads the sanctions from the database if they were read more than <see cref="RefreshInterval"/> ago. If that fails,
    /// those already known still apply.
    /// </summary>
    public async Task RefreshAsync()
    {
        if (timeProvider.GetUtcNow() - _refreshedAt < RefreshInterval || !await _refreshing.WaitAsync(0))
        {
            return;
        }

        try
        {
            _refreshedAt = timeProvider.GetUtcNow();
            _sanctions = new((await repository.GetSanctionsAsync()).ToDictionary(s => s.UserKey));
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load the users' sanctions.");
        }
        finally
        {
            _refreshing.Release();
        }
    }

    /// <summary>
    /// Whether the user was banned.
    /// </summary>
    public bool IsBanned(string userKey) => _sanctions.GetValueOrDefault(userKey)?.BannedAt is not null;

    /// <summary>
    /// Whether an admin removed this display name from the user, who may not take it again.
    /// </summary>
    public bool IsNameRemoved(string userKey, string? name) =>
        _sanctions.GetValueOrDefault(userKey)?.RemovedName is { } removed && removed == name?.Trim();

    /// <summary>
    /// The user in a login token issued before their name or picture was removed, with <see cref="ReplacementName"/> and
    /// the default icon instead; null if the token's are allowed.
    /// </summary>
    public ClaimsPrincipal? WithoutRemovedProfile(ClaimsPrincipal user)
    {
        if (AuthSetup.GetProfile(user) is not { } profile
            || !HasRemovedProfile(GameHub.GetUserKey(user, ""), profile))
        {
            return null;
        }

        return AuthSetup.CreateUser(AuthSetup.GetUserId(user)!, ReplacementName, UserRules.DefaultIcon, AuthSetup.GetKind(user)!);
    }

    private bool HasRemovedProfile(string userKey, PlayerProfile profile) =>
        _sanctions.GetValueOrDefault(userKey) is { } sanction
        && (sanction.RemovedName == profile.Name || (sanction.RemovedIcon is { } icon && icon == profile.Icon));

    /// <summary>
    /// Applies the sanctions to a session that may have been saved before them: removes its banned users, and the names and
    /// pictures that were removed.
    /// </summary>
    public void CleanSession(IGameSession session)
    {
        foreach (var userKey in session.UserKeys)
        {
            if (IsBanned(userKey))
            {
                session.RemoveUser(userKey);
            }
            else if (session.ProfileOf(userKey) is { } profile && HasRemovedProfile(userKey, profile))
            {
                session.ResetProfile(userKey, new PlayerProfile(ReplacementName, UserRules.DefaultIcon));
            }
        }
    }

    /// <summary>
    /// The users <paramref name="userKey"/> blocked, latest first.
    /// </summary>
    public Task<IReadOnlyList<UserBlock>> GetBlocksAsync(string userKey) => repository.GetBlocksAsync(userKey);

    /// <summary>
    /// Ends one of <paramref name="userKey"/>'s blocks.
    /// </summary>
    public Task UnblockAsync(string userKey, Guid id) => repository.RemoveBlockAsync(userKey, id);

    /// <summary>
    /// Keeps the blocks by and of a user who logged in or out, who then has another user key.
    /// </summary>
    public Task CopyBlocksAsync(string fromKey, string toKey) =>
        fromKey == toKey ? Task.CompletedTask : repository.CopyBlocksAsync(fromKey, toKey, timeProvider.GetUtcNow());

    /// <summary>
    /// Forgets the blocks by and of a user whose account is deleted.
    /// </summary>
    public Task DeleteBlocksAsync(string userKey) => repository.DeleteBlocksAsync(userKey);

    /// <summary>
    /// The users <paramref name="userKey"/> blocked. Empty if they cannot be read, so the game still goes on.
    /// </summary>
    public Task<IReadOnlySet<string>> BlockedByAsync(string userKey) =>
        ReadAsync(async () => (await repository.GetBlocksAsync(userKey)).Select(b => b.BlockedKey));

    /// <summary>
    /// The users who blocked <paramref name="userKey"/>. Empty if they cannot be read, so the game still goes on.
    /// </summary>
    public Task<IReadOnlySet<string>> BlockersOfAsync(string userKey) =>
        ReadAsync(async () => await repository.GetBlockersAsync(userKey));

    private async Task<IReadOnlySet<string>> ReadAsync(Func<Task<IEnumerable<string>>> read)
    {
        try
        {
            return (await read()).ToHashSet();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load the blocked users.");
            return new HashSet<string>();
        }
    }

    /// <summary>
    /// The session's chat as <paramref name="userKey"/> sees it: without the messages of the players they blocked
    /// (<paramref name="blocked"/>) and those they reported.
    /// </summary>
    public async Task<IReadOnlyList<ChatMessage>> GetChatAsync(IGameSession session, string userKey, IReadOnlyList<string> blocked)
    {
        var chat = session.GetChat();
        if (chat.Count == 0)
        {
            return chat;
        }

        IReadOnlyList<int> reported = [];
        try
        {
            reported = await repository.GetReportedMessagesAsync(userKey, session.Id);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not load the reported messages of session {SessionId}.", session.Id);
        }

        return [.. chat.Where(m => !blocked.Contains(m.PlayerId) && !reported.Contains(m.Number))];
    }

    /// <summary>
    /// Sends a user's report of a player, or of one of their chat messages, to the admins, and blocks the player if the
    /// user asks for it. Returns an error message, or null on success.
    /// </summary>
    public async Task<string?> ReportAsync(IGameSession session, string reporterKey, PlayerProfile reporter, ReportRequest request)
    {
        if (!Enum.IsDefined(request.Reason) || request.Reason == ReportReason.Block)
        {
            return "Choose a reason";
        }

        var details = request.Details?.Trim() ?? "";
        if (details.Length > UserReport.MaxDetailsLength)
        {
            return $"Write at most {UserReport.MaxDetailsLength} characters";
        }

        if (FindPlayer(session, reporterKey, request.PlayerId, out var error) is not { } reportedKey)
        {
            return error;
        }

        if (await repository.CountReportsAsync(reporterKey, timeProvider.GetUtcNow() - TimeSpan.FromHours(1)) >= ReportsPerHour)
        {
            return "You have sent several reports. Try again in an hour";
        }

        await AddReportAsync(session, reporterKey, reporter, reportedKey, request.MessageNumber, request.Reason, details);
        if (request.Block)
        {
            await AddBlockAsync(session, reporterKey, reportedKey);
        }

        return null;
    }

    /// <summary>
    /// Blocks a player for a user, and reports it to the admins with the player's latest messages. Returns an error message,
    /// or null on success.
    /// </summary>
    public async Task<string?> BlockAsync(IGameSession session, string blockerKey, PlayerProfile blocker, string? playerId, int? messageNumber)
    {
        if (FindPlayer(session, blockerKey, playerId, out var error) is not { } blockedKey)
        {
            return error;
        }

        if (await AddBlockAsync(session, blockerKey, blockedKey)
            && await repository.CountReportsAsync(blockerKey, timeProvider.GetUtcNow() - TimeSpan.FromHours(1)) < ReportsPerHour)
        {
            await AddReportAsync(session, blockerKey, blocker, blockedKey, messageNumber, ReportReason.Block, "");
        }

        return null;
    }

    private static string? FindPlayer(IGameSession session, string userKey, string? playerId, out string? error)
    {
        var found = playerId is null ? null : session.FindUser(playerId);
        error = found is null ? "This player is no longer in the game" : found == userKey ? "You cannot report or block yourself" : null;
        return error is null ? found : null;
    }

    private Task<bool> AddBlockAsync(IGameSession session, string blockerKey, string blockedKey) =>
        repository.AddBlockAsync(new UserBlock
        {
            Id = Guid.NewGuid(),
            BlockerKey = blockerKey,
            BlockedKey = blockedKey,
            BlockedName = session.ProfileOf(blockedKey)?.Name ?? ReplacementName,
            CreatedAt = timeProvider.GetUtcNow(),
        });

    private async Task AddReportAsync(IGameSession session, string reporterKey, PlayerProfile reporter, string reportedKey,
        int? messageNumber, ReportReason reason, string details)
    {
        var playerId = session.PlayerIdsOf([reportedKey]).Single();
        var messages = session.GetChat().Where(m => m.PlayerId == playerId).ToList();
        var message = messages.Find(m => m.Number == messageNumber);
        var reported = session.ProfileOf(reportedKey) ?? new PlayerProfile(ReplacementName, UserRules.DefaultIcon);
        var report = new UserReport
        {
            Id = Guid.NewGuid(),
            CreatedAt = timeProvider.GetUtcNow(),
            Reason = reason,
            Details = details.Length == 0 ? null : details,
            ReporterKey = reporterKey,
            ReporterName = reporter.Name,
            ReportedKey = reportedKey,
            ReportedName = reported.Name,
            ReportedIcon = reported.Icon,
            SessionId = session.Id,
            MessageNumber = message?.Number,
            MessageText = message?.Text,
            RecentMessages = string.Join('\n', messages.TakeLast(RecentMessageCount).Select(m => m.Text)),
        };
        await repository.AddReportAsync(report);

        // Sent in the background, so the user does not wait for Apple.
        _ = NotifyAdminsAsync(report);
    }

    /// <summary>
    /// Notifies the admins' phones of a report. Never throws: the report is on the admin page anyway.
    /// </summary>
    private async Task NotifyAdminsAsync(UserReport report)
    {
        if (!sender.IsConfigured)
        {
            return;
        }

        try
        {
            var notification = new PushNotification(report.Reason == ReportReason.Block ? "Player blocked" : "New report",
                $"{report.ReportedName}: {report.MessageText ?? report.Details ?? report.Reason.ToString()}", "/admin.html", report.Id.ToString("N"));
            foreach (var admin in await repository.GetAdminKeysAsync())
            {
                foreach (var device in await devices.GetForUserAsync(admin))
                {
                    if (await sender.SendAsync(device, notification) == PushResult.Unregistered)
                    {
                        await devices.DeleteAsync(device.Token);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not notify the admins of report {ReportId}.", report.Id);
        }
    }

    /// <summary>
    /// Does what an admin decided about a report. Returns an error message, or null on success.
    /// </summary>
    public async Task<string?> ResolveAsync(Guid reportId, ReportResolution resolution)
    {
        if (await repository.FindReportAsync(reportId) is not { } report)
        {
            return "That report no longer exists";
        }

        if (resolution is ReportResolution.Banned && (await repository.GetAdminKeysAsync()).Contains(report.ReportedKey))
        {
            return "An admin cannot be banned";
        }

        switch (resolution)
        {
            case ReportResolution.MessageRemoved when report.MessageNumber is null:
                return "This report has no message";
            case ReportResolution.MessageRemoved:
                await RemoveMessageAsync(report);
                break;
            case ReportResolution.ProfileReset:
                await ResetProfileAsync(report);
                break;
            case ReportResolution.Banned:
                await BanAsync(report);
                break;
        }

        await repository.ResolveAsync(report, resolution, resolution == ReportResolution.Banned, timeProvider.GetUtcNow());
        return null;
    }

    /// <summary>
    /// Lets the banned user of a report use GamesLane again. Returns an error message, or null on success.
    /// </summary>
    public async Task<string?> UnbanAsync(Guid reportId)
    {
        if (await repository.FindReportAsync(reportId) is not { } report)
        {
            return "That report no longer exists";
        }

        if (_sanctions.GetValueOrDefault(report.ReportedKey) is { BannedAt: not null } sanction)
        {
            await SaveSanctionAsync(new UserSanction
            {
                UserKey = sanction.UserKey,
                RemovedName = sanction.RemovedName,
                RemovedIcon = sanction.RemovedIcon,
            });
        }

        return null;
    }

    private async Task SaveSanctionAsync(UserSanction sanction)
    {
        await repository.SaveSanctionAsync(sanction);
        _sanctions[sanction.UserKey] = sanction;
    }

    private async Task RemoveMessageAsync(UserReport report)
    {
        if (await store.GetAsync(report.SessionId) is not { } session || !session.RemoveChatMessage(report.MessageNumber!.Value))
        {
            return;
        }

        await SendMessagesRemovedAsync(session, [report.MessageNumber.Value]);
        await store.SaveAsync(session);
    }

    private Task SendMessagesRemovedAsync(IGameSession session, IReadOnlyList<int> numbers) =>
        hub.Clients.Group(GameHub.SessionGroup(session.Id)).SendAsync(ChatMessagesRemoved, numbers);

    // The name and picture removed are those reported, which may have changed since.
    private async Task ResetProfileAsync(UserReport report)
    {
        await SaveSanctionAsync(new UserSanction
        {
            UserKey = report.ReportedKey,
            BannedAt = _sanctions.GetValueOrDefault(report.ReportedKey)?.BannedAt,
            RemovedName = report.ReportedName == ReplacementName ? null : report.ReportedName,
            RemovedIcon = UserRules.IsBuiltInIcon(report.ReportedIcon) ? null : report.ReportedIcon,
        });
        if (GameSessionStore.SavedUserIds([report.ReportedKey]) is [var userId])
        {
            await repository.ResetProfileAsync(userId, ReplacementName, UserRules.DefaultIcon);
        }

        var profile = new PlayerProfile(ReplacementName, UserRules.DefaultIcon);
        foreach (var session in await SessionsOfAsync(report))
        {
            var connections = session.ConnectionsOf([report.ReportedKey]);
            if (session.ResetProfile(report.ReportedKey, profile))
            {
                await GameHub.BroadcastState(hub.Clients, store, turnNotifier, session);
            }

            await SendAccountChangedAsync(connections);
        }
    }

    private async Task BanAsync(UserReport report)
    {
        var previous = _sanctions.GetValueOrDefault(report.ReportedKey);
        await SaveSanctionAsync(new UserSanction
        {
            UserKey = report.ReportedKey,
            BannedAt = previous?.BannedAt ?? timeProvider.GetUtcNow(),
            RemovedName = previous?.RemovedName,
            RemovedIcon = previous?.RemovedIcon,
        });
        await devices.DeleteForUserAsync(report.ReportedKey);
        foreach (var session in await SessionsOfAsync(report))
        {
            var connections = session.ConnectionsOf([report.ReportedKey]);
            var playerIds = session.PlayerIdsOf([report.ReportedKey]);
            var messages = session.GetChat().Where(m => playerIds.Contains(m.PlayerId)).Select(m => m.Number).ToList();
            foreach (var connection in connections)
            {
                await hub.Groups.RemoveFromGroupAsync(connection, GameHub.SessionGroup(session.Id));
            }

            if (session.RemoveUser(report.ReportedKey))
            {
                await SendMessagesRemovedAsync(session, messages);
                await GameHub.BroadcastState(hub.Clients, store, turnNotifier, session);
            }

            await SendAccountChangedAsync(connections);
        }
    }

    private Task SendAccountChangedAsync(IReadOnlyList<string> connections) =>
        connections.Count == 0 ? Task.CompletedTask : hub.Clients.Clients(connections).SendAsync(AccountChanged);

    /// <summary>
    /// The sessions in memory that know the reported user, and the one the report came from, if it still exists. Others are
    /// cleaned when they are next opened (see <see cref="CleanSession"/>).
    /// </summary>
    private async Task<IReadOnlyList<IGameSession>> SessionsOfAsync(UserReport report)
    {
        await store.GetAsync(report.SessionId);
        return [.. store.All.Where(s => s.UserKeys.Contains(report.ReportedKey))];
    }
}
