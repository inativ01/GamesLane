using System.Security.Claims;
using GamesLane.Server.Auth;
using GamesLane.Server.Data;
using GamesLane.Server.Hubs;
using GamesLane.Server.Moderation;
using GamesLane.Server.Notifications;
using GamesLane.Server.Sessions;
using GamesLane.Server.Stats;
using GamesLane.Server.Users;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;

namespace GamesLane.Server.Tests;

// The filter of offensive words, reporting and blocking players, and what admins do about the reports.
public class ModerationTests
{
    private const string Ann = "user:guest:ann";
    private const string Bob = "user:guest:bob";
    private const string Cat = "user:guest:cat";
    private static readonly Guid DanId = Guid.Parse("11111111-2222-3333-4444-555555555555");
    private static readonly string Dan = $"user:{DanId}";
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("what the fuck")]
    [InlineData("FUCKING hell")]
    [InlineData("you sh1t!")]
    [InlineData("shiiiit")]
    [InlineData("s h i t")]
    [InlineData("@sshole")]
    [InlineData("eres un cabrón")]
    [InlineData("quel connard")]
    [InlineData("seu viadinho")]
    [InlineData("יא שרמוטה")]
    [InlineData("你是傻逼吗")]
    [InlineData("你是個婊子")]
    [InlineData("口交")]
    [InlineData("操你")]
    [InlineData("黑鬼")]
    public void Offensive_messages_are_found_in_every_language(string text) => Assert.True(ContentFilter.IsOffensive(text));

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("Good game! 455 points")]
    [InlineData("I live in Scunthorpe, near Essex")]
    [InlineData("Assaf! I pass the class")]
    [InlineData("Je suis en retard, ma chatte dort")]
    [InlineData("כוס קפה?")]
    [InlineData("Maricarmen y Kike juegan")]
    [InlineData("Nazir, a b c d")]
    [InlineData("see u")]
    [InlineData("你好，我赢了")]
    [InlineData("kkk boa jogada")]
    [InlineData("Shiitake or shitake?")]
    [InlineData("יש לי תואר בתזונה")]
    [InlineData("路口交通很堵")]
    [InlineData("体操你会吗")]
    [InlineData("异性交友")]
    [InlineData("这个角色情节很好")]
    [InlineData("做爱好的事")]
    [InlineData("我有黑鬼牌")]
    public void Ordinary_messages_pass(string? text) => Assert.False(ContentFilter.IsOffensive(text));

    [Theory]
    [InlineData("xXfuckXx", true)]
    [InlineData("f_u_c_k", true)]
    [InlineData("Sh.it", true)]
    [InlineData("fu ck", true)]
    [InlineData("Ana L", false)]
    [InlineData("ana_l", false)]
    [InlineData("Shiitake", false)]
    [InlineData("Guest-042", false)]
    [InlineData("Dana Cohen", false)]
    public void Names_are_also_checked_without_their_signs(string name, bool offensive) =>
        Assert.Equal(offensive, ContentFilter.IsOffensiveName(name));

    [Fact]
    public void A_message_with_offensive_words_is_refused()
    {
        var session = Session(Ann, Bob);

        Assert.False(session.TrySendChat(Ann, Profile("Ann"), "oh shit", Now, out _, out var error));

        Assert.Equal("Your message has words that are not allowed", error);
        Assert.Empty(session.GetChat());
    }

    [Fact]
    public async Task A_report_keeps_the_message_and_notifies_the_admins_and_hides_the_message_from_the_reporter_only()
    {
        var session = Session(Ann, Bob);
        var number = Say(session, Bob, "You are stupid");
        var world = new World(session);
        world.Repository.Admins.Add(Dan);
        world.Devices.Add(new DeviceToken { Token = "phone", UserKey = Dan, Language = "en" });

        var error = await world.Moderation.ReportAsync(session, Ann, Profile("Ann"),
            new ReportRequest(PlayerId(session, Bob), number, ReportReason.Harassment, " Again ", false));

        Assert.Null(error);
        var report = Assert.Single(world.Repository.Reports);
        Assert.Equal((Ann, Bob, "Bob", "You are stupid", "Again"), (report.ReporterKey, report.ReportedKey, report.ReportedName, report.MessageText, report.Details));
        Assert.Equal("/admin.html", Assert.Single(world.Sent).Path);
        Assert.Empty(await world.Moderation.GetChatAsync(session, Ann, []));
        Assert.Single(await world.Moderation.GetChatAsync(session, Bob, []));
        Assert.Empty(world.Repository.Blocks);
    }

    [Fact]
    public async Task A_report_needs_a_reason_and_another_player_and_there_is_a_limit_per_hour()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        ReportRequest Request(string? playerId, ReportReason reason = ReportReason.Other, string? details = null) => new(playerId, null, reason, details, false);
        Task<string?> Report(ReportRequest request) => world.Moderation.ReportAsync(session, Ann, Profile("Ann"), request);

        Assert.Equal("Choose a reason", await Report(Request(PlayerId(session, Bob), ReportReason.Block)));
        Assert.Equal("You cannot report or block yourself", await Report(Request(PlayerId(session, Ann))));
        Assert.Equal("This player is no longer in the game", await Report(Request("nobody")));
        Assert.Equal("Write at most 500 characters", await Report(Request(PlayerId(session, Bob), details: new string('a', 501))));
        for (var i = 0; i < ModerationService.ReportsPerHour; i++)
        {
            Assert.Null(await Report(Request(PlayerId(session, Bob))));
        }

        Assert.Equal("You have sent several reports. Try again in an hour", await Report(Request(PlayerId(session, Bob))));
    }

    [Fact]
    public async Task Blocking_a_player_hides_their_messages_and_reports_them_with_their_latest_messages_once()
    {
        var session = Session(Ann, Bob, Cat);
        Say(session, Bob, "One");
        Say(session, Bob, "Two");
        Say(session, Cat, "Hi");
        var world = new World(session);

        Assert.Null(await world.Moderation.BlockAsync(session, Ann, Profile("Ann"), PlayerId(session, Bob), null));
        Assert.Null(await world.Moderation.BlockAsync(session, Ann, Profile("Ann"), PlayerId(session, Bob), null));

        var report = Assert.Single(world.Repository.Reports);
        Assert.Equal((ReportReason.Block, "One\nTwo"), (report.Reason, report.RecentMessages));
        var entry = await world.Hub(Ann, "Ann").EnterSession(session.Id);
        Assert.Equal([PlayerId(session, Bob)], entry.BlockedPlayers);
        Assert.Equal("Hi", Assert.Single(entry.Chat).Text);

        // Bob's next message goes to everyone but Ann.
        world.Messages.Clear();
        await world.Hub(Bob, "Bob").SendChatMessage(session.Id, "Three");
        var sent = Assert.Single(world.Messages, m => m.Method == GameHub.ChatMessageReceived);
        Assert.Equal($"session:{session.Id} except {Ann}", sent.To);

        // Ann knows that Bob, whom she blocked, enters before the game shows him.
        world.Messages.Clear();
        await world.Hub(Bob, "Bob").EnterSession(session.Id);
        Assert.Equal((Ann, ModerationService.PlayersBlocked), (world.Messages[0].To, world.Messages[0].Method));

        await world.Moderation.UnblockAsync(Ann, Assert.Single(await world.Moderation.GetBlocksAsync(Ann)).Id);
        Assert.Empty((await world.Hub(Ann, "Ann").EnterSession(session.Id)).BlockedPlayers);
    }

    [Theory]
    [InlineData(Ann, Bob)]
    [InlineData(Bob, Ann)]
    public async Task Users_who_blocked_one_another_are_not_seated_together_in_public_games(string blocker, string blocked)
    {
        var session = new TicTacToeSession("ABC123");
        session.MakePublic();
        Assert.True(session.TryTakeNextSeat(Bob, Profile("Bob"), Bob, out _));
        var world = new World(session);
        await world.Repository.AddBlockAsync(new UserBlock { BlockerKey = blocker, BlockedKey = blocked, BlockedName = "Player" });

        Assert.Null(await world.Hub(Ann, "Ann").JoinPublicGame(GameType.TicTacToe));
        Assert.False(session.IsSeated(Ann));
        Assert.Equal(session.Id, await world.Hub(Cat, "Cat").JoinPublicGame(GameType.TicTacToe));
    }

    [Fact]
    public async Task An_admin_removes_a_message_for_everyone()
    {
        var session = Session(Ann, Bob);
        var number = Say(session, Bob, "Bad");
        Say(session, Bob, "Good");
        var world = new World(session);
        var report = await ReportBob(world, session, number);

        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.MessageRemoved));

        Assert.Equal("Good", Assert.Single(session.GetChat()).Text);
        Assert.Equal(ReportResolution.MessageRemoved, report.Resolution);
        Assert.Contains(world.Messages, m => m.Method == ModerationService.ChatMessagesRemoved);
        Assert.False(world.Moderation.IsBanned(Bob));
    }

    [Fact]
    public async Task A_removed_name_is_replaced_in_the_game_and_in_login_tokens_and_cannot_be_taken_again()
    {
        var session = Session(Ann, Bob);
        var number = Say(session, Bob, "Hi");
        var world = new World(session);
        var report = await ReportBob(world, session, number);

        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.ProfileReset));

        Assert.Equal(ModerationService.ReplacementName, session.ProfileOf(Bob)!.Name);
        Assert.Equal(ModerationService.ReplacementName, Assert.Single(session.GetChat()).Name);
        Assert.Contains(world.Messages, m => (m.To, m.Method) == (Bob, ModerationService.AccountChanged));
        Assert.Equal(ModerationService.ReplacementName, AuthSetup.GetProfile(world.Moderation.WithoutRemovedProfile(User(Bob, "Bob"))!)!.Name);
        Assert.Null(world.Moderation.WithoutRemovedProfile(User(Bob, "Robert")));
        Assert.Null(world.Moderation.WithoutRemovedProfile(User(Ann, "Bob")));
        Assert.True(world.Moderation.IsNameRemoved(Bob, " Bob "));
    }

    [Fact]
    public async Task A_banned_user_loses_their_seat_and_messages_and_every_open_report_of_them_is_resolved()
    {
        var session = Session(Ann, Bob, Cat);
        var number = Say(session, Bob, "Bad");
        Say(session, Ann, "Hi");
        var world = new World(session);
        var report = await ReportBob(world, session, number);
        var other = await ReportBob(world, session, number);

        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.Banned));

        Assert.False(session.IsSeated(Bob));
        Assert.Equal("Hi", Assert.Single(session.GetChat()).Text);
        Assert.Equal(ReportResolution.Banned, other.Resolution);
        Assert.Equal([Bob], world.RemovedFromGroups);
        Assert.Contains(world.Messages, m => (m.To, m.Method) == (Bob, ModerationService.AccountChanged));
        Assert.True(world.Moderation.IsBanned(Bob));

        // A connection opened before the ban can do nothing more.
        var filter = new ModerationHubFilter(world.Moderation);
        var hub = world.Hub(Bob, "Bob");
        var call = new HubInvocationContext(hub.Context, null!, hub, typeof(GameHub).GetMethod(nameof(GameHub.EnterSession))!, []);
        await Assert.ThrowsAsync<HubException>(async () => await filter.InvokeMethodAsync(call, _ => ValueTask.FromResult<object?>(null)));

        Assert.Null(await world.Moderation.UnbanAsync(report.Id));
        Assert.False(world.Moderation.IsBanned(Bob));
    }

    [Fact]
    public async Task A_game_saved_before_a_ban_is_cleaned_when_it_is_opened()
    {
        var session = Session(Ann, Bob);
        Say(session, Bob, "Bad");
        var world = new World(session);
        world.Repository.Sanctions[Bob] = new UserSanction { UserKey = Bob, BannedAt = Now };
        await world.Moderation.RefreshAsync();

        var entry = await world.Hub(Ann, "Ann").EnterSession(session.Id);

        Assert.Empty(entry.Chat);
        Assert.DoesNotContain(entry.State.Seats, s => s?.Name == "Bob");
    }

    [Fact]
    public async Task A_ban_follows_a_reported_guest_who_logged_in_and_so_does_its_end()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        var report = await ReportBob(world, session, Say(session, Bob, "Bad"));
        await world.Moderation.LinkUserAsync(Bob, Dan, Profile("Dan"));
        Assert.True(session.TransferSeats(Bob, Dan, Profile("Dan"), Now));

        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.Banned));

        Assert.True(world.Moderation.IsBanned(Bob));
        Assert.True(world.Moderation.IsBanned(Dan));
        Assert.False(session.IsSeated(Dan));
        Assert.Null(await world.Moderation.UnbanAsync(report.Id));
        Assert.False(world.Moderation.IsBanned(Bob));
        Assert.False(world.Moderation.IsBanned(Dan));
    }

    [Fact]
    public async Task A_ban_is_listed_once_per_person_and_can_be_ended_after_its_report_is_deleted()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        var report = await ReportBob(world, session, Say(session, Bob, "Bad"));
        Assert.Empty(world.Moderation.GetBans());

        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.Banned));
        Assert.True(Assert.Single(world.Moderation.GetBans()).Guest);
        await world.Moderation.LinkUserAsync(Bob, Dan, Profile("Dan"));
        world.Repository.Reports.Clear();

        var ban = Assert.Single(world.Moderation.GetBans());
        Assert.Equal((report.ReportedName, report.ReportedIcon, false, world.Repository.Sanctions[Bob].BannedAt),
            (ban.Name, ban.Icon, ban.Guest, ban.BannedAt));
        Assert.Null(await world.Moderation.EndBanAsync(ban.Id));

        Assert.False(world.Moderation.IsBanned(Bob));
        Assert.False(world.Moderation.IsBanned(Dan));
        Assert.Empty(world.Moderation.GetBans());
        Assert.Null(world.Repository.Sanctions[Dan].BannedName);
        Assert.Equal("That ban has already ended", await world.Moderation.EndBanAsync(ban.Id));
    }

    [Fact]
    public async Task A_guest_who_logged_in_as_an_admin_cannot_be_banned()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        var report = await ReportBob(world, session, Say(session, Bob, "Bad"));
        world.Repository.Admins.Add(Dan);
        await world.Moderation.LinkUserAsync(Bob, Dan, Profile("Dan"));

        Assert.Equal("An admin cannot be banned", await world.Moderation.ResolveAsync(report.Id, ReportResolution.Banned));
    }

    [Fact]
    public async Task Sanctions_follow_a_user_who_logs_in_or_out()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        var report = await ReportBob(world, session, Say(session, Bob, "Bad"));
        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.ProfileReset));

        await world.Moderation.LinkUserAsync(Bob, Dan, Profile("Bob"));
        Assert.True(world.Moderation.IsNameRemoved(Dan, "Bob"));
        Assert.Equal([DanId], world.Repository.ProfilesReset);
        Assert.False(world.Moderation.IsBanned(Dan));

        Assert.Null(await world.Moderation.ResolveAsync(report.Id, ReportResolution.Banned));
        await world.Moderation.LinkUserAsync(Dan, Cat, Profile("Cat"));
        Assert.True(world.Moderation.IsBanned(Cat));
    }

    [Fact]
    public async Task Every_name_removed_from_a_user_stays_removed()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        Assert.Null(await world.Moderation.ResolveAsync((await ReportBob(world, session, Say(session, Bob, "Hi"))).Id, ReportResolution.ProfileReset));

        // The second report is of "Player", then of another name.
        Assert.Null(await world.Moderation.ResolveAsync((await ReportBob(world, session, 1)).Id, ReportResolution.ProfileReset));
        Assert.True(world.Moderation.IsNameRemoved(Bob, "Bob"));
        session.ResetProfile(Bob, Profile("Worse"));
        Assert.Null(await world.Moderation.ResolveAsync((await ReportBob(world, session, 1)).Id, ReportResolution.ProfileReset));

        Assert.True(world.Moderation.IsNameRemoved(Bob, "Bob"));
        Assert.True(world.Moderation.IsNameRemoved(Bob, "Worse"));
    }

    [Fact]
    public async Task A_reported_message_stays_hidden_from_a_reporter_who_logs_in()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        await ReportBob(world, session, Say(session, Bob, "Bad"));

        await world.Moderation.LinkUserAsync(Ann, Dan, Profile("Dan"));

        Assert.Empty(await world.Moderation.GetChatAsync(session, Dan, []));
        Assert.Single(await world.Moderation.GetChatAsync(session, Cat, []));
    }

    [Fact]
    public async Task A_message_sent_while_the_chat_is_read_is_in_it()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        world.Repository.WhileReading = () =>
        {
            Say(session, Bob, "Hi");
            return Task.CompletedTask;
        };

        Assert.Equal("Hi", Assert.Single(await world.Moderation.GetChatAsync(session, Ann, [])).Text);
    }

    [Fact]
    public async Task A_blocked_player_who_logged_in_and_out_is_listed_and_unblocked_once()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        Assert.Null(await world.Moderation.BlockAsync(session, Ann, Profile("Ann"), PlayerId(session, Bob), null));
        await world.Moderation.LinkUserAsync(Bob, Dan, Profile("Dan"));
        await world.Moderation.LinkUserAsync(Dan, Cat, Profile("Cat"));
        Assert.Equal(3, (await world.Moderation.BlockedByAsync(Ann)).Count);

        await world.Moderation.UnblockAsync(Ann, Assert.Single(await world.Moderation.GetBlocksAsync(Ann)).Id);

        Assert.Empty(await world.Moderation.BlockedByAsync(Ann));
    }

    [Fact]
    public async Task A_failure_to_link_a_user_who_logs_in_is_not_thrown_and_the_rest_is_still_done()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        await ReportBob(world, session, Say(session, Bob, "Bad"));
        world.Repository.FailCopyingBlocks = true;

        await world.Moderation.LinkUserAsync(Bob, Dan, Profile("Dan"));
        await world.Moderation.DeleteBlocksAsync(Bob);

        Assert.Equal([Dan], world.Repository.Reports[0].OtherReportedKeys);
    }

    [Fact]
    public async Task A_ban_made_while_the_sanctions_are_read_again_is_kept()
    {
        var session = Session(Ann, Bob);
        var world = new World(session);
        var report = await ReportBob(world, session, Say(session, Bob, "Bad"));
        var reading = new TaskCompletionSource();
        world.Repository.WhileReadingSanctions = () => reading.Task;

        var refresh = world.Moderation.RefreshAsync();
        var ban = world.Moderation.ResolveAsync(report.Id, ReportResolution.Banned);
        Assert.False(ban.IsCompleted);
        reading.SetResult();
        await refresh;
        Assert.Null(await ban);

        Assert.True(world.Moderation.IsBanned(Bob));
    }

    [Fact]
    public async Task Everyone_waits_until_the_sanctions_were_read_once()
    {
        var world = new World(Session(Ann, Bob));
        world.Repository.Sanctions[Bob] = new UserSanction { UserKey = Bob, BannedAt = Now };
        var reading = new TaskCompletionSource();
        world.Repository.WhileReadingSanctions = () => reading.Task;

        var first = world.Moderation.RefreshAsync();
        var second = world.Moderation.RefreshAsync();
        Assert.False(second.IsCompleted);
        reading.SetResult();
        await second;

        Assert.True(world.Moderation.IsBanned(Bob));
        await first;
    }

    [Fact]
    public async Task A_failed_first_read_of_the_sanctions_is_not_ignored()
    {
        var world = new World(Session(Ann, Bob));
        world.Repository.Sanctions[Bob] = new UserSanction { UserKey = Bob, BannedAt = Now };
        world.Repository.WhileReadingSanctions = () => throw new InvalidOperationException();
        await Assert.ThrowsAsync<InvalidOperationException>(world.Moderation.RefreshAsync);

        world.Repository.WhileReadingSanctions = null;
        await world.Moderation.RefreshAsync();

        Assert.True(world.Moderation.IsBanned(Bob));
    }

    [Fact]
    public void The_notice_that_a_player_left_a_public_game_says_which_player()
    {
        var session = new TicTacToeSession("ABC123");
        session.MakePublic();
        Assert.True(session.TryTakeNextSeat(Ann, Profile("Ann"), Ann, out _));
        Assert.True(session.TryTakeNextSeat(Bob, Profile("Bob"), Bob, out _));
        Assert.True(session.TryNewGame(Ann, 0, out var error), error);
        var bob = PlayerId(session, Bob);

        Assert.True(session.RemoveUser(Bob));

        var state = session.GetPublicState();
        Assert.Equal(("Bob left the game", bob), (state.Notice, state.NoticePlayerId));
    }

    [Fact]
    public async Task An_admin_cannot_be_banned()
    {
        var session = Session(Ann, Dan);
        var world = new World(session);
        world.Repository.Admins.Add(Dan);
        Assert.Null(await world.Moderation.BlockAsync(session, Ann, Profile("Ann"), PlayerId(session, Dan), null));

        Assert.Equal("An admin cannot be banned", await world.Moderation.ResolveAsync(world.Repository.Reports[0].Id, ReportResolution.Banned));

        Assert.False(world.Moderation.IsBanned(Dan));
        Assert.True(session.IsSeated(Dan));
    }

    // A moderation service for a test about something else: nothing is blocked or banned.
    internal static ModerationService Moderation(IGameSession session) => new World(session).Moderation;

    private static PlayerProfile Profile(string name) => new(name, "🦊");

    private static ClaimsPrincipal User(string userKey, string name) =>
        AuthSetup.CreateUser(userKey["user:".Length..], name, "🦊", AuthSetup.GuestKind);

    // A private session in the lobby, with each user seated from a connection named as the user.
    private static RichManPoorManSession Session(params string[] userKeys)
    {
        var session = new RichManPoorManSession("ABC123");
        foreach (var userKey in userKeys)
        {
            session.Enter(userKey, Profile(NameOf(userKey)), userKey);
        }

        return session;
    }

    private static string NameOf(string userKey) => userKey switch { Ann => "Ann", Bob => "Bob", Cat => "Cat", _ => "Dan" };

    private static string PlayerId(IGameSession session, string userKey) => session.PlayerIdsOf([userKey]).Single();

    private static int Say(IGameSession session, string userKey, string text)
    {
        Assert.True(session.TrySendChat(userKey, Profile(NameOf(userKey)), text, Now, out var message, out var error), error);
        return message.Number;
    }

    private static async Task<UserReport> ReportBob(World world, IGameSession session, int number)
    {
        Assert.Null(await world.Moderation.ReportAsync(session, Ann, Profile("Ann"),
            new ReportRequest(PlayerId(session, Bob), number, ReportReason.Other, null, false)));
        return world.Repository.Reports[^1];
    }

    // The moderation service around one session, with everything it sends recorded.
    private sealed class World : IGameSessionStore, IDeviceTokenRepository, IPushSender, ITurnNotifier, IHubContext<GameHub>, IGroupManager,
        IHubClients, IHubCallerClients, IGameCatalog, IActivityRepository
    {
        private readonly IGameSession _session;

        public World(IGameSession session)
        {
            _session = session;
            Moderation = new ModerationService(Repository, this, this, this, this, this, new Time(), NullLogger<ModerationService>.Instance);
        }

        public MemoryRepository Repository { get; } = new();
        public ModerationService Moderation { get; }
        public List<PushNotification> Sent { get; } = [];
        public List<(string To, string Method)> Messages { get; } = [];
        public List<string> RemovedFromGroups { get; } = [];
        public List<DeviceToken> Devices { get; } = [];

        public GameHub Hub(string userKey, string name) =>
            new(this, new Time(), null!, null!, new ActivityCounter(this, new Time(), NullLogger<ActivityCounter>.Instance), this, null!, null!, this, Moderation, this,
                NullLogger<GameHub>.Instance)
            {
                Context = new CallerContext(userKey, User(userKey, name)),
                Clients = this,
                Groups = this,
            };

        public Task<IGameSession> CreateAsync(GameType type, Action<IGameSession>? prepare = null) => throw new NotSupportedException();
        public Task<IGameSession?> GetAsync(string sessionId) => Task.FromResult(sessionId == _session.Id ? _session : null);
        public Task<IGameSession?> PeekAsync(string sessionId) => GetAsync(sessionId);
        public Task SaveAsync(IGameSession session) => Task.CompletedTask;
        public Task UnloadAsync(IGameSession session) => Task.CompletedTask;
        public IEnumerable<IGameSession> All => [_session];
        public DateTimeOffset LastActivity(IGameSession session) => Now;

        public Task SaveAsync(string token, DevicePlatform platform, string userKey, bool isSandbox, string language, DateTimeOffset now) => throw new NotSupportedException();
        public Task<IReadOnlyList<DeviceToken>> GetForUserAsync(string userKey) => Task.FromResult<IReadOnlyList<DeviceToken>>([.. Devices.Where(d => d.UserKey == userKey)]);
        public Task DeleteAsync(string token) => throw new NotSupportedException();
        public Task DeleteForUserAsync(string userKey) => Task.FromResult(Devices.RemoveAll(d => d.UserKey == userKey));
        public Task<int> DeleteUnusedAsync(DateTimeOffset before) => throw new NotSupportedException();

        public bool IsConfigured => true;

        public Task<PushResult> SendAsync(DeviceToken device, PushNotification notification)
        {
            Sent.Add(notification);
            return Task.FromResult(PushResult.Sent);
        }

        public void SetPageHidden(string connectionId, bool hidden)
        {
        }

        public void ConnectionClosed(string connectionId)
        {
        }

        public Task SessionChangedAsync(IGameSession session) => Task.CompletedTask;

        Task<GameCatalogSnapshot> IGameCatalog.GetAsync() => Task.FromResult(new GameCatalogSnapshot(
            new Dictionary<GameType, int>(), new HashSet<GameType>(), new Dictionary<GameType, IReadOnlyList<string>>()));

        public Task AddAsync(DateOnly day, ActivityEvent activity, string gameType, string detail, int count) => Task.CompletedTask;
        public Task<IReadOnlyList<ActivityCount>> GetAsync(DateOnly from, DateOnly to) => throw new NotSupportedException();

        IHubClients IHubContext<GameHub>.Clients => this;
        public IGroupManager Groups => this;
        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            RemovedFromGroups.Add(connectionId);
            return Task.CompletedTask;
        }

        IClientProxy IHubClients<IClientProxy>.All => throw new NotSupportedException();
        public IClientProxy Caller => throw new NotSupportedException();
        public IClientProxy Others => throw new NotSupportedException();
        public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
        public IClientProxy Client(string connectionId) => new Proxy(this, connectionId);
        public IClientProxy Clients(IReadOnlyList<string> connectionIds) => new Proxy(this, string.Join(',', connectionIds));
        public IClientProxy Group(string groupName) => new Proxy(this, groupName);
        public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excluded) => new Proxy(this, $"{groupName} except {string.Join(',', excluded)}");
        IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
        public IClientProxy OthersInGroup(string groupName) => throw new NotSupportedException();
        IClientProxy IHubClients<IClientProxy>.User(string userId) => throw new NotSupportedException();
        public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();

        private sealed class Proxy(World world, string to) : IClientProxy
        {
            public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
            {
                world.Messages.Add((to, method));
                return Task.CompletedTask;
            }
        }
    }

    private sealed class Time : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class CallerContext(string connectionId, ClaimsPrincipal user) : HubCallerContext
    {
        public override string ConnectionId => connectionId;
        public override string? UserIdentifier => null;
        public override ClaimsPrincipal? User => user;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
        }
    }

    // The reports, blocks and sanctions, in memory.
    private sealed class MemoryRepository : IModerationRepository
    {
        public Dictionary<string, UserSanction> Sanctions { get; } = [];
        public List<UserBlock> Blocks { get; } = [];
        public List<UserReport> Reports { get; } = [];
        public List<string> Admins { get; } = [];
        public List<Guid> ProfilesReset { get; } = [];
        public Func<Task>? WhileReading { get; set; }
        public Func<Task>? WhileReadingSanctions { get; set; }
        public bool FailCopyingBlocks { get; set; }

        public async Task<IReadOnlyList<UserSanction>> GetSanctionsAsync()
        {
            UserSanction[] read = [.. Sanctions.Values];
            await (WhileReadingSanctions?.Invoke() ?? Task.CompletedTask);
            return read;
        }

        public Task SaveSanctionAsync(UserSanction sanction)
        {
            Sanctions[sanction.UserKey] = sanction;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<UserBlock>> GetBlocksAsync(string blockerKey) =>
            Task.FromResult<IReadOnlyList<UserBlock>>([.. Blocks.Where(b => b.BlockerKey == blockerKey)]);

        public Task<IReadOnlyList<string>> GetBlockersAsync(string blockedKey) =>
            Task.FromResult<IReadOnlyList<string>>([.. Blocks.Where(b => b.BlockedKey == blockedKey).Select(b => b.BlockerKey)]);

        public Task<bool> AddBlockAsync(UserBlock block)
        {
            var isNew = !Blocks.Any(b => (b.BlockerKey, b.BlockedKey) == (block.BlockerKey, block.BlockedKey));
            if (isNew)
            {
                Blocks.Add(block);
            }

            return Task.FromResult(isNew);
        }

        public Task RemoveBlockAsync(string blockerKey, Guid id)
        {
            var group = Blocks.Find(b => b.BlockerKey == blockerKey && b.Id == id)?.GroupId;
            return Task.FromResult(Blocks.RemoveAll(b => b.GroupId == group));
        }

        public Task CopyBlocksAsync(string fromKey, string toKey, DateTimeOffset now)
        {
            if (FailCopyingBlocks)
            {
                throw new InvalidOperationException();
            }

            foreach (var block in Blocks.Where(b => b.BlockedKey == fromKey).ToList())
            {
                Blocks.Add(new UserBlock
                {
                    Id = Guid.NewGuid(), GroupId = block.GroupId, BlockerKey = block.BlockerKey, BlockedKey = toKey,
                    BlockedName = block.BlockedName, CreatedAt = now,
                });
            }

            return Task.CompletedTask;
        }

        public Task LinkReportsAsync(string fromKey, string toKey)
        {
            Reports.Where(r => IsReporter(r, fromKey)).ToList().ForEach(r => r.OtherReporterKeys.Add(toKey));
            Reports.Where(r => r.ReportedKeys.Contains(fromKey)).ToList().ForEach(r => r.OtherReportedKeys.Add(toKey));
            return Task.CompletedTask;
        }

        private static bool IsReporter(UserReport report, string userKey) => report.ReporterKey == userKey || report.OtherReporterKeys.Contains(userKey);

        public Task DeleteBlocksAsync(string userKey) => throw new NotSupportedException();

        public Task AddReportAsync(UserReport report)
        {
            Reports.Add(report);
            return Task.CompletedTask;
        }

        public Task<int> CountReportsAsync(string reporterKey, DateTimeOffset since) =>
            Task.FromResult(Reports.Count(r => IsReporter(r, reporterKey) && r.CreatedAt >= since));

        public async Task<IReadOnlyList<int>> GetReportedMessagesAsync(string reporterKey, string sessionId)
        {
            await (WhileReading?.Invoke() ?? Task.CompletedTask);
            return [.. Reports.Where(r => IsReporter(r, reporterKey) && r.SessionId == sessionId).Select(r => r.MessageNumber).OfType<int>()];
        }

        public Task<UserReport?> FindReportAsync(Guid id) => Task.FromResult(Reports.Find(r => r.Id == id));
        public Task<IReadOnlyList<UserReport>> GetReportsAsync(int resolved) => throw new NotSupportedException();
        public Task<int> CountOpenReportsAsync() => throw new NotSupportedException();

        public Task ResolveAsync(UserReport report, ReportResolution resolution, bool allOfUser, DateTimeOffset now)
        {
            foreach (var item in Reports.Where(r => r == report || (allOfUser && r.ReportedKeys.Intersect(report.ReportedKeys).Any() && r.ResolvedAt is null)))
            {
                (item.Resolution, item.ResolvedAt) = (resolution, now);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<string>> GetAdminKeysAsync() => Task.FromResult<IReadOnlyList<string>>(Admins);

        public Task ResetProfileAsync(Guid userId, string name, string icon)
        {
            ProfilesReset.Add(userId);
            return Task.CompletedTask;
        }

        public Task<int> CleanUpAsync(DateTimeOffset resolvedBefore, DateTimeOffset guestBlocksBefore) => throw new NotSupportedException();
    }
}
