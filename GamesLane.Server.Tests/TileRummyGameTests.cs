using GamesLane.Server.Games.TileRummy;

namespace GamesLane.Server.Tests;

public class TileRummyGameTests
{
    [Fact]
    public void The_set_has_106_tiles_written_as_color_number_and_copy()
    {
        Assert.Equal(106, TileRummyTiles.Set().Distinct().Count());
        Assert.Equal((new RummyTile(TileColor.Red, 7, 2), "R7-2"), (RummyTile.Parse("R7-2"), new RummyTile(TileColor.Red, 7, 2).ToString()));
        Assert.Equal(RummyTile.Joker(1), RummyTile.Parse("J-1"));
        Assert.All(new[] { "R14-1", "X3-1", "R3-3", "J", "" }, text => Assert.Throws<FormatException>(() => RummyTile.Parse(text)));
    }

    [Theory]
    [InlineData("R5-1 R3-1 R4-1", "R3-1 R4-1 R5-1", 12)]
    [InlineData("R3-1 J-1 R5-1", "R3-1 J-1 R5-1", 12)]
    [InlineData("R12-1 J-1 R13-1", "J-1 R12-1 R13-1", 36)]
    [InlineData("O7-1 K7-2 B7-1", "K7-2 B7-1 O7-1", 21)]
    [InlineData("J-2 K9-1 R9-2 B9-1", "K9-1 B9-1 R9-2 J-2", 36)]
    [InlineData("R5-1 J-1 J-2", "R5-1 J-1 J-2", 18)]
    public void A_valid_set_is_a_run_or_a_group_with_jokers_in_place(string tiles, string arranged, int value)
    {
        Assert.True(TileRummyTiles.TryArrange(Tiles(tiles), out var result, out var points));
        Assert.Equal((arranged, value), (string.Join(' ', result.Select(t => t.ToString())), points));
    }

    [Theory]
    [InlineData("R3-1 R4-1")]
    [InlineData("R3-1 R4-1 B5-1")]
    [InlineData("R12-1 R13-1 R1-1")]
    [InlineData("R3-1 R3-2 R4-1")]
    [InlineData("K7-1 K7-2 B7-1")]
    [InlineData("K7-1 B7-1 R7-1 O7-1 J-1")]
    [InlineData("R3-1 J-1 R7-1")]
    public void Other_tiles_are_not_a_set(string tiles) =>
        Assert.False(TileRummyTiles.TryArrange(Tiles(tiles), out _, out _));

    [Fact]
    public void The_first_play_comes_from_the_players_own_tiles_and_reaches_the_opening()
    {
        var game = Game(new(), "R10-1 R11-1 R12-1 O10-1", "K10-1 B10-1 J-1 R13-1");
        AssertRefused(game.TryMove(1, T("K10-1"), TileRummyGame.NewSet, out var error), error, "It is not your turn.");
        Assert.True(game.TryMove(0, T("R10-1"), TileRummyGame.NewSet, out error), error);
        Assert.True(game.TryMove(0, T("R11-1"), 0, out error), error);
        AssertRefused(game.TryEndTurn(0, out error), error,
            "Every set needs 3 or more tiles: a run of one color in a row, or a group of one number in different colors.");
        Assert.True(game.TryMove(0, T("R12-1"), 0, out error), error);
        Assert.Equal((33, 3), (game.DraftValue, game.Played.Count));
        Assert.True(game.TryEndTurn(0, out error), error);
        Assert.Equal((1, true, 11), (game.Turn, game.HasOpened(0), game.Hand(0).Count));

        AssertRefused(game.TryMove(1, T("R13-1"), 0, out error), error, "Make your first play with your own tiles, in new sets.");
        AssertRefused(game.TryMove(1, T("R10-1"), TileRummyGame.NewSet, out error), error, "Make your first play with your own tiles, in new sets.");
        foreach (var tile in new[] { "K10-1", "B10-1", "J-1" })
        {
            Assert.True(game.TryMove(1, T(tile), tile == "K10-1" ? TileRummyGame.NewSet : 1, out error), error);
        }

        Assert.True(game.TryEndTurn(1, out error), error);
        Assert.Equal(["R10-1 R11-1 R12-1", "K10-1 B10-1 J-1"], Text(game.Table));

        var strict = Game(new(Opening: 50), "R10-1 R11-1 R12-1", "K1-1");
        Play(strict, 0, "R10-1 R11-1 R12-1");
        AssertRefused(strict.TryEndTurn(0, out error), error, "Your first play must add up to at least 50 points.");
    }

    [Fact]
    public void After_the_first_play_tiles_move_between_sets_but_stay_on_the_table()
    {
        var game = Game(new(), "R10-1 R11-1 R12-1 O10-1", "K10-1 B10-1 J-1 R13-1");
        Play(game, 0, "R10-1 R11-1 R12-1");
        Assert.True(game.TryEndTurn(0, out var error), error);
        Play(game, 1, "K10-1 B10-1 J-1");
        Assert.True(game.TryEndTurn(1, out error), error);

        Assert.True(game.TryMove(0, T("O10-1"), 1, out error), error);
        AssertRefused(game.TryMove(0, T("J-1"), TileRummyGame.ToRack, out error), error, "Tiles on the table stay on the table.");
        Assert.True(game.TryMove(0, T("J-1"), TileRummyGame.NewSet, out error), error);
        AssertRefused(game.TryEndTurn(0, out error), error,
            "Every set needs 3 or more tiles: a run of one color in a row, or a group of one number in different colors.");
        Assert.True(game.TryMove(0, T("J-1"), 0, out error), error);
        Assert.Equal(["R10-1 R11-1 R12-1 J-1", "K10-1 B10-1 O10-1"], Text(game.Table));

        Assert.True(game.TryUndo(0, out error), error);
        Assert.Equal(["R10-1 R11-1 R12-1", "K10-1 B10-1 O10-1", "J-1"], Text(game.Table));
        Assert.True(game.TryReset(0, out error), error);
        Assert.Equal((false, false), (game.HasChanges, game.CanUndo));
        Assert.Contains(T("O10-1"), game.Hand(0));
        AssertRefused(game.TryUndo(0, out error), error, "Nothing to undo.");

        Assert.True(game.TryMove(0, T("O10-1"), 1, out error), error);
        Assert.True(game.TryMove(0, T("O10-1"), TileRummyGame.ToRack, out error), error);
        Assert.False(game.HasChanges);
        AssertRefused(game.TryEndTurn(0, out error), error, "Play at least one tile from your rack, or draw a tile.");
    }

    [Fact]
    public void Drawing_needs_an_unchanged_table_and_the_timer_draws_penalty_tiles()
    {
        var game = Game(new(), "R10-1 R11-1 R12-1", "K1-1");
        var pool = game.PoolCount;
        Assert.True(game.TryMove(0, T("R10-1"), TileRummyGame.NewSet, out var error), error);
        AssertRefused(game.TryDraw(0, out error), error, "Undo your changes before drawing a tile.");
        Assert.True(game.TryReset(0, out error), error);
        Assert.True(game.TryDraw(0, out error), error);
        Assert.Equal((15, pool - 1, new TileRummyAction(0, TileRummyActionKind.Drew, 1)), (game.Hand(0).Count, game.PoolCount, game.LastAction));

        Assert.True(game.TryMove(1, T("K1-1"), TileRummyGame.NewSet, out error), error);
        game.TimeOut();
        Assert.Equal((0, 17, 0), (game.Turn, game.Hand(1).Count, game.Table.Count));
        Assert.Equal(new TileRummyAction(1, TileRummyActionKind.TimedOut, 3), game.LastAction);
    }

    [Fact]
    public void Playing_every_tile_wins_the_round_and_the_others_lose_what_their_tiles_count_for()
    {
        const string hand = "K1-1 K2-1 K3-1 K4-1 K5-1 K6-1 K7-1 B1-1 B2-1 B3-1 B4-1 B5-1 B6-1 B7-1";
        var game = Game(new(Target: 200), hand, "J-1");
        Play(game, 0, "K1-1 K2-1 K3-1 K4-1 K5-1 K6-1 K7-1", "B1-1 B2-1 B3-1 B4-1 B5-1 B6-1 B7-1");
        Assert.True(game.TryEndTurn(0, out var error), error);

        var penalty = TileRummyTiles.Penalty(game.Hand(1));
        Assert.Equal((TileRummyPhase.RoundOver, 0, false), (game.Phase, game.LastResult!.Winner, game.LastResult.Blocked));
        Assert.Equal([penalty, -penalty], game.Scores);
        Assert.True(penalty > 30);

        Assert.True(game.TryNextRound(1, out error), error);
        Assert.Equal((2, 1, false, 0), (game.RoundNumber, game.Turn, game.HasOpened(0), game.Table.Count));

        game = Game(new(Target: 50), hand, "K1-2");
        Play(game, 0, "K1-1 K2-1 K3-1 K4-1 K5-1 K6-1 K7-1", "B1-1 B2-1 B3-1 B4-1 B5-1 B6-1 B7-1");
        Assert.True(game.TryEndTurn(0, out error), error);
        Assert.Equal(TileRummyPhase.GameOver, game.Phase);
        Assert.Equal([0], game.Winners);
    }

    [Fact]
    public void Once_the_pool_is_empty_and_everyone_passes_the_lowest_rack_wins()
    {
        var game = Game(new(), "K1-1", "K1-2");
        while (game.PoolCount > 0)
        {
            Assert.True(game.TryDraw(game.Turn, out var drew), drew);
        }

        var penalties = new[] { TileRummyTiles.Penalty(game.Hand(0)), TileRummyTiles.Penalty(game.Hand(1)) };
        Assert.True(game.TryDraw(game.Turn, out var error), error);
        Assert.Equal(TileRummyActionKind.Passed, game.LastAction!.Kind);
        Assert.True(game.TryDraw(game.Turn, out error), error);

        var result = game.LastResult!;
        Assert.True(result.Blocked);
        Assert.Null(result.Winner);
        Assert.Equal(penalties, result.Penalties);
        Assert.Equal(0, result.Points.Sum());
        Assert.Equal(Math.Abs(penalties[0] - penalties[1]), result.Points.Max());
    }

    private static RummyTile T(string text) => RummyTile.Parse(text);

    private static RummyTile[] Tiles(string text) => [.. text.Split(' ').Select(RummyTile.Parse)];

    private static string[] Text(IEnumerable<IEnumerable<RummyTile>> table) => [.. table.Select(set => string.Join(' ', set))];

    // A game for as many players as hands, whose first deal gives each player the given tiles (short text, separated by
    // spaces), then the highest tiles of the set that are not jokers, down to 14; the rest of the set stays in order as
    // the pool.
    private static TileRummyGame Game(TileRummyRules rules, params string[] hands)
    {
        var dealt = false;
        return new TileRummyGame(hands.Length, rules, tiles =>
        {
            if (dealt)
            {
                return;
            }

            dealt = true;
            var rest = tiles.ToList();
            var given = hands.Select(h => Tiles(h).ToList()).ToList();
            Assert.All(given.SelectMany(h => h), tile => Assert.True(rest.Remove(tile), $"The set has no {tile}."));
            foreach (var hand in given)
            {
                var filler = rest.Where(t => !t.IsJoker).TakeLast(TileRummyRules.HandSize - hand.Count).Reverse().ToList();
                filler.ForEach(t => rest.Remove(t));
                hand.AddRange(filler);
            }

            given.SelectMany(h => h).Concat(rest).ToArray().CopyTo(tiles, 0);
        });
    }

    private static void AssertRefused(bool done, string? error, string expected)
    {
        Assert.False(done);
        Assert.Equal(expected, error);
    }

    // The player makes each set as a new set on the table.
    private static void Play(TileRummyGame game, int player, params string[] sets)
    {
        foreach (var set in sets)
        {
            var tiles = Tiles(set);
            Assert.True(game.TryMove(player, tiles[0], TileRummyGame.NewSet, out var error), error);
            foreach (var tile in tiles.Skip(1))
            {
                Assert.True(game.TryMove(player, tile, game.Table.Count - 1, out error), error);
            }
        }
    }
}
