using System.Security.Cryptography;
using GamesLane.Server.Data;
using GamesLane.Server.Sessions;
using GamesLane.Server.Users;

namespace GamesLane.Server.Tv;

/// <summary>
/// What a paired TV is for a user: not open (<see cref="Offline"/>), free to show their games (<see cref="Available"/>),
/// showing another user's games (<see cref="InUse"/>), or showing theirs (<see cref="Watching"/>).
/// </summary>
public enum TvAvailability
{
    Offline,
    Available,
    InUse,
    Watching,
}

/// <summary>
/// The user whose games a TV shows (Watch on TV), in their language, and the session they have open, or null on the
/// site's other pages, with the style of that game's cards and their card colors (see <see cref="CardPreferences"/>).
/// </summary>
public record TvLink(Guid UserId, string Name, string Icon, string Language, string? SessionId, GameType? GameType,
    string Cards = UserSettings.NewCards, string CardColors = UserSettings.FourColors);

/// <summary>
/// A TV that is open, as <see cref="TvLinks"/> knows it: its name, its connections, its pairing code and when the code
/// expires, and the user whose games it shows, if any.
/// </summary>
public record TvSnapshot(string TvId, string Name, IReadOnlyList<string> Connections, string Code, DateTimeOffset CodeExpiresAt, TvLink? Link);

/// <summary>
/// A user's connection whose Watch on TV ended on the TV <paramref name="TvId"/>.
/// </summary>
public record TvEnd(string TvId, string ConnectionId);

/// <summary>
/// The result of a change to the links: the TVs to send their new status to, and the users' connections whose Watch on
/// a TV has ended.
/// </summary>
public record TvChange(IReadOnlyList<string> TvIds, IReadOnlyList<TvEnd> Ended)
{
    /// <summary>
    /// Nothing changed.
    /// </summary>
    public static readonly TvChange None = new([], []);
}

/// <summary>
/// The TVs that are open (a TV app connected to the hub), their pairing codes, and the links between users and
/// TVs (Watch on TV), kept in memory. A TV shows the games of one user at a time, and a user's games can show on several
/// TVs. A link lasts while the TV and one of the user's pages are connected; it ends once either has been gone for
/// <see cref="ReconnectWindow"/> (so it survives the user moving from page to page), or when the user stops it. Each
/// pairing code is valid for <see cref="CodeLifetime"/>, and only once. All members are thread-safe.
/// </summary>
public class TvLinks
{
    /// <summary>
    /// How long a TV's pairing code is valid.
    /// </summary>
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    /// <summary>
    /// How long a link lasts without a connection of the TV or of the user.
    /// </summary>
    public static readonly TimeSpan ReconnectWindow = GameSession.ReconnectWindow;

    /// <summary>
    /// The number of characters in a pairing code.
    /// </summary>
    public const int CodeLength = 6;

    // Letters and digits that cannot be mistaken for one another (no I, O, 0 or 1).
    private const string CodeCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly object _sync = new();
    private readonly TimeProvider _timeProvider;
    private readonly Dictionary<string, Screen> _tvs = [];
    private readonly Dictionary<string, string> _codes = [];
    // Each TV connection's TV.
    private readonly Dictionary<string, string> _tvConnections = [];
    // Each connection of a user whose games show on TVs: those TVs.
    private readonly Dictionary<string, HashSet<string>> _viewerConnections = [];

    /// <summary>
    /// Links kept with <paramref name="timeProvider"/>'s time.
    /// </summary>
    public TvLinks(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    private sealed class Screen(string name)
    {
        public string Name { get; set; } = name;
        public HashSet<string> Connections { get; } = [];
        public DateTimeOffset? OfflineSince { get; set; }
        public string? Code { get; set; }
        public DateTimeOffset CodeExpiresAt { get; set; }
        public Viewer? Viewer { get; set; }
        public bool IsOpen => Connections.Count > 0;
    }

    private sealed class Viewer(TvLink link)
    {
        public TvLink Link { get; set; } = link;
        public HashSet<string> Connections { get; } = [];
        public DateTimeOffset? DisconnectedSince { get; set; }
    }

    /// <summary>
    /// The pairing code in the form users type it: upper case, without spaces or dashes.
    /// </summary>
    public static string NormalizeCode(string? code) =>
        new((code ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    /// <summary>
    /// A connection of the TV <paramref name="tvId"/>, named <paramref name="name"/>, opened (or the TV asking for its
    /// status again). Returns the TV with a pairing code that is still valid.
    /// </summary>
    public TvSnapshot ConnectTv(string tvId, string name, string connectionId)
    {
        lock (_sync)
        {
            if (!_tvs.TryGetValue(tvId, out var tv))
            {
                tv = new Screen(name);
                _tvs[tvId] = tv;
            }

            tv.Name = name;
            tv.Connections.Add(connectionId);
            tv.OfflineSince = null;
            _tvConnections[connectionId] = tvId;
            return Snapshot(tvId, tv);
        }
    }

    /// <summary>
    /// The TV, with a pairing code that is still valid, or null if it is not open.
    /// </summary>
    public TvSnapshot? Find(string tvId)
    {
        lock (_sync)
        {
            return _tvs.TryGetValue(tvId, out var tv) && tv.IsOpen ? Snapshot(tvId, tv) : null;
        }
    }

    /// <summary>
    /// Whether this open TV connection is linked to the given session.
    /// </summary>
    public bool IsWatchingSession(string tvId, string sessionId, string connectionId)
    {
        lock (_sync)
        {
            return _tvs.TryGetValue(tvId, out var tv)
                && tv.Connections.Contains(connectionId)
                && tv.Viewer?.Link.SessionId is { } linkedSession
                && string.Equals(linkedSession, sessionId, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Uses up a pairing code: returns the ID and name of the open TV that shows it, or null if no TV shows it (it was
    /// mistyped, has expired or was already used). The TV gets a new code.
    /// </summary>
    public (string TvId, string Name)? RedeemCode(string? code)
    {
        var key = NormalizeCode(code);
        lock (_sync)
        {
            if (!_codes.TryGetValue(key, out var tvId) || _tvs[tvId] is not { IsOpen: true } tv
                || tv.CodeExpiresAt <= _timeProvider.GetUtcNow())
            {
                return null;
            }

            _codes.Remove(key);
            tv.Code = null;
            return (tvId, tv.Name);
        }
    }

    /// <summary>
    /// What the TV is for the user (see <see cref="TvAvailability"/>).
    /// </summary>
    public TvAvailability AvailabilityFor(string tvId, Guid userId)
    {
        lock (_sync)
        {
            return !_tvs.TryGetValue(tvId, out var tv) || !tv.IsOpen ? TvAvailability.Offline
                : tv.Viewer is null ? TvAvailability.Available
                : tv.Viewer.Link.UserId == userId ? TvAvailability.Watching
                : TvAvailability.InUse;
        }
    }

    /// <summary>
    /// Shows <paramref name="link"/>'s user's games on the TV, starting with <see cref="TvLink.SessionId"/>, for as long
    /// as the user's connection <paramref name="connectionId"/> (or another of theirs linked later) is open. Refused when
    /// the TV is not open, or shows another user's games. The user's other TVs stay linked.
    /// </summary>
    public bool TryLink(string tvId, TvLink link, string connectionId, out TvChange change, out string? error)
    {
        lock (_sync)
        {
            change = TvChange.None;
            error = !_tvs.TryGetValue(tvId, out var tv) || !tv.IsOpen ? "This TV is not open. Open GamesLane on the TV first"
                : tv.Viewer is { } viewer && viewer.Link.UserId != link.UserId ? "This TV is showing another player's games"
                : null;
            if (error is not null)
            {
                return false;
            }

            tv!.Viewer ??= new Viewer(link);
            tv.Viewer.Link = link;
            tv.Viewer.Connections.Add(connectionId);
            tv.Viewer.DisconnectedSince = null;
            if (!_viewerConnections.TryGetValue(connectionId, out var linked))
            {
                _viewerConnections[connectionId] = linked = [];
            }

            linked.Add(tvId);
            change = new TvChange([tvId], []);
            return true;
        }
    }

    /// <summary>
    /// Stops showing the user's games on the TV <paramref name="tvId"/> (on every TV they linked when it is null).
    /// </summary>
    public TvChange Unlink(Guid userId, string? tvId = null)
    {
        lock (_sync)
        {
            var linked = LinkedTvs(userId).Where(id => tvId is null || id == tvId).ToList();
            return linked.Count == 0 ? TvChange.None : new TvChange(linked, [.. linked.SelectMany(Release)]);
        }
    }

    /// <summary>
    /// The card style and card colors a TV draws <paramref name="game"/>'s cards with, for a user with
    /// <paramref name="settings"/> (see <see cref="CardPreferences.StyleFor"/>).
    /// </summary>
    public static (string Cards, string CardColors) Cards(UserSettings? settings, GameType? game) =>
        (CardPreferences.StyleFor(settings, game),
            UserRules.IsCardColors(settings?.CardColors) ? settings.CardColors : UserSettings.FourColors);

    /// <summary>
    /// Shows the user's games on the TVs they linked, if any, with the cards of their new <paramref name="settings"/>.
    /// Returns the TVs to send their new status to.
    /// </summary>
    public TvChange SetCards(Guid userId, UserSettings settings)
    {
        lock (_sync)
        {
            var linked = LinkedTvs(userId).ToList();
            foreach (var id in linked)
            {
                var viewer = _tvs[id].Viewer!;
                var (cards, cardColors) = Cards(settings, viewer.Link!.GameType);
                viewer.Link = viewer.Link with { Cards = cards, CardColors = cardColors };
            }

            return linked.Count == 0 ? TvChange.None : new TvChange(linked, []);
        }
    }

    /// <summary>
    /// Forgets a closed connection, of a TV or of a user whose games a TV shows.
    /// </summary>
    public void Disconnect(string connectionId, DateTimeOffset now)
    {
        lock (_sync)
        {
            if (_tvConnections.Remove(connectionId, out var tvId) && _tvs.TryGetValue(tvId, out var tv)
                && tv.Connections.Remove(connectionId) && !tv.IsOpen)
            {
                tv.OfflineSince = now;
            }

            if (_viewerConnections.Remove(connectionId, out var linked))
            {
                foreach (var id in linked)
                {
                    if (_tvs.TryGetValue(id, out var linkedTv) && linkedTv.Viewer is { } viewer
                        && viewer.Connections.Remove(connectionId) && viewer.Connections.Count == 0)
                    {
                        viewer.DisconnectedSince = now;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Ends the links whose TV, or whose user, has had no connection for <see cref="ReconnectWindow"/>, and forgets the
    /// TVs closed that long.
    /// </summary>
    public TvChange Expire(DateTimeOffset now)
    {
        lock (_sync)
        {
            var tvIds = new List<string>();
            var ended = new List<TvEnd>();
            foreach (var (tvId, tv) in _tvs.ToList())
            {
                var tvGone = tv.OfflineSince is { } offline && now - offline >= ReconnectWindow;
                if (tv.Viewer is { } viewer && (tvGone || (viewer.DisconnectedSince is { } since && now - since >= ReconnectWindow)))
                {
                    ended.AddRange(Release(tvId));
                    tvIds.Add(tvId);
                }

                if (tvGone)
                {
                    if (tv.Code is not null)
                    {
                        _codes.Remove(tv.Code);
                    }

                    _tvs.Remove(tvId);
                }
            }

            return new TvChange(tvIds, ended);
        }
    }

    // The TVs showing the user's games.
    private IEnumerable<string> LinkedTvs(Guid userId) =>
        _tvs.Where(t => t.Value.Viewer?.Link.UserId == userId).Select(t => t.Key).ToList();

    // Ends the TV's link; returns the user's connections that were linked.
    private List<TvEnd> Release(string tvId)
    {
        var tv = _tvs[tvId];
        if (tv.Viewer is not { } viewer)
        {
            return [];
        }

        tv.Viewer = null;
        foreach (var connection in viewer.Connections)
        {
            if (_viewerConnections.TryGetValue(connection, out var linked) && linked.Remove(tvId) && linked.Count == 0)
            {
                _viewerConnections.Remove(connection);
            }
        }

        return [.. viewer.Connections.Select(c => new TvEnd(tvId, c))];
    }

    // The TV as it is now, with a new pairing code if it has none or it has expired.
    private TvSnapshot Snapshot(string tvId, Screen tv)
    {
        var now = _timeProvider.GetUtcNow();
        if (tv.Code is null || tv.CodeExpiresAt <= now)
        {
            if (tv.Code is not null)
            {
                _codes.Remove(tv.Code);
            }

            do
            {
                tv.Code = RandomNumberGenerator.GetString(CodeCharacters, CodeLength);
            }
            while (!_codes.TryAdd(tv.Code, tvId));
            tv.CodeExpiresAt = now + CodeLifetime;
        }

        return new TvSnapshot(tvId, tv.Name, [.. tv.Connections], tv.Code, tv.CodeExpiresAt, tv.Viewer?.Link);
    }
}
