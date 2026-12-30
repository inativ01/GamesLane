using System.Security.Claims;
using GamesLane.Server.Data;
using GamesLane.Server.Feedback;
using GamesLane.Server.Games;
using GamesLane.Server.Hubs;
using GamesLane.Server.Moderation;
using GamesLane.Server.Notifications;
using GamesLane.Server.Sessions;
using GamesLane.Server.Stats;
using GamesLane.Server.Tv;
using GamesLane.Server.Users;
using Microsoft.AspNetCore.SignalR;

namespace GamesLane.Server.Auth;

/// <summary>
/// The body of <c>POST /auth/profile</c>.
/// </summary>
public record ProfileRequest(string? Name, string? Icon);

/// <summary>
/// The body of <c>POST /auth/transfer</c>: the login token the user had before logging in or out.
/// </summary>
public record TransferRequest(string? PreviousToken);

/// <summary>
/// The body of <c>POST /auth/register</c>.
/// </summary>
public record RegisterRequest(string? Username, string? Password, string? Name, string? Icon);

/// <summary>
/// The body of <c>POST /auth/login</c>.
/// </summary>
public record LoginRequest(string? Username, string? Password);

/// <summary>
/// The account endpoints: who is logged in, becoming a guest, logging in as a registered user, registering, moving seats
/// to the new user after logging in or out, deleting one's account, the profile (display name and icon), liked games, and
/// saved game options. Every successful login or profile call returns a fresh login token, which the page keeps for this
/// tab.
/// </summary>
public static class AccountEndpoints
{
    /// <summary>
    /// Maps <c>/auth/me</c>, <c>/auth/guest</c>, <c>/auth/register</c>, <c>/auth/login</c>, <c>/auth/transfer</c>,
    /// <c>/auth/delete</c>, <c>/auth/profile</c>, <c>/auth/icon</c>, <c>/api/icons/{id}</c>, <c>/api/liked-games</c>,
    /// <c>/api/game-keywords</c>, <c>/api/settings</c> and <c>/api/options/{gameType}</c>.
    /// </summary>
    public static void MapAccountEndpoints(this WebApplication app)
    {
        app.MapGet("/auth/me", async (HttpContext context, IUserService users, AuthProviders providers, IIssueTracker issues,
            IGameCatalog games, IGamePlayRepository plays, IModerationRepository reports, TimeProvider timeProvider) =>
        {
            var user = await RefreshAsync(context.User, users);
            var savedId = AuthSetup.GetSavedUserId(user);
            var profile = AuthSetup.GetProfile(user);
            var userLevel = savedId is { } levelId
                ? await users.GetUserLevelAsync(levelId) ?? UserLevel.Basic
                : UserLevel.Basic;
            var catalog = await games.GetAsync();
            var likedGames = savedId is { } likedId ? await users.GetLikedGamesAsync(likedId) : [];
            return Results.Ok(new
            {
                signedIn = user is not null,
                kind = AuthSetup.GetKind(user),
                name = profile?.Name,
                icon = profile?.Icon,
                uploadedIcon = savedId is { } id ? await users.GetUploadedIconPathAsync(id) : null,
                likedGames,
                gameOrder = await GameOrderAsync(savedId, likedGames, catalog, plays, timeProvider),
                settings = savedId is { } settingsId ? await users.GetSettingsAsync(settingsId) : null,
                accessToken = user is null ? null : AuthSetup.IssueToken(context, user),
                providers = providers.Names,
                icons = UserRules.BuiltInIcons,
                feedback = issues.IsConfigured,
                userLevel,
                isAdmin = UserLevelRules.IsAdmin(userLevel),
                openReports = UserLevelRules.IsAdmin(userLevel) ? await reports.CountOpenReportsAsync() : 0,
                premiumGames = catalog.Premium.Order(),
            });
        });

        // A new guest, with a random name and icon.
        app.MapPost("/auth/guest", (HttpContext context) => Token(context, NewGuest()));

        // After logging in or out, gives the seats of the previous user (proven by their login token) to the current one,
        // in every session in memory.
        app.MapPost("/auth/transfer", async (TransferRequest request, HttpContext context, IGameSessionStore store,
            IHubContext<GameHub> hub, ITurnNotifier notifier, ModerationService moderation, TimeProvider timeProvider) =>
        {
            if (AuthSetup.GetProfile(context.User) is null)
            {
                return Results.Unauthorized();
            }

            if (AuthSetup.ReadToken(context, request.PreviousToken) is not { } previous || AuthSetup.GetUserId(previous) is null)
            {
                return Error("Your previous login has expired");
            }

            var toKey = GameHub.GetUserKey(context.User, "");
            await moderation.LinkUserAsync(GameHub.GetUserKey(previous, ""), toKey, AuthSetup.GetProfile(context.User)!);
            if (moderation.IsBanned(toKey))
            {
                return Error(ModerationService.BannedError);
            }

            // The previous user's name may have been removed, and with it the current one's.
            var user = moderation.WithoutRemovedProfile(context.User) ?? context.User;
            await TransferSeatsAsync(store, hub, notifier, previous, user, timeProvider.GetUtcNow());
            return Results.NoContent();
        });

        // Deletes the logged-in saved user (with their external accounts, icons, game options, saved games, paired TVs and
        // the phones that get their turn notifications) and logs in a new guest, who gets their seats in every session in
        // memory, as after logging out. Sign in with Apple's tokens are revoked first, as Apple requires.
        app.MapPost("/auth/delete", async (HttpContext context, IUserService users, IGameSessionStore store,
            IHubContext<GameHub> hub, ITurnNotifier notifier, IDeviceTokenRepository devices, TimeProvider timeProvider,
            AppleAccountTokens appleTokens, TvService tvs, ModerationService moderation) =>
        {
            if (AuthSetup.GetSavedUserId(context.User) is not { } id)
            {
                return Results.Unauthorized();
            }

            foreach (var login in await users.GetExternalLoginsAsync(id))
            {
                await appleTokens.RevokeAsync(login);
            }

            await users.DeleteUserAsync(id);
            await devices.DeleteForUserAsync(GameHub.GetUserKey(context.User, ""));
            await tvs.StopAsync(id);
            var guest = NewGuest();
            await moderation.LinkUserAsync(GameHub.GetUserKey(context.User, ""), GameHub.GetUserKey(guest, ""), AuthSetup.GetProfile(guest)!);
            await moderation.DeleteBlocksAsync(GameHub.GetUserKey(context.User, ""));
            await TransferSeatsAsync(store, hub, notifier, context.User, guest, timeProvider.GetUtcNow());
            return Token(context, guest);
        });

        app.MapPost("/auth/register", async (RegisterRequest request, HttpContext context, IUserService users) =>
        {
            var result = await users.RegisterAsync(request.Username, request.Password, request.Name, request.Icon);
            return result.User is { } user ? Token(context, Saved(user, AuthSetup.RegisteredKind)) : Error(result.Error);
        }).RequireRateLimiting(AuthSetup.LoginRateLimit);

        app.MapPost("/auth/login", async (LoginRequest request, HttpContext context, IUserService users, ModerationService moderation) =>
            await users.LogInAsync(request.Username, request.Password) is not { } user
                ? Error("The username or password is not correct")
                : moderation.IsBanned($"user:{user.Id}")
                    ? Error(ModerationService.BannedError)
                    : Token(context, Saved(user, AuthSetup.RegisteredKind)))
            .RequireRateLimiting(AuthSetup.LoginRateLimit);

        app.MapPost("/auth/profile", async (ProfileRequest request, HttpContext context, IUserService users, ModerationService moderation) =>
        {
            if (AuthSetup.GetKind(context.User) is not { } kind)
            {
                return Results.Unauthorized();
            }

            if (moderation.IsNameRemoved(GameHub.GetUserKey(context.User, ""), request.Name))
            {
                return Error("Choose another name. This one was removed");
            }

            if (AuthSetup.GetSavedUserId(context.User) is { } id)
            {
                var result = await users.UpdateProfileAsync(id, request.Name, request.Icon);
                return result.User is { } user ? Token(context, Saved(user, kind)) : Error(result.Error);
            }

            if (UserRules.NormalizeName(request.Name) is not { } name)
            {
                return Error($"Enter a name of 1 to {UserRules.MaxNameLength} characters");
            }

            if (name != AuthSetup.GetProfile(context.User)?.Name && ContentFilter.IsOffensiveName(name))
            {
                return Error(ContentFilter.NameError);
            }

            if (!UserRules.IsBuiltInIcon(request.Icon))
            {
                return Error("Choose one of the icons");
            }

            return Token(context, AuthSetup.CreateUser(AuthSetup.GetUserId(context.User)!, name, request.Icon, kind));
        });

        app.MapPost("/auth/icon", async (HttpContext context, IUserService users) =>
        {
            if (AuthSetup.GetSavedUserId(context.User) is not { } id || AuthSetup.GetKind(context.User) is not { } kind)
            {
                return Results.Unauthorized();
            }

            if (await ReadBodyAsync(context.Request, UserRules.MaxIconBytes) is not { } data)
            {
                return Error($"The picture must be smaller than {UserRules.MaxIconBytes / 1024} KB");
            }

            var result = await users.SetUploadedIconAsync(id, data);
            return result.User is { } user ? Token(context, Saved(user, kind)) : Error(result.Error);
        });

        app.MapGet("/api/icons/{id:guid}", async (Guid id, HttpContext context, IUserService users) =>
        {
            if (await users.GetIconAsync(id) is not { } icon)
            {
                return Results.NotFound();
            }

            // An icon's address never changes content, so browsers may keep it.
            context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Results.File(icon.Data, icon.ContentType);
        });

        // Saved users' liked games: a list of game names, e.g. ["Backgammon", "PokerHeist"]. Responds with
        // { gameOrder }, the games in their new order.
        app.MapPut("/api/liked-games", async (string[]? body, HttpContext context, IUserService users, IGameCatalog games,
            IGamePlayRepository plays, TimeProvider timeProvider) =>
        {
            if (AuthSetup.GetSavedUserId(context.User) is not { } id)
            {
                return Results.Unauthorized();
            }

            if (await users.SetLikedGamesAsync(id, body) is { } error)
            {
                return Error(error);
            }

            var gameOrder = await GameOrderAsync(id, await users.GetLikedGamesAsync(id), await games.GetAsync(), plays, timeProvider);
            return Results.Ok(new { gameOrder });
        });

        // The keywords that find each game in the search of the list of games, e.g. { "Spades": ["cards", "tiles"] }.
        // Premium games are left out for users who cannot start them.
        app.MapGet("/api/game-keywords", async (HttpContext context, IUserService users, IGameCatalog games) =>
        {
            var catalog = await games.GetAsync();
            var level = AuthSetup.GetSavedUserId(context.User) is { } id ? await users.GetUserLevelAsync(id) : null;
            return Results.Ok(catalog.Keywords
                .Where(game => UserLevelRules.CanStart(level, game.Key, catalog.Premium))
                .ToDictionary(game => game.Key.ToString(), game => game.Value));
        });

        // Saved users' chat, sound, card style, card colors and fast play. Guests keep theirs in the browser. The TV showing the
        // user's games, if any, draws the cards with the new ones.
        app.MapPut("/api/settings", async (UserSettingsChange change, HttpContext context, IUserService users, TvService tvs) =>
        {
            if (AuthSetup.GetSavedUserId(context.User) is not { } id)
            {
                return Results.Unauthorized();
            }

            if (await users.SetSettingsAsync(id, change) is { } error)
            {
                return Error(error);
            }

            if (await users.GetSettingsAsync(id) is { } saved)
            {
                await tvs.SetCardsAsync(id, saved);
            }

            return Results.NoContent();
        });

        // Saved users' preferred options per game: { saved, options }, with the game's defaults if none are saved.
        app.MapGet("/api/options/{gameType}", async (string gameType, HttpContext context, IGameOptionsService options) =>
        {
            if (AuthSetup.GetSavedUserId(context.User) is not { } id)
            {
                return Results.Unauthorized();
            }

            if (ParseGameType(gameType) is not { } type)
            {
                return Results.NotFound();
            }

            var saved = await options.GetAsync(id, type);
            return Results.Ok(new { saved = saved is not null, options = saved ?? GameOptions.Defaults(type) });
        });

        app.MapPut("/api/options/{gameType}", async (string gameType, Dictionary<string, string>? body, HttpContext context, IGameOptionsService options) =>
        {
            if (AuthSetup.GetSavedUserId(context.User) is not { } id)
            {
                return Results.Unauthorized();
            }

            if (ParseGameType(gameType) is not { } type)
            {
                return Results.NotFound();
            }

            return await options.SaveAsync(id, type, body) is { } error ? Error(error) : Results.NoContent();
        });
    }

    /// <summary>
    /// The game type named in an address, e.g. <c>PokerHeist</c> (any case), or null if there is no such game.
    /// </summary>
    private static GameType? ParseGameType(string name) =>
        Enum.TryParse<GameType>(name, ignoreCase: true, out var type) && Enum.IsDefined(type) && !int.TryParse(name, out _)
            ? type
            : null;

    /// <summary>
    /// Every game in the order of the list of games (see <see cref="GameRanking"/>): for a saved user, by their liked
    /// games and how much they play each game; for others (<paramref name="savedId"/> null), by sort priority.
    /// </summary>
    private static async Task<IReadOnlyList<GameType>> GameOrderAsync(Guid? savedId, IReadOnlyList<string> likedGames,
        GameCatalogSnapshot catalog, IGamePlayRepository plays, TimeProvider timeProvider)
    {
        var liked = likedGames.Select(Enum.Parse<GameType>).ToHashSet();
        var scores = savedId is { } id
            ? GameRanking.Scores(await plays.GetUserPlaysAsync(id), timeProvider.GetUtcNow())
            : new Dictionary<GameType, double>();
        return GameRanking.Order(catalog.SortPriorities, liked, scores);
    }

    /// <summary>
    /// The logged-in user with their current saved name and icon, or null if no one is logged in or the saved user
    /// no longer exists. Records saved users as active.
    /// </summary>
    private static async Task<ClaimsPrincipal?> RefreshAsync(ClaimsPrincipal principal, IUserService users)
    {
        if (AuthSetup.GetKind(principal) is not { } kind)
        {
            return null;
        }

        if (AuthSetup.GetSavedUserId(principal) is not { } id)
        {
            return principal;
        }

        return await users.GetActiveUserAsync(id) is { } user ? Saved(user, kind) : null;
    }

    /// <summary>
    /// A new guest, with a random name and icon.
    /// </summary>
    private static ClaimsPrincipal NewGuest() =>
        AuthSetup.CreateUser($"guest:{Guid.NewGuid():N}", UserRules.RandomGuestName(), UserRules.RandomIcon(), AuthSetup.GuestKind);

    /// <summary>
    /// Gives the seats of <paramref name="from"/> to <paramref name="to"/>, shown with the new name and icon, in every
    /// session in memory, and sends the new state of each session that changed.
    /// </summary>
    private static async Task TransferSeatsAsync(IGameSessionStore store, IHubContext<GameHub> hub, ITurnNotifier notifier,
        ClaimsPrincipal from, ClaimsPrincipal to, DateTimeOffset now)
    {
        var fromKey = GameHub.GetUserKey(from, "");
        var toKey = GameHub.GetUserKey(to, "");
        var profile = AuthSetup.GetProfile(to)!;
        foreach (var session in store.All.ToList())
        {
            if (session.TransferSeats(fromKey, toKey, profile, now))
            {
                await GameHub.BroadcastState(hub.Clients, store, notifier, session);
            }
        }
    }

    /// <summary>
    /// The login-token user for a saved user.
    /// </summary>
    private static ClaimsPrincipal Saved(User user, string kind) =>
        AuthSetup.CreateUser(user.Id.ToString(), user.DisplayName, user.Icon, kind);

    /// <summary>
    /// Responds with <c>{ accessToken }</c>, a new login token for <paramref name="user"/>.
    /// </summary>
    private static IResult Token(HttpContext context, ClaimsPrincipal user) =>
        Results.Ok(new { accessToken = AuthSetup.IssueToken(context, user) });

    /// <summary>
    /// Responds with a 400 error and a message to show.
    /// </summary>
    private static IResult Error(string? message) => Results.BadRequest(new { error = message ?? "Something went wrong" });

    /// <summary>
    /// The request body, or null if it is larger than <paramref name="maxBytes"/>.
    /// </summary>
    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, int maxBytes)
    {
        if (request.ContentLength > maxBytes)
        {
            return null;
        }

        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}
