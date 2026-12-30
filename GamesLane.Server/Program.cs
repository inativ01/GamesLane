using System.Text.Json.Serialization;
using GamesLane.Server.ApiDocs;
using GamesLane.Server.Auth;
using GamesLane.Server.Data;
using GamesLane.Server.Feedback;
using GamesLane.Server.Hosting;
using GamesLane.Server.Hubs;
using GamesLane.Server.Moderation;
using GamesLane.Server.Notifications;
using GamesLane.Server.Sessions;
using GamesLane.Server.Stats;
using GamesLane.Server.Tv;
using GamesLane.Server.Users;
using Microsoft.AspNetCore.SignalR;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    EnvironmentName = PullRequestPreview.EnvironmentName(Environment.GetEnvironmentVariable(PullRequestPreview.Variable)),
});

// Hosting platforms such as Render provide the port to listen on in the PORT environment variable.
if (builder.Configuration["PORT"] is { Length: > 0 } port)
{
    builder.WebHost.UseUrls($"http://+:{port}");
}

builder.AddGamesLaneDatabase();
builder.AddGamesLaneAuth();
builder.AddGamesLaneFeedback();
builder.AddGamesLaneStats();
builder.AddGamesLaneNotifications();
builder.AddGamesLaneModeration();
builder.AddGamesLaneTv();
builder.AddGamesLaneApiDocs();
builder.Services.AddHttpClient();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IGameOptionsService, GameOptionsService>();
builder.Services.AddSingleton<IGameCatalog, GameCatalog>();
builder.Services.AddHostedService<InactiveUserCleanup>();
builder.Services.AddSingleton<ISessionRepository, SessionRepository>();
builder.Services.AddSingleton<IGameSessionStore, GameSessionStore>();
builder.Services.AddSingleton<SavedGameService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHostedService<DisconnectedSeatsMonitor>();
builder.Services.AddHostedService<ExpiredSessionCleanup>();
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Each side sends a keep-alive message every 5 seconds and treats 10 seconds of silence as a lost connection, so a
// player whose phone or browser closed without saying goodbye shows as Reconnecting within about 10 seconds.
// The page's settings in common.js must match.
builder.Services.AddSignalR(options =>
    {
        options.KeepAliveInterval = TimeSpan.FromSeconds(5);
        options.ClientTimeoutInterval = TimeSpan.FromSeconds(10);
        options.AddFilter<ModerationHubFilter>();
    })
    .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

app.UseDefaultFiles();
app.Use((context, next) => SharedPages.Route(context) ? Task.CompletedTask : next());
// Browsers must check for a newer version before reusing a saved page or script, so a deploy takes effect immediately.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
});
app.UseAuthentication();
app.UseGamesLaneModeration();
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok("Healthy"));
app.MapAccountEndpoints();
app.MapExternalSignInEndpoints();
app.MapFeedbackEndpoints();
app.MapStatsEndpoints();
app.MapNotificationEndpoints();
app.MapModerationEndpoints();
app.MapTvEndpoints();
app.MapGamesLaneApiDocs();

// Public games cannot be joined by code, so they are not found here.
app.MapGet("/api/sessions/{code}", async (string code, IGameSessionStore store) =>
    await store.GetAsync(code) is { IsPublic: false } session ? Results.Ok(SessionInfo(session)) : Results.NotFound());

// Each invite link opened to a game is counted.
app.MapGet("/join/{code}", async (string code, IGameSessionStore store, ActivityCounter activity) =>
{
    if (await store.GetAsync(code) is not { IsPublic: false } session)
    {
        return Results.Redirect($"/?session={Uri.EscapeDataString(code.ToUpperInvariant())}&notfound=1");
    }

    await activity.CountAsync(ActivityEvent.OpenInvite, session.Type);
    return Results.Redirect($"{GameSessionStore.PageFor(session.Type)}?session={session.Id}");
});

app.MapHub<GameHub>("/hubs/game");

await app.MigrateDatabaseAsync();
await app.Services.GetRequiredService<ModerationService>().RefreshAsync();
app.Run();

// The response of GET /api/sessions/{code}: the session code, its game, and the page that plays it.
static object SessionInfo(IGameSession session) =>
    new { sessionId = session.Id, gameType = session.Type, page = GameSessionStore.PageFor(session.Type) };
