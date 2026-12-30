namespace GamesLane.Server.Data;

/// <summary>
/// Why a user reported another (<see cref="Block"/>: they only blocked them, without a reason).
/// </summary>
public enum ReportReason
{
    OffensiveLanguage,
    Harassment,
    NameOrPicture,
    Other,
    Block,
}

/// <summary>
/// What an admin did about a report.
/// </summary>
public enum ReportResolution
{
    Dismissed,
    MessageRemoved,
    ProfileReset,
    Banned,
}

/// <summary>
/// A user's report of another user, or of one of their chat messages, for the admins to act on. It keeps its own copy of
/// what was reported, since the game and its chat are deleted. Users are kept as the game hub knows them, e.g.
/// <c>user:guest:...</c>. Deleted 90 days after it was resolved.
/// </summary>
public class UserReport
{
    /// <summary>
    /// The longest <see cref="Details"/>, in characters.
    /// </summary>
    public const int MaxDetailsLength = 500;

    /// <summary>
    /// The report's ID.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// When it was sent.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>
    /// Why it was sent.
    /// </summary>
    public ReportReason Reason { get; set; }

    /// <summary>
    /// What the reporter added in their own words, or null.
    /// </summary>
    public string? Details { get; set; }

    /// <summary>
    /// The user who sent it.
    /// </summary>
    public required string ReporterKey { get; set; }

    /// <summary>
    /// The same person's other user keys, after logging in or out.
    /// </summary>
    public List<string> OtherReporterKeys { get; set; } = [];

    /// <summary>
    /// The display name of the user who sent it, then.
    /// </summary>
    public required string ReporterName { get; set; }

    /// <summary>
    /// The user reported.
    /// </summary>
    public required string ReportedKey { get; set; }

    /// <summary>
    /// The reported person's other user keys, after logging in or out.
    /// </summary>
    public List<string> OtherReportedKeys { get; set; } = [];

    /// <summary>
    /// Every user key of the reported person, to whom an admin's decision applies.
    /// </summary>
    public IReadOnlyList<string> ReportedKeys => [ReportedKey, .. OtherReportedKeys];

    /// <summary>
    /// The display name of the user reported, then.
    /// </summary>
    public required string ReportedName { get; set; }

    /// <summary>
    /// The icon of the user reported, then.
    /// </summary>
    public required string ReportedIcon { get; set; }

    /// <summary>
    /// The code of the session it was sent from.
    /// </summary>
    public required string SessionId { get; set; }

    /// <summary>
    /// The number of the chat message reported, or null when only the user was.
    /// </summary>
    public int? MessageNumber { get; set; }

    /// <summary>
    /// The text of the chat message reported, or null.
    /// </summary>
    public string? MessageText { get; set; }

    /// <summary>
    /// The reported user's latest chat messages in the session, one per line; empty if none.
    /// </summary>
    public string RecentMessages { get; set; } = "";

    /// <summary>
    /// When an admin resolved it, or null while it is open.
    /// </summary>
    public DateTimeOffset? ResolvedAt { get; set; }

    /// <summary>
    /// What the admin did, or null while it is open.
    /// </summary>
    public ReportResolution? Resolution { get; set; }
}

/// <summary>
/// A user who blocked another: they do not see the other's messages, name and icon, and are not seated with them in public
/// games. Users are kept as the game hub knows them, e.g. <c>user:guest:...</c>.
/// </summary>
public class UserBlock
{
    /// <summary>
    /// The block's ID, which the page uses to end it (it never sees the other user's ID).
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// The same for every block of one person by another, who each have another user key after logging in or out.
    /// </summary>
    public Guid GroupId { get; set; }

    /// <summary>
    /// The user who blocked.
    /// </summary>
    public required string BlockerKey { get; set; }

    /// <summary>
    /// The user blocked.
    /// </summary>
    public required string BlockedKey { get; set; }

    /// <summary>
    /// The display name of the user blocked, then.
    /// </summary>
    public required string BlockedName { get; set; }

    /// <summary>
    /// When the user was blocked.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>
/// What the admins did to a user, as the game hub knows them: banned them, or removed their name or picture. A login token
/// holds a name and an icon, so those removed are refused in tokens issued before.
/// </summary>
public class UserSanction
{
    /// <summary>
    /// The user, e.g. <c>user:guest:...</c>.
    /// </summary>
    public required string UserKey { get; set; }

    /// <summary>
    /// When the user was banned, or null if they are not.
    /// </summary>
    public DateTimeOffset? BannedAt { get; set; }

    /// <summary>
    /// The ban's ID, the same for every user key of the banned person, or null if they are not banned.
    /// </summary>
    public Guid? BanId { get; set; }

    /// <summary>
    /// The display name in the report they were banned for, kept for the admins once the report is deleted.
    /// </summary>
    public string? BannedName { get; set; }

    /// <summary>
    /// The icon in the report they were banned for.
    /// </summary>
    public string? BannedIcon { get; set; }

    /// <summary>
    /// The display names the user may no longer use.
    /// </summary>
    public List<string> RemovedNames { get; set; } = [];

    /// <summary>
    /// The addresses of the uploaded pictures that were removed.
    /// </summary>
    public List<string> RemovedIcons { get; set; } = [];
}
