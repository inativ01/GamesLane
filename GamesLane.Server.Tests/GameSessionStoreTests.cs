using GamesLane.Server.Data;
using GamesLane.Server.Games.FiveDice;
using GamesLane.Server.Games.NineMensMorris;
using GamesLane.Server.Sessions;
using GamesLane.Server.Stats;
using GamesLane.Server.Users;
using Microsoft.Extensions.Logging.Abstractions;

namespace GamesLane.Server.Tests;

public class GameSessionStoreTests
{
    private static readonly PlayerProfile Alice = new("Alice", "🦊");
    private static readonly PlayerProfile Bob = new("Bob", "🐼");

    [Fact]
    public async Task Creates_six_character_codes_without_ambiguous_characters_and_saves_them()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);

        var id = (await store.CreateAsync(GameType.TicTacToe)).Id;

        Assert.Equal(6, id.Length);
        Assert.All(id, c => Assert.Contains(c, "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"));
        Assert.True(await repository.ExistsAsync(id));
    }

    [Fact]
    public async Task Codes_are_unique()
    {
        var store = new GameSessionStore(new MemoryRepository());

        var ids = new List<string>();
        for (var i = 0; i < 1000; i++)
        {
            ids.Add((await store.CreateAsync(GameType.TicTacToe)).Id);
        }

        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public async Task Creates_a_session_of_the_requested_game_type()
    {
        var store = new GameSessionStore(new MemoryRepository());
        var pages = new Dictionary<GameType, string>
        {
            [GameType.TicTacToe] = "/tictactoe.html",
            [GameType.PokerHeist] = "/poker-heist.html",
            [GameType.Backgammon] = "/backgammon.html",
            [GameType.RichManPoorMan] = "/rich-man-poor-man.html",
            [GameType.FiveDice] = "/five-dice.html",
            [GameType.FinalCard] = "/final-card.html",
            [GameType.Yaniv] = "/yaniv.html",
            [GameType.Hearts] = "/hearts.html",
            [GameType.Spades] = "/spades.html",
            [GameType.Dominoes] = "/dominoes.html",
            [GameType.TileRummy] = "/tile-rummy.html",
            [GameType.ClassicRummy] = "/classic-rummy.html",
            [GameType.Spit] = "/spit.html",
            [GameType.WolfAndSheep] = "/wolf-and-sheep.html",
            [GameType.Mancala] = "/mancala.html",
            [GameType.NineMensMorris] = "/nine-mens-morris.html",
            [GameType.Canasta] = "/canasta.html",
            [GameType.Speed] = "/speed.html",
        };

        Assert.Equal(Enum.GetValues<GameType>().Order(), pages.Keys.Order());
        foreach (var (type, page) in pages)
        {
            Assert.Equal(type, (await store.CreateAsync(type)).Type);
            Assert.Equal(page, GameSessionStore.PageFor(type));
        }
    }

    [Theory]
    [InlineData("/tile-rummy.html", "", false, "/rummy.html", null)]
    [InlineData("/classic-rummy.html", "?session=ABC123", false, "/rummy.html", null)]
    [InlineData("/rummy.html", "?session=ABC123&display=tv", true, "/rummy.html", "/tile-rummy.html?session=ABC123&display=tv")]
    [InlineData("/hearts.html", "", false, "/hearts.html", null)]
    public void Tile_Rummy_and_Classic_Rummy_share_one_page_at_their_own_addresses(
        string path, string query, bool answered, string served, string? redirect)
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Path = path;
        context.Request.QueryString = new(query);

        Assert.Equal(answered, SharedPages.Route(context));
        Assert.Equal(served, context.Request.Path.Value);
        Assert.Equal(redirect, redirect is null ? null : context.Response.Headers.Location.ToString());
        Assert.Equal(answered ? 302 : 200, context.Response.StatusCode);
    }

    [Fact]
    public async Task Finds_games_regardless_of_case_and_returns_null_for_unknown_ones()
    {
        var store = new GameSessionStore(new MemoryRepository());
        var session = await store.CreateAsync(GameType.TicTacToe);

        Assert.Same(session, await store.GetAsync(session.Id.ToLowerInvariant()));
        Assert.Null(await store.GetAsync("NOPE00"));
    }

    [Fact]
    public async Task A_session_removed_from_memory_is_loaded_again_when_opened_with_its_seats_away()
    {
        var repository = new MemoryRepository();
        var clock = new Clock();
        var store = new GameSessionStore(repository, clock);
        var session = await store.CreateAsync(GameType.TicTacToe);
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", Bob, "conn-b", 1, out _);
        session.TryNewGame("user:alice", 0, out _);
        ((ITicTacToeSession)session).TryMove("user:alice", 0, 4, out _);

        await store.UnloadAsync(session);
        Assert.DoesNotContain(session, store.All);
        clock.Now += TimeSpan.FromHours(2);

        var loaded = Assert.IsType<TicTacToeSession>(await store.GetAsync(session.Id.ToLowerInvariant()));
        Assert.NotSame(session, loaded);
        Assert.Same(loaded, await store.GetAsync(session.Id));
        var state = loaded.GetPublicState();
        Assert.Equal([1], state.WaitingSeats);
        Assert.All(state.Seats, s => Assert.Equal(SeatStatus.Away, s!.Status));
        Assert.Equal(session.GetPublicState().Seats.Select(s => s!.PlayerId), state.Seats.Select(s => s!.PlayerId));

        loaded.Enter("user:alice", Alice, "conn-a2");
        loaded.Enter("user:bob", Bob, "conn-b2");
        Assert.Empty(loaded.GetPublicState().WaitingSeats);
        Assert.True(loaded.TryMove("user:bob", 1, 0, out var error), error);
    }

    [Fact]
    public async Task Nine_mens_morris_keeps_repetition_history_when_restored()
    {
        int[][] mills =
        [
            [0, 1, 2], [2, 3, 4], [4, 5, 6], [6, 7, 0],
            [8, 9, 10], [10, 11, 12], [12, 13, 14], [14, 15, 8],
            [16, 17, 18], [18, 19, 20], [20, 21, 22], [22, 23, 16],
            [1, 9, 17], [3, 11, 19], [5, 13, 21], [7, 15, 23],
        ];
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var session = Assert.IsType<NineMensMorrisSession>(await store.CreateAsync(GameType.NineMensMorris));
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", Bob, "conn-b", 1, out _);
        Assert.True(session.TryNewGame("user:alice", 0, out var error), error);

        var board = new MorrisPiece[24];
        foreach (var (seat, point) in new[] { (0, 1), (1, 9) })
        {
            Assert.True(session.TryPlace(seat == 0 ? "user:alice" : "user:bob", seat, point, out error), error);
            board[point] = seat == 0 ? MorrisPiece.PlayerOne : MorrisPiece.PlayerTwo;
        }

        for (var turn = 0; turn < 16; turn++)
        {
            var seat = turn % 2;
            var piece = seat == 0 ? MorrisPiece.PlayerOne : MorrisPiece.PlayerTwo;
            var forbidden = seat == 0 ? new[] { 0, 2, 6, 7, 8 } : new[] { 0, 8, 10, 14, 15 };
            var point = Enumerable.Range(0, 24).First(candidate =>
                !forbidden.Contains(candidate)
                && board[candidate] == MorrisPiece.None
                && !mills.Any(mill => mill.Contains(candidate)
                    && mill.All(position => position == candidate || board[position] == piece)));
            Assert.True(session.TryPlace(seat == 0 ? "user:alice" : "user:bob", seat, point, out error), error);
            board[point] = piece;
        }

        Assert.True(session.TryMove("user:alice", 0, 1, 0, out error), error);
        Assert.True(session.TryMove("user:bob", 1, 9, 8, out error), error);
        Assert.True(session.TryMove("user:alice", 0, 0, 1, out error), error);
        Assert.True(session.TryMove("user:bob", 1, 8, 9, out error), error);
        await store.UnloadAsync(session);

        var restored = Assert.IsType<NineMensMorrisSession>(await store.GetAsync(session.Id));
        restored.Enter("user:alice", Alice, "conn-a2");
        restored.Enter("user:bob", Bob, "conn-b2");
        Assert.True(restored.TryMove("user:alice", 0, 1, 0, out error), error);
        Assert.True(restored.TryMove("user:bob", 1, 9, 8, out error), error);
        Assert.True(restored.TryMove("user:alice", 0, 0, 1, out error), error);
        Assert.True(restored.TryMove("user:bob", 1, 8, 9, out error), error);

        Assert.True(Assert.IsType<NineMensMorrisState>(restored.GetPublicState().Game).IsDraw);
    }

    [Fact]
    public async Task A_session_whose_game_never_started_is_deleted_when_removed_from_memory_even_with_seats_taken()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var session = await store.CreateAsync(GameType.TicTacToe);
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);

        await store.UnloadAsync(session);

        Assert.False(await repository.ExistsAsync(session.Id));
        Assert.Null(await store.GetAsync(session.Id));
    }

    [Fact]
    public async Task A_public_game_with_nobody_seated_is_deleted_even_after_it_started()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var session = await store.CreateAsync(GameType.TicTacToe, s =>
        {
            s.MakePublic();
            s.TryTakeNextSeat("user:alice", Alice, "conn-a", out _);
        });
        session.TryTakeNextSeat("user:bob", Bob, "conn-b", out _);
        Assert.True(session.HasStarted);
        session.LeaveAllSeats("user:alice");
        session.LeaveAllSeats("user:bob");

        await store.UnloadAsync(session);

        Assert.False(await repository.ExistsAsync(session.Id));
    }

    [Fact]
    public async Task Remembers_when_each_session_last_changed()
    {
        var clock = new Clock();
        var store = new GameSessionStore(new MemoryRepository(), clock);
        var session = await store.CreateAsync(GameType.TicTacToe);
        Assert.Equal(clock.Now, store.LastActivity(session));

        clock.Now += TimeSpan.FromMinutes(3);
        await store.SaveAsync(session);
        Assert.Equal(clock.Now, store.LastActivity(session));
    }

    [Fact]
    public async Task A_session_saved_by_another_version_is_not_loaded()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var session = await store.CreateAsync(GameType.TicTacToe);
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", Bob, "conn-b", 1, out _);
        session.TryNewGame("user:alice", 0, out _);
        await store.UnloadAsync(session);

        var saved = (await repository.FindAsync(session.Id))!;
        saved.Version = "OLD";
        await repository.SaveAsync(saved);

        Assert.Null(await new GameSessionStore(repository).GetAsync(session.Id));
    }

    [Fact]
    public async Task The_cleanup_deletes_sessions_with_no_activity_for_6_hours_but_never_one_in_memory()
    {
        var repository = new MemoryRepository();
        var clock = new Clock();
        var store = new GameSessionStore(repository, clock);
        var old = await Started(store);
        await store.UnloadAsync(old);
        var open = await Started(store);
        clock.Now += TimeSpan.FromHours(4);
        var recent = await Started(store);
        await store.UnloadAsync(recent);
        clock.Now += TimeSpan.FromHours(3);

        await new ExpiredSessionCleanup(repository, store, clock, NullLogger<ExpiredSessionCleanup>.Instance).CleanUpAsync();

        Assert.False(await repository.ExistsAsync(old.Id));
        Assert.True(await repository.ExistsAsync(open.Id));
        Assert.True(await repository.ExistsAsync(recent.Id));
    }

    [Fact]
    public async Task Removing_an_unchanged_session_from_memory_does_not_count_as_activity()
    {
        var repository = new MemoryRepository();
        var clock = new Clock();
        var store = new GameSessionStore(repository, clock);
        var session = await Started(store);
        await store.SaveAsync(session);
        var savedAt = clock.Now;
        clock.Now += TimeSpan.FromHours(1);
        await store.UnloadAsync(session);
        Assert.Equal(savedAt, (await repository.FindAsync(session.Id))!.UpdatedAt);

        clock.Now += TimeSpan.FromHours(1);
        await store.UnloadAsync((await store.GetAsync(session.Id))!);
        Assert.Equal(savedAt, (await repository.FindAsync(session.Id))!.UpdatedAt);

        var reopened = (await store.GetAsync(session.Id))!;
        reopened.Enter("user:alice", Alice, "conn-a2");
        await store.UnloadAsync(reopened);
        Assert.Equal(clock.Now, (await repository.FindAsync(session.Id))!.UpdatedAt);
    }

    [Fact]
    public async Task Each_game_started_is_counted_once_on_its_day_in_utc()
    {
        var plays = new MemoryPlays();
        var clock = new Clock { Now = new DateTimeOffset(2026, 11, 4, 23, 30, 0, TimeSpan.FromHours(-2)) };
        var store = new GameSessionStore(new MemoryRepository(), clock, null, plays);
        var session = await Started(store);
        await store.SaveAsync(session);
        await store.SaveAsync(session);
        Assert.Equal([(new DateOnly(2026, 11, 5), "TicTacToe", 1)], plays.Counts);

        Assert.True(session.TryEndGame("user:alice", out var error), error);
        Assert.True(session.TryNewGame("user:bob", 1, out error), error);
        await store.SaveAsync(session);
        Assert.Equal(2, plays.Counts.Sum(c => c.Count));
    }

    [Fact]
    public async Task Games_of_a_session_loaded_again_are_not_counted_twice_and_a_lobby_counts_nothing()
    {
        var plays = new MemoryPlays();
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository, new Clock(), null, plays);
        var session = await Started(store);
        await store.UnloadAsync(session);
        Assert.Equal(1, plays.Counts.Sum(c => c.Count));

        var loaded = (await store.GetAsync(session.Id))!;
        loaded.Enter("user:alice", Alice, "conn-a2");
        await store.SaveAsync(loaded);
        await store.CreateAsync(GameType.Yaniv);

        Assert.Equal(1, plays.Counts.Sum(c => c.Count));
    }

    [Fact]
    public void The_report_has_every_day_and_game_with_zeros_and_each_games_total()
    {
        var today = new DateOnly(2026, 11, 10);
        GamePlay[] kept =
        [
            new() { Day = today, GameType = "Yaniv", Count = 3 },
            new() { Day = today.AddDays(-2), GameType = "Yaniv", Count = 2 },
            new() { Day = today.AddDays(-2), GameType = "PokerHeist", Count = 1 },
            new() { Day = today.AddDays(-3), GameType = "Yaniv", Count = 9 },
            new() { Day = today, GameType = "Chess", Count = 5 },
        ];

        var report = GamePlayStats.Report(kept, today, 3);

        Assert.Equal([today.AddDays(-2), today.AddDays(-1), today], report.Days);
        Assert.Equal(GamePlayStats.UsualOrder, report.Games.Select(g => g.GameType));
        var yaniv = report.Games.Single(g => g.GameType == GameType.Yaniv);
        Assert.Equal([2, 0, 3], yaniv.Counts);
        Assert.Equal(5, yaniv.Total);
        Assert.Equal(1, report.Games.Single(g => g.GameType == GameType.PokerHeist).Total);
        Assert.All(report.Games.Where(g => g.GameType is not (GameType.Yaniv or GameType.PokerHeist)), g => Assert.Equal([0, 0, 0], g.Counts));
        Assert.Equal(Enum.GetValues<GameType>().Order(), GamePlayStats.UsualOrder.Order());
    }

    [Fact]
    public async Task Each_game_started_counts_for_each_saved_user_seated_in_it_but_not_for_guests()
    {
        var plays = new MemoryPlays();
        var clock = new Clock();
        var store = new GameSessionStore(new MemoryRepository(), clock, null, plays);
        var session = await store.CreateAsync(GameType.TicTacToe);
        session.TryTakeSeat($"user:{AliceId}", Alice, "conn-a", 0, out _);
        session.TryTakeSeat("user:guest:bob", Bob, "conn-b", 1, out _);
        await store.SaveAsync(session);
        Assert.Empty(plays.UserPlays);

        session.TryNewGame($"user:{AliceId}", 0, out _);
        await store.SaveAsync(session);
        await store.SaveAsync(session);
        Assert.Equal([(AliceId, "TicTacToe", 1, clock.Now)], plays.UserPlays);

        clock.Now += TimeSpan.FromHours(1);
        Assert.True(session.TryEndGame($"user:{AliceId}", out var error), error);
        Assert.True(session.TryNewGame($"user:{AliceId}", 1, out error), error);
        await store.SaveAsync(session);
        Assert.Equal([(AliceId, "TicTacToe", 1, clock.Now - TimeSpan.FromHours(1)), (AliceId, "TicTacToe", 1, clock.Now)], plays.UserPlays);
    }

    [Fact]
    public void Only_saved_users_keys_give_their_ids()
    {
        Assert.Equal([AliceId, BobId], GameSessionStore.SavedUserIds([$"user:{AliceId}", "user:guest:abc", "connection:x", $"user:{BobId}", $"user:{AliceId}"]));
        Assert.Empty(GameSessionStore.SavedUserIds([]));
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 0.6931)]
    [InlineData(3, 0, 1.3863)]
    [InlineData(3, 30, 0.6931)]
    [InlineData(20, 60, 0.7611)]
    [InlineData(20, -5, 3.0445)]
    public void A_games_score_grows_slowly_with_plays_and_halves_every_30_days(int plays, double daysAgo, double expected)
    {
        var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(expected, GameRanking.Score(plays, now - TimeSpan.FromDays(daysAgo), now), 4);
    }

    [Fact]
    public void Liked_games_come_first_then_by_score_then_by_sort_priority()
    {
        var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
        var priorities = GamePlayStats.UsualOrder.Select((type, index) => (type, index)).ToDictionary(g => g.type, g => 100 - g.index);
        priorities.Remove(GameType.Spit);
        UserGamePlay[] played =
        [
            new() { GameType = "Yaniv", PlayCount = 3, LastPlayedAt = now.AddDays(-1) },
            new() { GameType = "Hearts", PlayCount = 20, LastPlayedAt = now.AddDays(-7) },
            new() { GameType = "TileRummy", PlayCount = 1, LastPlayedAt = now },
            new() { GameType = "Chess", PlayCount = 50, LastPlayedAt = now },
        ];
        var scores = GameRanking.Scores(played, now);

        var order = GameRanking.Order(priorities, new HashSet<GameType> { GameType.TileRummy, GameType.Backgammon }, scores);

        Assert.Equal([GameType.TileRummy, GameType.Backgammon, GameType.Hearts, GameType.Yaniv], order.Take(4));
        Assert.Equal(priorities.OrderBy(p => p.Value).First().Key, order[4]);
        Assert.Equal(GameType.Spit, order[^1]);
        Assert.Equal(GamePlayStats.UsualOrder.Order(), order.Order());
        Assert.Equal([.. priorities.OrderBy(p => p.Value).Select(p => p.Key), GameType.Spit],
            GameRanking.Order(priorities, new HashSet<GameType>(), new Dictionary<GameType, double>()));
    }

    [Fact]
    public void The_games_table_keeps_only_existing_games()
    {
        var catalog = GameCatalog.Parse(
        [
            new Game { GameType = "Spades", SortPriority = 70, IsPremium = true },
            new Game { GameType = "Yaniv", SortPriority = 50 },
            new Game { GameType = "Chess", SortPriority = 1, IsPremium = true },
            new Game { GameType = "spades", SortPriority = 2, IsPremium = true },
            new Game { GameType = "2", SortPriority = 3 },
        ],
        [
            new GameKeyword { GameType = "Spades", Keyword = "tiles" },
            new GameKeyword { GameType = "Spades", Keyword = " cards " },
            new GameKeyword { GameType = "Spades", Keyword = " " },
            new GameKeyword { GameType = "Chess", Keyword = "boards" },
        ]);

        Assert.Equal(new Dictionary<GameType, int> { [GameType.Spades] = 70, [GameType.Yaniv] = 50 }, catalog.SortPriorities);
        Assert.Equal([GameType.Spades], catalog.Premium.Order());
        Assert.Equal([GameType.Spades], catalog.Keywords.Keys);
        Assert.Equal(["cards", "tiles"], catalog.Keywords[GameType.Spades]);
    }

    [Fact]
    public async Task Each_game_played_to_its_end_is_counted_once_and_a_game_ended_early_is_not()
    {
        var activity = new MemoryActivity();
        var clock = new Clock();
        var store = new GameSessionStore(new MemoryRepository(), clock, null, null, new ActivityCounter(activity, clock));
        var session = await StartedFiveDice(store);
        await store.SaveAsync(session);
        Assert.Empty(activity.Counts);

        PlayToTheEnd(session);
        await store.SaveAsync(session);
        await store.SaveAsync(session);
        Assert.Equal([(new DateOnly(2026, 11, 4), "FinishGame", "FiveDice", "", 1)], activity.Counts);

        Assert.True(session.TryNewGame("user:alice", 1, out var error), error);
        Assert.True(session.TryEndGame("user:alice", out error), error);
        await store.SaveAsync(session);
        Assert.Equal(1, activity.Counts.Sum(c => c.Count));
    }

    [Fact]
    public async Task A_finished_game_loaded_again_is_not_counted_twice()
    {
        var activity = new MemoryActivity();
        var clock = new Clock();
        var store = new GameSessionStore(new MemoryRepository(), clock, null, null, new ActivityCounter(activity, clock));
        var session = await StartedFiveDice(store);
        PlayToTheEnd(session);
        await store.UnloadAsync(session);
        Assert.Equal(1, activity.Counts.Sum(c => c.Count));

        var loaded = (await store.GetAsync(session.Id))!;
        loaded.Enter("user:alice", Alice, "conn-a2");
        await store.SaveAsync(loaded);

        Assert.Equal(1, activity.Counts.Sum(c => c.Count));
    }

    [Fact]
    public async Task Activity_is_counted_on_its_day_in_utc_and_an_error_does_not_stop_what_is_counted()
    {
        var activity = new MemoryActivity();
        var counter = new ActivityCounter(activity, new Clock { Now = new DateTimeOffset(2026, 11, 4, 23, 30, 0, TimeSpan.FromHours(-2)) });

        await counter.CountAsync(ActivityEvent.CreateGame, GameType.Yaniv, ActivityCounter.Private);
        await counter.CountAsync(ActivityEvent.CreateGame, GameType.Yaniv, ActivityCounter.Private);
        await counter.CountAsync(ActivityEvent.Visit);

        var day = new DateOnly(2026, 11, 5);
        Assert.Equal([(day, "CreateGame", "Yaniv", "Private", 2), (day, "Visit", "", "", 1)], activity.Counts);
        activity.Fail = true;
        await counter.CountAsync(ActivityEvent.Visit);
    }

    [Fact]
    public void A_first_visit_of_the_day_counts_the_visit_its_source_language_and_return_and_a_game_page_counts_once_a_day()
    {
        (ActivityEvent, GameType?, string)[] first =
        [
            (ActivityEvent.Visit, GameType.Yaniv, ""),
            (ActivityEvent.VisitSource, null, "facebook.com"),
            (ActivityEvent.VisitLanguage, null, "he-IL"),
            (ActivityEvent.VisitReturn, null, VisitRules.After7Days),
            (ActivityEvent.OpenGame, GameType.Yaniv, ""),
        ];
        Assert.Equal(first, VisitRules.Counts(new VisitReport(GameType.Yaniv, true, "WWW.Facebook.com", "he-IL", 9)));

        (ActivityEvent, GameType?, string)[] later = [(ActivityEvent.OpenGame, GameType.Backgammon, "")];
        Assert.Equal(later, VisitRules.Counts(new VisitReport(GameType.Backgammon, false, "ignored", "en", 1)));
        Assert.Empty(VisitRules.Counts(new VisitReport(null, false, null, null, null)));
        Assert.Empty(VisitRules.Counts(new VisitReport((GameType)99, false, null, null, null)));
    }

    [Theory]
    [InlineData(null, "direct")]
    [InlineData(" ", "direct")]
    [InlineData(" Newsletter ", "newsletter")]
    [InlineData("www.google.com", "google.com")]
    [InlineData("spring_sale-2026", "spring_sale-2026")]
    [InlineData("<script>", "other")]
    [InlineData("a b", "other")]
    [InlineData("-leading-dash", "other")]
    public void Sources_are_plain_lower_case_names(string? source, string expected) =>
        Assert.Equal(expected, VisitRules.Source(source));

    [Fact]
    public void Sources_longer_than_50_characters_are_other()
    {
        Assert.Equal(new string('a', 50), VisitRules.Source(new string('a', 50)));
        Assert.Equal(VisitRules.Other, VisitRules.Source(new string('a', 51)));
    }

    [Theory]
    [InlineData("en-US", "en-US")]
    [InlineData("he", "he")]
    [InlineData("zh-Hant-TW", "zh-TW")]
    [InlineData("PT_br", "pt-BR")]
    [InlineData("es-419", "es")]
    [InlineData("", "other")]
    [InlineData(null, "other")]
    [InlineData("english", "other")]
    [InlineData("e1-US", "other")]
    public void Languages_are_a_language_and_its_region(string? tag, string expected) =>
        Assert.Equal(expected, VisitRules.Language(tag));

    [Theory]
    [InlineData(null, VisitRules.New)]
    [InlineData(-3, VisitRules.New)]
    [InlineData(1, VisitRules.Within7Days)]
    [InlineData(6, VisitRules.Within7Days)]
    [InlineData(7, VisitRules.After7Days)]
    [InlineData(400, VisitRules.After7Days)]
    public void Visits_are_new_back_within_7_days_or_back_after_7_days_or_more(int? days, string expected) =>
        Assert.Equal(expected, VisitRules.ReturnBucket(days));

    [Fact]
    public void The_activity_report_has_the_visits_per_day_each_games_activity_and_the_visits_by_return_source_and_language()
    {
        var today = new DateOnly(2026, 11, 10);
        static ActivityCount C(DateOnly day, ActivityEvent activity, string game, string detail, int count) =>
            new() { Day = day, Event = activity.ToString(), GameType = game, Detail = detail, Count = count };
        ActivityCount[] kept =
        [
            C(today, ActivityEvent.Visit, "", "", 4),
            C(today.AddDays(-1), ActivityEvent.Visit, "Yaniv", "", 2),
            C(today.AddDays(-5), ActivityEvent.Visit, "", "", 9),
            C(today, ActivityEvent.VisitSource, "", "direct", 3),
            C(today, ActivityEvent.VisitSource, "", "facebook.com", 1),
            C(today.AddDays(-1), ActivityEvent.VisitSource, "", "facebook.com", 2),
            C(today.AddDays(-5), ActivityEvent.VisitSource, "", "old.example", 9),
            C(today, ActivityEvent.VisitLanguage, "", "he-IL", 4),
            C(today, ActivityEvent.VisitReturn, "", VisitRules.New, 3),
            C(today, ActivityEvent.VisitReturn, "", VisitRules.After7Days, 1),
            C(today, ActivityEvent.OpenGame, "Yaniv", "", 5),
            C(today, ActivityEvent.CreateGame, "Yaniv", ActivityCounter.Public, 1),
            C(today, ActivityEvent.CreateGame, "Yaniv", ActivityCounter.Private, 2),
            C(today, ActivityEvent.JoinGame, "Yaniv", ActivityCounter.Public, 1),
            C(today, ActivityEvent.JoinGame, "Yaniv", ActivityCounter.Private, 3),
            C(today, ActivityEvent.FinishGame, "Yaniv", "", 2),
            C(today, ActivityEvent.OpenInvite, "Yaniv", "", 4),
            C(today, ActivityEvent.OpenGame, "Chess", "", 7),
            C(today, ActivityEvent.SignUpCard, "", VisitRules.Shown, 6),
            C(today.AddDays(-1), ActivityEvent.SignUpCard, "", VisitRules.Shown, 4),
            C(today, ActivityEvent.SignUpCard, "", VisitRules.Tapped, 2),
            C(today, ActivityEvent.SignUpCard, "", "Unknown", 5),
            C(today.AddDays(-5), ActivityEvent.SignUpCard, "", VisitRules.SignedUp, 9),
        ];
        GamePlay[] plays =
        [
            new() { Day = today, GameType = "Yaniv", Count = 3 },
            new() { Day = today.AddDays(-5), GameType = "Yaniv", Count = 8 },
        ];

        var report = ActivityStats.Report(kept, plays, today, 3);

        Assert.Equal([today.AddDays(-2), today.AddDays(-1), today], report.Days);
        Assert.Equal([0, 2, 4], report.Visits);
        Assert.Equal(GamePlayStats.UsualOrder, report.Games.Select(g => g.GameType));
        Assert.Equal(new ActivityGameRow(GameType.Yaniv, 5, 3, 4, 3, 2, 4, 3), report.Games.Single(g => g.GameType == GameType.Yaniv));
        Assert.Equal(new ActivityGameRow(GameType.FiveDice, 0, 0, 0, 0, 0, 0, 0), report.Games.Single(g => g.GameType == GameType.FiveDice));
        Assert.Equal([new NamedCount("New", 3), new NamedCount("Within7Days", 0), new NamedCount("After7Days", 1)], report.Returning);
        Assert.Equal([new NamedCount("direct", 3), new NamedCount("facebook.com", 3)], report.Sources);
        Assert.Equal([new NamedCount("he-IL", 4)], report.Languages);
        Assert.Equal([new NamedCount("Shown", 10), new NamedCount("Tapped", 2), new NamedCount("SignedUp", 0)], report.SignUpCard);
    }

    [Fact]
    public async Task A_saved_game_is_kept_until_90_days_without_activity_then_deleted_with_its_place_in_saved_games()
    {
        var repository = new MemoryRepository();
        var clock = new Clock();
        var store = new GameSessionStore(repository, clock);
        var games = new SavedGameService(repository, store, clock);
        var saved = await Started(store);
        var other = await Started(store);
        Assert.Null(await games.SaveAsync(AliceId, saved));
        await store.UnloadAsync(saved);
        await store.UnloadAsync(other);
        var cleanup = new ExpiredSessionCleanup(repository, store, clock, NullLogger<ExpiredSessionCleanup>.Instance);

        clock.Now += TimeSpan.FromDays(89);
        await cleanup.CleanUpAsync();
        Assert.True(await repository.ExistsAsync(saved.Id));
        Assert.False(await repository.ExistsAsync(other.Id));

        clock.Now += TimeSpan.FromDays(1.5);
        await cleanup.CleanUpAsync();
        Assert.False(await repository.ExistsAsync(saved.Id));
        Assert.Empty((await games.GetAsync(AliceId)).Games);
    }

    [Fact]
    public async Task Saved_games_are_listed_without_the_names_an_admin_removed()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository, new Clock());
        var games = new SavedGameService(repository, store, new Clock());
        var saved = await Started(store);
        Assert.Null(await games.SaveAsync(AliceId, saved));
        await store.UnloadAsync(saved);

        var listed = await games.GetAsync(AliceId, clean: session => session.ResetProfile("user:bob", new PlayerProfile("Player", "🦊")));

        Assert.Equal(["Alice", "Player"], Assert.Single(listed.Games).Players);
    }

    [Fact]
    public async Task A_game_removed_from_saved_games_is_deleted_as_usual()
    {
        var repository = new MemoryRepository();
        var clock = new Clock();
        var store = new GameSessionStore(repository, clock);
        var games = new SavedGameService(repository, store, clock);
        var session = await Started(store);
        await games.SaveAsync(AliceId, session);
        await games.SaveAsync(BobId, session);
        await store.UnloadAsync(session);
        clock.Now += TimeSpan.FromHours(7);
        var cleanup = new ExpiredSessionCleanup(repository, store, clock, NullLogger<ExpiredSessionCleanup>.Instance);

        await games.RemoveAsync(AliceId, session.Id.ToLowerInvariant());
        await cleanup.CleanUpAsync();
        Assert.True(await repository.ExistsAsync(session.Id));

        await games.RemoveAsync(BobId, session.Id);
        await cleanup.CleanUpAsync();
        Assert.False(await repository.ExistsAsync(session.Id));
    }

    [Fact]
    public async Task A_saved_lobby_is_kept_with_its_latest_state_when_removed_from_memory()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var games = new SavedGameService(repository, store, new Clock());
        var session = await store.CreateAsync(GameType.TicTacToe);
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);
        Assert.Null(await games.SaveAsync(AliceId, session));
        session.TryTakeSeat("user:bob", Bob, "conn-b", 1, out _);
        var unsaved = await store.CreateAsync(GameType.TicTacToe);

        await store.UnloadAsync(session);
        await store.UnloadAsync(unsaved);

        Assert.False(await repository.ExistsAsync(unsaved.Id));
        var reloaded = (await store.GetAsync(session.Id))!;
        Assert.True(reloaded.IsSeated("user:bob"));
    }

    [Fact]
    public async Task Only_private_games_can_be_saved_up_to_the_limit_and_saving_one_again_changes_nothing()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var games = new SavedGameService(repository, store, new Clock());
        var publicGame = await store.CreateAsync(GameType.TicTacToe, s => s.MakePublic());
        var first = await Started(store);
        var second = await store.CreateAsync(GameType.FiveDice);

        Assert.Equal("Only private games can be saved", await games.SaveAsync(AliceId, publicGame));
        Assert.Null(await games.SaveAsync(AliceId, first));
        Assert.Null(await games.SaveAsync(AliceId, second));
        Assert.Null(await games.SaveAsync(AliceId, first));
        Assert.Equal(SavedGameService.LimitReached, await games.SaveAsync(AliceId, await Started(store)));
        Assert.Null(await games.SaveAsync(BobId, first));

        var saved = await games.GetAsync(AliceId);
        Assert.Equal(User.DefaultSavedGameLimit, saved.Limit);
        Assert.Equal(User.DefaultSavedGameLimit, saved.Games.Count);
    }

    [Fact]
    public async Task Each_user_saves_up_to_their_own_limit()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var games = new SavedGameService(repository, store, new Clock());
        repository.Limits[AliceId] = 1;
        repository.Limits[BobId] = 3;
        var sessions = new[] { await Started(store), await Started(store), await Started(store) };

        Assert.Null(await games.SaveAsync(AliceId, sessions[0]));
        Assert.Equal(SavedGameService.LimitReached, await games.SaveAsync(AliceId, sessions[1]));
        foreach (var session in sessions)
        {
            Assert.Null(await games.SaveAsync(BobId, session));
        }

        Assert.Equal(1, (await games.GetAsync(AliceId)).Limit);
        Assert.Equal(3, (await games.GetAsync(BobId)).Games.Count);
    }

    [Fact]
    public async Task Replacing_a_saved_game_keeps_the_limit_and_does_not_remove_an_unselected_game()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var games = new SavedGameService(repository, store, new Clock());
        var replaced = await Started(store);
        var kept = await Started(store);
        var current = await Started(store);
        await games.SaveAsync(AliceId, replaced);
        await games.SaveAsync(AliceId, kept);

        Assert.Null(await games.ReplaceAsync(AliceId, current, replaced.Id.ToLowerInvariant()));

        var saved = await games.GetAsync(AliceId);
        Assert.Equal(User.DefaultSavedGameLimit, saved.Games.Count);
        Assert.Contains(saved.Games, game => game.SessionId == kept.Id);
        Assert.Contains(saved.Games, game => game.SessionId == current.Id);
        Assert.DoesNotContain(saved.Games, game => game.SessionId == replaced.Id);
        Assert.Equal("The selected game could not be replaced", await games.ReplaceAsync(AliceId, await Started(store), replaced.Id));
    }

    [Fact]
    public async Task Saved_games_show_their_players_and_state_without_loading_them_or_counting_as_activity()
    {
        var repository = new MemoryRepository();
        var clock = new Clock();
        var store = new GameSessionStore(repository, clock);
        var games = new SavedGameService(repository, store, clock);
        var session = await Started(store);
        await games.SaveAsync(AliceId, session);
        await store.UnloadAsync(session);
        var lastActivity = (await repository.FindAsync(session.Id))!.UpdatedAt;
        clock.Now += TimeSpan.FromDays(70);

        var game = Assert.Single((await games.GetAsync(AliceId)).Games);

        Assert.Equal(new SavedGameInfo(session.Id, GameType.TicTacToe, true, SessionPhase.Playing, game.Players, 20), game);
        Assert.Equal(["Alice", "Bob"], game.Players);
        Assert.Empty(store.All);
        Assert.Equal(lastActivity, (await repository.FindAsync(session.Id))!.UpdatedAt);
    }

    [Fact]
    public async Task A_saved_game_that_can_no_longer_be_opened_is_listed_but_does_not_count_toward_the_limit()
    {
        var repository = new MemoryRepository();
        var store = new GameSessionStore(repository);
        var games = new SavedGameService(repository, store, new Clock());
        var old = await Started(store);
        await games.SaveAsync(AliceId, old);
        await games.SaveAsync(AliceId, await Started(store));
        await store.UnloadAsync(old);
        var saved = (await repository.FindAsync(old.Id))!;
        saved.Version = "OLD";
        await repository.SaveAsync(saved);

        Assert.Null(await games.SaveAsync(AliceId, await Started(store)));

        var listed = (await games.GetAsync(AliceId)).Games.Single(g => g.SessionId == old.Id);
        Assert.False(listed.CanOpen);
        Assert.Equal(GameType.TicTacToe, listed.GameType);
        Assert.Null(listed.Phase);
    }

    [Theory]
    [InlineData(59, null)]
    [InlineData(60, 30)]
    [InlineData(80.2, 10)]
    [InlineData(89.9, 1)]
    [InlineData(91, 1)]
    public void The_days_left_are_told_in_the_last_30_days(double daysSinceActivity, int? expected)
    {
        var last = new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(expected, SavedGameService.DaysLeft(last, last + TimeSpan.FromDays(daysSinceActivity)));
    }

    private static readonly Guid AliceId = Guid.NewGuid();
    private static readonly Guid BobId = Guid.NewGuid();

    // A FiveDice session with Alice alone seated and a game started.
    private static async Task<FiveDiceSession> StartedFiveDice(GameSessionStore store)
    {
        var session = (FiveDiceSession)await store.CreateAsync(GameType.FiveDice);
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);
        session.TryNewGame("user:alice", 0, out _);
        return session;
    }

    // Alice scores every category, which ends the game.
    private static void PlayToTheEnd(FiveDiceSession session)
    {
        foreach (var category in Enum.GetValues<FiveDiceCategory>())
        {
            Assert.True(session.TryRoll("user:alice", 0, out var error), error);
            Assert.True(session.TryScore("user:alice", 0, category, out error), error);
        }

        Assert.True(session.HasFinishedGame);
    }

    // A tic-tac-toe session with Alice and Bob seated and a game started.
    private static async Task<IGameSession> Started(GameSessionStore store)
    {
        var session = await store.CreateAsync(GameType.TicTacToe);
        session.TryTakeSeat("user:alice", Alice, "conn-a", 0, out _);
        session.TryTakeSeat("user:bob", Bob, "conn-b", 1, out _);
        session.TryNewGame("user:alice", 0, out _);
        return session;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }

    // The games-played counts, in memory; each saved user's plays as added.
    private sealed class MemoryPlays : IGamePlayRepository
    {
        public List<(DateOnly Day, string GameType, int Count)> Counts { get; } = [];

        public List<(Guid UserId, string GameType, int Count, DateTimeOffset At)> UserPlays { get; } = [];

        public Task AddUserPlaysAsync(GameType type, IReadOnlyCollection<Guid> userIds, int count, DateTimeOffset at)
        {
            UserPlays.AddRange(userIds.Select(id => (id, type.ToString(), count, at)));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<UserGamePlay>> GetUserPlaysAsync(Guid userId) =>
            Task.FromResult<IReadOnlyList<UserGamePlay>>([.. UserPlays.Where(p => p.UserId == userId).GroupBy(p => p.GameType)
                .Select(g => new UserGamePlay { UserId = userId, GameType = g.Key, PlayCount = g.Sum(p => p.Count), LastPlayedAt = g.Max(p => p.At) })]);

        public Task AddAsync(GameType type, DateOnly day, int count)
        {
            var index = Counts.FindIndex(c => c.Day == day && c.GameType == type.ToString());
            if (index < 0)
            {
                Counts.Add((day, type.ToString(), count));
            }
            else
            {
                Counts[index] = (day, type.ToString(), Counts[index].Count + count);
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<GamePlay>> GetAsync(DateOnly from, DateOnly to) =>
            Task.FromResult<IReadOnlyList<GamePlay>>([.. Counts.Where(c => c.Day >= from && c.Day <= to)
                .Select(c => new GamePlay { Day = c.Day, GameType = c.GameType, Count = c.Count })]);
    }

    // The activity counts, in memory; adding fails while Fail is set.
    private sealed class MemoryActivity : IActivityRepository
    {
        public List<(DateOnly Day, string Event, string GameType, string Detail, int Count)> Counts { get; } = [];

        public bool Fail { get; set; }

        public Task AddAsync(DateOnly day, ActivityEvent activity, string gameType, string detail, int count)
        {
            if (Fail)
            {
                throw new InvalidOperationException("The database cannot be reached.");
            }

            var index = Counts.FindIndex(c => c.Day == day && c.Event == activity.ToString() && c.GameType == gameType && c.Detail == detail);
            if (index < 0)
            {
                Counts.Add((day, activity.ToString(), gameType, detail, count));
            }
            else
            {
                Counts[index] = Counts[index] with { Count = Counts[index].Count + count };
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ActivityCount>> GetAsync(DateOnly from, DateOnly to) =>
            Task.FromResult<IReadOnlyList<ActivityCount>>([.. Counts.Where(c => c.Day >= from && c.Day <= to)
                .Select(c => new ActivityCount { Day = c.Day, Event = c.Event, GameType = c.GameType, Detail = c.Detail, Count = c.Count })]);
    }

    // The database, in memory, with the same rules for saved games: a session a user saved is not deleted until it has
    // had no activity since the saved cutoff. Users have the default saved games limit unless set in Limits.
    private sealed class MemoryRepository : ISessionRepository
    {
        private readonly Dictionary<string, SavedSession> _saved = [];
        private readonly List<SavedGame> _games = [];

        public Dictionary<Guid, int> Limits { get; } = [];

        public Task<SavedSession?> FindAsync(string id) => Task.FromResult(_saved.TryGetValue(id, out var s) ? Copy(s) : null);

        public Task<bool> ExistsAsync(string id) => Task.FromResult(_saved.ContainsKey(id));

        public Task SaveAsync(SavedSession session)
        {
            _saved[session.Id] = Copy(session);
            return Task.CompletedTask;
        }

        public Task<bool> DeleteAsync(string id)
        {
            if (_games.Any(g => g.SessionId == id))
            {
                return Task.FromResult(false);
            }

            _saved.Remove(id);
            return Task.FromResult(true);
        }

        public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, DateTimeOffset savedCutoff)
        {
            _games.RemoveAll(g => _saved[g.SessionId].UpdatedAt < savedCutoff);
            var old = _saved.Values.Where(s => s.UpdatedAt < cutoff && _games.All(g => g.SessionId != s.Id)).Select(s => s.Id).ToList();
            old.ForEach(id => _saved.Remove(id));
            return Task.FromResult(old.Count);
        }

        public Task<IReadOnlyList<SavedGameRow>> GetSavedGamesAsync(Guid userId) =>
            Task.FromResult<IReadOnlyList<SavedGameRow>>([.. _games
                .Where(g => g.UserId == userId)
                .Select(g => _saved[g.SessionId])
                .OrderByDescending(s => s.UpdatedAt)
                .Select(s => new SavedGameRow(s.Id, s.GameType, s.UpdatedAt))]);

        public Task<int> GetSavedGameLimitAsync(Guid userId) =>
            Task.FromResult(Limits.GetValueOrDefault(userId, User.DefaultSavedGameLimit));

        public Task<bool> AddSavedGameAsync(Guid userId, string id, DateTimeOffset savedAt)
        {
            if (_games.Any(g => g.UserId == userId && g.SessionId == id))
            {
                return Task.FromResult(true);
            }

            if (!_saved.ContainsKey(id))
            {
                return Task.FromResult(false);
            }

            _games.Add(new SavedGame { UserId = userId, SessionId = id, SavedAt = savedAt });
            return Task.FromResult(true);
        }

        public Task RemoveSavedGameAsync(Guid userId, string id)
        {
            _games.RemoveAll(g => g.UserId == userId && g.SessionId == id);
            return Task.CompletedTask;
        }

        public Task<bool> ReplaceSavedGameAsync(Guid userId, string replacedId, string id, DateTimeOffset savedAt)
        {
            if (_games.Any(g => g.UserId == userId && g.SessionId == id))
            {
                return Task.FromResult(true);
            }

            if (!_saved.ContainsKey(id) || !_games.Any(g => g.UserId == userId && g.SessionId == replacedId))
            {
                return Task.FromResult(false);
            }

            _games.RemoveAll(g => g.UserId == userId && g.SessionId == replacedId);
            _games.Add(new SavedGame { UserId = userId, SessionId = id, SavedAt = savedAt });
            return Task.FromResult(true);
        }

        private static SavedSession Copy(SavedSession s) =>
            new() { Id = s.Id, GameType = s.GameType, Version = s.Version, Data = s.Data, UpdatedAt = s.UpdatedAt };
    }
}
