using GamesLane.Server.Games;
using GamesLane.Server.Games.NineMensMorris;
using GamesLane.Server.Games.TicTacToe;
using GamesLane.Server.Games.WolfAndSheep;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

// Matches (the "Game end" option), the round banners (moments) and the results at the end of a game.
public class MatchTests
{
    private const string Alice = "user:alice";
    private const string Bob = "user:bob";

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    // Match

    [Fact]
    public void A_match_to_points_adds_the_points_each_game_scores_and_is_won_at_the_target()
    {
        var options = new Dictionary<string, string> { [MatchOptions.GameEnd] = "Points25" };
        Assert.True(MatchOptions.IsPoints(options));
        var match = MatchOptions.MatchFrom(options);
        Assert.Equal(25, match.Target);

        match.Record(0, 12);
        Assert.False(match.IsOver);
        Assert.True(match.TryNext(out var error), error);
        match.Record(1, 20);
        Assert.False(match.IsOver);
        Assert.True(match.TryNext(out error), error);
        match.Record(0, 13);
        Assert.True(match.IsOver);
        Assert.Equal(0, match.Winner);
        Assert.Equal([25, 20], match.Wins);
    }

    [Fact]
    public void A_match_to_points_ends_when_one_player_reaches_the_target_even_if_the_other_has_more()
    {
        var match = MatchOptions.MatchFrom(new Dictionary<string, string> { [MatchOptions.GameEnd] = "Points15" });
        match.Record(1, 20);
        Assert.True(match.IsOver);
        Assert.Equal(1, match.Winner);
        Assert.False(MatchOptions.IsPoints(new Dictionary<string, string> { [MatchOptions.GameEnd] = "3" }));
        Assert.False(MatchOptions.IsPoints(new Dictionary<string, string>()));
    }

    [Fact]
    public void A_match_is_won_by_the_first_player_to_reach_the_target_and_draws_do_not_count()
    {
        var match = new Match(3);

        foreach (var player in new int?[] { 0, null, 1, 0 })
        {
            match.Record(player);
            Assert.False(match.IsOver);
            Assert.True(match.TryNext(out var error), error);
        }

        match.Record(0);
        Assert.True(match.IsOver);
        Assert.Equal(0, match.Winner);
        Assert.Equal([3, 1], match.Wins);
        Assert.Equal(1, match.Draws);
        Assert.Equal(5, match.GameNumber);
        Assert.False(match.TryNext(out var over));
        Assert.Equal("The game is over", over);
    }

    [Fact]
    public void A_game_is_recorded_once_and_the_next_waits_until_it_is_decided()
    {
        var match = new Match(3);

        Assert.False(match.TryNext(out var error));
        Assert.Equal("This round is not finished yet", error);
        match.Record(1);
        match.Record(0);
        Assert.Equal([0, 1], match.Wins);
    }

    [Fact]
    public void One_game_ends_after_its_game_even_when_drawn_and_endless_never_ends()
    {
        var one = new Match(Match.OneGameTarget);
        one.Record(null);
        Assert.True(one.IsOver);
        Assert.Null(one.Winner);

        var endless = new Match(Match.EndlessTarget);
        for (var i = 0; i < 20; i++)
        {
            endless.Record(0);
            Assert.False(endless.IsOver);
            Assert.True(endless.TryNext(out var error), error);
        }
    }

    [Fact]
    public void The_game_end_option_reads_each_choice_and_defaults_to_one_game()
    {
        Assert.Equal(Match.OneGameTarget, MatchOptions.MatchFrom(new Dictionary<string, string>()).Target);
        Assert.Equal(5, MatchOptions.MatchFrom(new Dictionary<string, string> { [MatchOptions.GameEnd] = "5" }).Target);
        Assert.Equal(Match.EndlessTarget, MatchOptions.MatchFrom(new Dictionary<string, string> { [MatchOptions.GameEnd] = MatchOptions.Endless }).Target);
        Assert.Equal(Match.OneGameTarget, MatchOptions.MatchFrom(new Dictionary<string, string> { [MatchOptions.GameEnd] = "x" }).Target);
    }

    [Fact]
    public void Only_tic_tac_toe_offers_endless_and_keeps_it_as_its_default()
    {
        var ticTacToe = Assert.Single(GameOptions.For(GameType.TicTacToe));
        Assert.Equal(["One", "3", "5", "10", "Endless"], ticTacToe.Choices.Select(c => c.Value));
        Assert.Equal(MatchOptions.Endless, ticTacToe.Default);
        foreach (var type in new[] { GameType.WolfAndSheep, GameType.NineMensMorris })
        {
            var gameEnd = Assert.Single(GameOptions.For(type));
            Assert.Equal(["One", "3", "5", "10"], gameEnd.Choices.Select(c => c.Value));
            Assert.Equal(MatchOptions.OneGame, gameEnd.Default);
        }
    }

    [Fact]
    public void Only_speed_offers_a_match_to_points_and_defaults_to_one_game()
    {
        var gameEnd = GameOptions.For(GameType.Speed).First();
        Assert.Equal(["One", "Points15", "Points25", "Points50", "3", "5", "10"], gameEnd.Choices.Select(c => c.Value));
        Assert.Equal(MatchOptions.OneGame, gameEnd.Default);
        Assert.DoesNotContain(GameOptions.For(GameType.TicTacToe).SelectMany(o => o.Choices), c => c.Value.StartsWith("Points"));
    }

    // Tic-tac-toe

    [Fact]
    public void A_tic_tac_toe_match_to_three_ends_with_a_result_and_refuses_another_round()
    {
        var session = Started(new TicTacToeSession("ABC123"), "3");

        for (var round = 1; round <= 3; round++)
        {
            var winner = round == 2 ? 1 : 0;
            WinRound(session, winner);
            var state = session.GetPublicState();
            var moment = Assert.Single(state.Moments);
            Assert.Equal($"round-{round}", moment.Key);
            Assert.Equal([winner], moment.Cheered);
            Assert.Equal([1 - winner], moment.Disappointed);
            Assert.Null(state.Result);
            Assert.True(session.TryNextRound(Alice, round, out var error), error);
        }

        // The deciding round gives the result instead of a round banner.
        WinRound(session, 0);

        var over = session.GetPublicState();
        Assert.Equal(SessionPhase.Over, over.Phase);
        Assert.Empty(over.Moments);
        Assert.Equal([new ResultPlace(1, [0], 3), new ResultPlace(2, [1], 1)], over.Result!.Places.Select(p => p with { Seats = [.. p.Seats] }),
            new PlaceComparer());
        Assert.False(session.TryNextRound(Alice, 4, out var refused));
        Assert.Equal("The game is over", refused);
    }

    [Fact]
    public void A_drawn_tic_tac_toe_round_is_a_quiet_banner_and_endless_has_no_result()
    {
        var session = Started(new TicTacToeSession("ABC123"));

        foreach (var cell in new[] { 0, 1, 2, 4, 3, 5, 7, 6, 8 })
        {
            var seat = session.GetPublicState().Game is TicTacToeState { CurrentTurn: Mark.X } ? 0 : 1;
            Assert.True(session.TryMove(seat == 0 ? Alice : Bob, seat, cell, out var error), error);
        }

        var state = session.GetPublicState();
        var moment = Assert.Single(state.Moments);
        Assert.Equal("Round {n} is a draw", moment.Text);
        Assert.Equal(1, moment.Values["n"]);
        Assert.Empty(moment.Cheered);
        Assert.Empty(moment.Disappointed);
        Assert.Null(state.Result);
        Assert.Equal(SessionPhase.Playing, state.Phase);
    }

    [Fact]
    public void The_next_round_is_refused_while_the_round_is_played()
    {
        var session = Started(new TicTacToeSession("ABC123"), "3");

        Assert.False(session.TryNextRound(Alice, 1, out var error));
        Assert.Equal("This round is not finished yet", error);
    }

    // Wolf and Sheep

    [Fact]
    public void Wolf_and_sheep_players_change_sides_each_game_of_a_match()
    {
        var session = Started(new WolfAndSheepSession("ABC123"), "3");
        Assert.Equal(0, Wolf(session).WolfSeat);

        WolfWins(session);
        var state = session.GetPublicState();
        var moment = Assert.Single(state.Moments);
        Assert.Equal("{name} wins as the wolf", moment.Text);
        Assert.Equal([0], moment.Cheered);
        Assert.Equal([1], moment.Disappointed);
        Assert.Equal([1, 0], Wolf(session).Wins);

        Assert.True(session.TryNextRound(Bob, 1, out var error), error);
        Assert.Equal(1, Wolf(session).WolfSeat);
        Assert.Equal(2, Wolf(session).Round);
        Assert.Empty(session.GetPublicState().Moments);
        Assert.False(session.TryMove(Bob, 1, 0, 1, 1, 0, out _));
        Assert.True(session.TryMove(Alice, 0, 0, 1, 1, 0, out error), error);

        WolfWins(session);
        Assert.Equal([1, 1], Wolf(session).Wins);
    }

    [Fact]
    public void One_game_of_wolf_and_sheep_ends_with_its_result()
    {
        var session = Started(new WolfAndSheepSession("ABC123"));

        WolfWins(session);

        var state = session.GetPublicState();
        Assert.Equal(SessionPhase.Over, state.Phase);
        Assert.Equal([0], state.Result!.Places[0].Seats);
        Assert.Equal([1], state.Result.Places[1].Seats);
        Assert.Equal(2, state.Result.Places[1].Place);
    }

    [Fact]
    public void A_match_in_progress_is_saved_and_restored()
    {
        var session = Started(new WolfAndSheepSession("ABC123"), "3");
        WolfWins(session);
        Assert.True(session.TryNextRound(Bob, 1, out var error), error);

        var loaded = new WolfAndSheepSession("ABC123");
        loaded.Restore(session.Save(), Now);

        Assert.Equal(1, Wolf(loaded).WolfSeat);
        Assert.Equal(2, Wolf(loaded).Round);
        Assert.Equal([1, 0], Wolf(loaded).Wins);
        Assert.Equal(3, Wolf(loaded).Target);
    }

    // Nine Men's Morris

    [Fact]
    public void Nine_mens_morris_can_start_with_either_player()
    {
        Assert.Equal(0, new NineMensMorrisGame().CurrentTurn);
        Assert.Equal(1, new NineMensMorrisGame(1).CurrentTurn);
        Assert.Throws<ArgumentOutOfRangeException>(() => new NineMensMorrisGame(2));

        var session = Started(new NineMensMorrisSession("ABC123"), "3");
        var state = Assert.IsType<NineMensMorrisState>(session.GetPublicState().Game);
        Assert.Equal((1, 3, 0), (state.Round, state.Target, state.CurrentTurn));
        Assert.False(session.TryNextRound(Alice, 1, out _));
    }

    // Celebrations

    [Fact]
    public void A_two_sided_win_disappoints_the_other_side_but_not_with_more_sides()
    {
        var teams = new IReadOnlyList<int>[] { [0, 2], [1, 3] };
        var won = Celebrations.Won("hand-1", teams, [1], "{name} win the hand");
        Assert.Equal([1, 3], won.Cheered);
        Assert.Equal([0, 2], won.Disappointed);
        Assert.Equal([1, 3], won.Seats);

        var three = Celebrations.WonBy("round-1", [0, 1, 2], 2, "{name} wins the round");
        Assert.Equal([2], three.Cheered);
        Assert.Empty(three.Disappointed);

        var setback = Celebrations.Setback("out-1", 1, "{name} is out", "You are out");
        Assert.Equal([1], setback.Disappointed);
        Assert.Empty(setback.Cheered);
        Assert.Equal(CelebrationSound.OhOh, Celebrations.Shared("heist-1", "🚨 The alarm goes off", CelebrationSound.OhOh).Everyone);
    }

    [Fact]
    public void Results_rank_ties_together()
    {
        var sides = Celebrations.Alone([0, 1, 2, 3]);

        var highest = Celebrations.Ranked(sides, [50, 80, 50, 10]);
        Assert.Equal([(1, 1), (2, 0), (2, 2), (4, 3)], highest.Places.Select(p => (p.Place, p.Seats[0])));

        var lowest = Celebrations.Ranked(sides, [50, 80, 50, 10], lowestWins: true);
        Assert.Equal([(1, 3), (2, 0), (2, 2), (4, 1)], lowest.Places.Select(p => (p.Place, p.Seats[0])));

        var first = Celebrations.WinnerFirst(sides, 2, [50, 80, 60, 10], lowestWins: true);
        Assert.Equal([(1, 2), (2, 3), (3, 0), (4, 1)], first.Places.Select(p => (p.Place, p.Seats[0])));

        Assert.All(Celebrations.Decided(Celebrations.Alone([0, 1]), []).Places, p => Assert.Equal(1, p.Place));
        Assert.Equal([2, 0], Celebrations.InOrder([2, 0]).Places.Select(p => p.Seats[0]));
    }

    private static T Started<T>(T session, string? gameEnd = null) where T : GameSession
    {
        session.TryTakeSeat(Alice, new PlayerProfile("Alice", "🦊"), "conn-a", 0, out _);
        session.TryTakeSeat(Bob, new PlayerProfile("Bob", "🐼"), "conn-b", 1, out _);
        if (gameEnd is not null)
        {
            Assert.True(session.TrySetOptions(Alice, new Dictionary<string, string> { [MatchOptions.GameEnd] = gameEnd }, out var optionError), optionError);
        }

        Assert.True(session.TryNewGame(Alice, 0, out var error), error);
        return session;
    }

    // Plays a round of tic-tac-toe that the seat wins, along the top row.
    private static void WinRound(TicTacToeSession session, int winner)
    {
        var winnerCells = new Queue<int>([0, 1, 2]);
        var loserCells = new Queue<int>([3, 4, 8]);
        while (session.GetPublicState().Game is TicTacToeState { Winner: Mark.None, IsDraw: false } state)
        {
            var seat = state.CurrentTurn == Mark.X ? 0 : 1;
            var cell = seat == winner ? winnerCells.Dequeue() : loserCells.Dequeue();
            Assert.True(session.TryMove(seat == 0 ? Alice : Bob, seat, cell, out var error), error);
        }
    }

    private static WolfAndSheepState Wolf(WolfAndSheepSession session) => Assert.IsType<WolfAndSheepState>(session.GetPublicState().Game);

    // Walks the wolf to the sheep's edge while the sheep keep out of its way, from whoever's turn it is.
    private static void WolfWins(WolfAndSheepSession session)
    {
        var path = new[] { (6, 3), (5, 2), (4, 1), (3, 0), (2, 1), (1, 2), (0, 3) };
        var step = 0;
        while (Wolf(session) is { Winner: null } state)
        {
            var wolfSeat = state.WolfSeat;
            var wolf = state.Board.ToList().IndexOf(WolfSheepPiece.Wolf);
            if (state.CurrentTurn == WolfSheepSide.Wolf)
            {
                var (toRow, toColumn) = path[step++];
                Assert.True(session.TryMove(User(wolfSeat), wolfSeat, wolf / 8, wolf % 8, toRow, toColumn, out var error), error);
                continue;
            }

            var next = step < path.Length ? path[step] : (-1, -1);
            var move = Enumerable.Range(0, state.Board.Count)
                .Where(index => state.Board[index] == WolfSheepPiece.Sheep)
                .SelectMany(index => new[] { index % 8 - 1, index % 8 + 1 }
                    .Where(column => index / 8 < 7 && column is >= 0 and < 8)
                    .Select(column => (row: index / 8, column: index % 8, toRow: index / 8 + 1, toColumn: column)))
                .First(m => state.Board[m.toRow * 8 + m.toColumn] == WolfSheepPiece.None && (m.toRow, m.toColumn) != next
                    && m.toRow * 8 + m.toColumn != wolf);
            Assert.True(session.TryMove(User(1 - wolfSeat), 1 - wolfSeat, move.row, move.column, move.toRow, move.toColumn, out var sheepError),
                sheepError);
        }
    }

    private static string User(int seat) => seat == 0 ? Alice : Bob;

    private sealed class PlaceComparer : IEqualityComparer<ResultPlace>
    {
        public bool Equals(ResultPlace? x, ResultPlace? y) =>
            x is not null && y is not null && x.Place == y.Place && x.Score == y.Score && x.Seats.SequenceEqual(y.Seats);

        public int GetHashCode(ResultPlace obj) => obj.Place;
    }
}
