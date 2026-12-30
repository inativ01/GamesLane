using GamesLane.Server.Auth;
using GamesLane.Server.Data;
using GamesLane.Server.Hubs;
using GamesLane.Server.Sessions;
using GamesLane.Server.Tv;
using GamesLane.Server.Users;
using Microsoft.AspNetCore.SignalR;

namespace GamesLane.Server.Moderation;

/// <summary>
/// The body of <c>POST /api/admin/reports/{id}</c>: what to do about the report.
/// </summary>
public record ReportDecision(ReportResolution? Resolution);

/// <summary>
/// The users' blocked players, the admins' reports, and keeping banned users out. Reports and blocks are sent through the
/// game hub.
/// </summary>
public static class ModerationEndpoints
{
    private const int ResolvedReportsShown = 50;

    /// <summary>
    /// Registers the moderation service and where it keeps its data.
    /// </summary>
    public static void AddGamesLaneModeration(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton<IModerationRepository, ModerationRepository>();
        builder.Services.AddSingleton<ModerationService>();
    }

    /// <summary>
    /// Refuses banned users' requests with 403 and <c>{ error }</c>, except that <c>/auth/me</c> tells the page
    /// (<c>{ banned: true }</c>), and gives users whose name or picture was removed a new one in place of their login
    /// token's. After <c>UseAuthentication</c>.
    /// </summary>
    public static void UseGamesLaneModeration(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (AuthSetup.GetProfile(context.User) is null)
            {
                await next();
                return;
            }

            var moderation = context.RequestServices.GetRequiredService<ModerationService>();
            await moderation.RefreshAsync();
            if (moderation.IsBanned(GameHub.GetUserKey(context.User, "")))
            {
                if (context.Request.Path == "/auth/me")
                {
                    await context.Response.WriteAsJsonAsync(new
                    {
                        signedIn = false,
                        banned = true,
                        providers = Array.Empty<string>(),
                        icons = Array.Empty<string>(),
                        premiumGames = Array.Empty<string>(),
                    });
                    return;
                }

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = ModerationService.BannedError });
                return;
            }

            context.User = moderation.WithoutRemovedProfile(context.User) ?? context.User;
            await next();
        });
    }

    /// <summary>
    /// Maps <c>/api/blocks</c>, <c>/api/admin/reports</c> and <c>/api/admin/bans</c>.
    /// </summary>
    public static void MapModerationEndpoints(this WebApplication app)
    {
        // The players the logged-in user (also a guest) blocked: [{ id, name }], latest first.
        app.MapGet("/api/blocks", async (HttpContext context, ModerationService moderation) =>
            AuthSetup.GetProfile(context.User) is null
                ? Results.Unauthorized()
                : Results.Ok((await moderation.GetBlocksAsync(GameHub.GetUserKey(context.User, ""))).Select(b => new { b.Id, name = b.BlockedName })));

        app.MapDelete("/api/blocks/{id:guid}", async (Guid id, HttpContext context, ModerationService moderation) =>
        {
            if (AuthSetup.GetProfile(context.User) is null)
            {
                return Results.Unauthorized();
            }

            await moderation.UnblockAsync(GameHub.GetUserKey(context.User, ""), id);
            return Results.NoContent();
        });

        // Admins only (anyone else gets "not found"): the open reports, oldest first, then the latest resolved ones.
        app.MapGet("/api/admin/reports", async (HttpContext context, IUserService users, IModerationRepository repository,
            ModerationService moderation) =>
        {
            if (!await IsAdminAsync(context, users))
            {
                return Results.NotFound();
            }

            var reports = await repository.GetReportsAsync(ResolvedReportsShown);
            return Results.Ok(reports.Select(r => new
            {
                r.Id,
                r.CreatedAt,
                r.Reason,
                r.Details,
                r.ReporterName,
                r.ReportedName,
                r.ReportedIcon,
                reportedGuest = GameSessionStore.SavedUserIds(r.ReportedKeys).Count == 0,
                reportedBanned = r.ReportedKeys.Any(moderation.IsBanned),
                r.SessionId,
                r.MessageText,
                r.RecentMessages,
                r.ResolvedAt,
                r.Resolution,
            }));
        });

        // Admins only: acts on a report (see ReportResolution). 400 with { error } if it cannot be done.
        app.MapPost("/api/admin/reports/{id:guid}", async (Guid id, ReportDecision decision, HttpContext context, IUserService users,
            IModerationRepository repository, ModerationService moderation, TvService tvs) =>
        {
            if (!await IsAdminAsync(context, users))
            {
                return Results.NotFound();
            }

            if (decision.Resolution is not { } resolution || !Enum.IsDefined(resolution))
            {
                return Results.BadRequest(new { error = "Choose what to do" });
            }

            if (await moderation.ResolveAsync(id, resolution) is { } error)
            {
                return Results.BadRequest(new { error });
            }

            if (resolution == ReportResolution.Banned && await repository.FindReportAsync(id) is { } report)
            {
                foreach (var userId in GameSessionStore.SavedUserIds(report.ReportedKeys))
                {
                    await tvs.StopAsync(userId);
                }
            }

            return Results.NoContent();
        });

        // Admins only: ends the ban of a report's user.
        app.MapPost("/api/admin/reports/{id:guid}/unban", async (Guid id, HttpContext context, IUserService users, ModerationService moderation) =>
            !await IsAdminAsync(context, users) ? Results.NotFound()
                : await moderation.UnbanAsync(id) is { } error ? Results.BadRequest(new { error })
                    : Results.NoContent());

        // Admins only: everyone banned, latest first.
        app.MapGet("/api/admin/bans", async (HttpContext context, IUserService users, ModerationService moderation) =>
            await IsAdminAsync(context, users) ? Results.Ok(moderation.GetBans()) : Results.NotFound());

        // Admins only: ends a ban.
        app.MapPost("/api/admin/bans/{id:guid}/unban", async (Guid id, HttpContext context, IUserService users, ModerationService moderation) =>
            !await IsAdminAsync(context, users) ? Results.NotFound()
                : await moderation.EndBanAsync(id) is { } error ? Results.BadRequest(new { error })
                    : Results.NoContent());
    }

    private static async Task<bool> IsAdminAsync(HttpContext context, IUserService users) =>
        AuthSetup.GetSavedUserId(context.User) is { } id && UserLevelRules.IsAdmin(await users.GetUserLevelAsync(id));
}

/// <summary>
/// Refuses the hub calls of connections opened before their user was banned or their name removed.
/// </summary>
public class ModerationHubFilter(ModerationService moderation) : IHubFilter
{
    /// <inheritdoc />
    public async ValueTask<object?> InvokeMethodAsync(HubInvocationContext context, Func<HubInvocationContext, ValueTask<object?>> next)
    {
        if (AuthSetup.GetProfile(context.Context.User) is not null)
        {
            await moderation.RefreshAsync();
            if (moderation.IsBanned(GameHub.GetUserKey(context.Context.User, "")))
            {
                throw new HubException(ModerationService.BannedError);
            }

            if (moderation.WithoutRemovedProfile(context.Context.User!) is not null)
            {
                throw new HubException("Your name was removed. Reload the page to go on");
            }
        }

        return await next(context);
    }
}
