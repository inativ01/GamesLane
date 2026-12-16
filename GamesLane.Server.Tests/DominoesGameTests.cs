using GamesLane.Server.Games.Dominoes;
using GamesLane.Server.Games;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Tests;

public class DominoesGameTests
{
    [Theory]
    [InlineData(6, DominoesStyle.Draw, 2, 4, 7)]
    [InlineData(6, DominoesStyle.Block, 4, 4, 5)]
    [InlineData(9, DominoesStyle.Draw, 6, 6, 6)]
    [InlineData(9, DominoesStyle.Block, 8, 8, 5)]
    [InlineData(9, DominoesStyle.AllFives, 2, 8, 10)]
    [InlineData(9, DominoesStyle.AllFives, 4, 8, 7)]
    public void The_set_and_style_determine_player_limits_and_deals(int set, DominoesStyle style, int players, int max, int hand)
    {
        var rules = new DominoesRules(style, Set: set);
        var game = new DominoesGame(players, rules);
        Assert.Equal(max, rules.MaxPlayers);
        Assert.All(Enumerable.Range(0, players), player => Assert.Equal(hand, game.Hand(player).Count));
        Assert.Equal((set + 1) * (set + 2) / 2 - players * hand, game.BoneyardCount);
    }

    [Fact]
    public void The_first_double_opens_its_broad_sides_before_its_other_arms()
    {
        var game = Game(new(DominoesStyle.Draw, Spinner: true),
            "6-6 0-6 3-6 0-0 1-1 2-2 3-3", "1-6 2-6 4-6 4-4 5-5 0-1 0-2");
        Assert.True(game.TryPlay(0, Tile.Parse("6-6"), 0, out var error), error);
        Assert.Equal([1], game.Moves(1).Where(m => m.Tile == Tile.Parse("1-6")).Select(m => m.Target));
        Assert.True(game.TryPlay(1, Tile.Parse("1-6"), 1, out error), error);
        Assert.True(game.TryPlay(0, Tile.Parse("0-6"), 0, out error), error);
        Assert.Contains(new DominoesMove(Tile.Parse("2-6"), 2), game.Moves(1));
        Assert.DoesNotContain(new DominoesMove(Tile.Parse("2-6"), 3), game.Moves(1));
        Assert.True(game.TryPlay(1, Tile.Parse("2-6"), 2, out error), error);
        Assert.Contains(new DominoesMove(Tile.Parse("3-6"), 3), game.Moves(0));
        Assert.True(game.TryPlay(0, Tile.Parse("3-6"), 3, out error), error);
        Assert.Equal(["6-2"], game.North.Select(t => t.ToString()));
        Assert.Equal(["6-3"], game.South.Select(t => t.ToString()));
    }

    [Fact]
    public void Spinner_defaults_follow_style_and_can_be_overridden()
    {
        var defaults = GameOptions.Defaults(GameType.Dominoes);
        Assert.False(DominoesOptions.RulesFrom(defaults).HasSpinner);
        var options = new Dictionary<string, string>(defaults) { [DominoesOptions.Style] = "AllFives" };
        Assert.True(DominoesOptions.RulesFrom(options).HasSpinner);
        options[DominoesOptions.Spinner] = "No";
        Assert.False(DominoesOptions.RulesFrom(options).HasSpinner);
        options[DominoesOptions.Style] = "Block";
        options[DominoesOptions.Spinner] = "Yes";
        Assert.True(DominoesOptions.RulesFrom(options).HasSpinner);
    }

    [Fact]
    public void All_fives_counts_the_spinner_until_both_broad_sides_are_connected()
    {
        var game = Game(new(DominoesStyle.AllFives),
            "5-5 1-5 3-5 0-0 1-1 2-2 3-3", "0-5 4-5 0-1 0-2 0-3 0-4 4-4");
        Assert.Equal(0, game.OpenEndSum);
        Assert.True(game.TryPlay(0, Tile.Parse("5-5"), 0, out var error), error);
        Assert.Equal(10, game.OpenEndSum);
        Assert.Equal(10, game.LastAction!.Points);
        Assert.True(game.TryPlay(1, Tile.Parse("0-5"), 1, out error), error);
        Assert.Equal(10, game.OpenEndSum);
        Assert.Equal(10, game.LastAction!.Points);
        Assert.True(game.TryPlay(0, Tile.Parse("1-5"), 0, out error), error);
        Assert.Equal(1, game.OpenEndSum);
        Assert.Equal(0, game.LastAction!.Points);
        Assert.True(game.TryPlay(1, Tile.Parse("4-5"), 2, out error), error);
        Assert.Equal(5, game.OpenEndSum);
        Assert.Equal(5, game.LastAction!.Points);
        Assert.True(game.TryPlay(0, Tile.Parse("3-5"), 3, out error), error);
        Assert.Equal(8, game.OpenEndSum);
        Assert.Equal(0, game.LastAction!.Points);
    }

    [Fact]
    public void Connected_layout_fits_each_tile_once_and_links_each_arm()
    {
        var line = new[] { "0-1", "1-1", "1-2", "2-2", "2-3", "3-4", "4-4", "4-5", "5-6", "6-6", "6-7", "7-8", "8-9" }
            .Select(Laid).ToArray();
        var north = new[] { "2-5", "5-5", "5-7", "7-7", "7-9" }.Select(Laid).ToArray();
        var south = new[] { "2-6", "6-8", "8-8", "8-0" }.Select(Laid).ToArray();
        var board = DominoesLayout.Create(line, 2, north, south);
        Assert.Equal(line.Length + north.Length + south.Length, board.Tiles.Count);
        AssertBoardGeometry(board, 3, 9, north.Length, south.Length);
    }

    [Fact]
    public void Long_lines_turn_back_and_keep_all_tiles_separate()
    {
        var line = Enumerable.Range(0, 55).Select(i => new LaidTile(i, i + 1)).ToArray();
        var board = DominoesLayout.Create(line, null, [], []);
        Assert.Equal(55, board.Tiles.Count);
        Assert.True(board.Height > 1, "The line turns instead of remaining a single row.");
        AssertBoardGeometry(board, 27, 27);

        var rotations = board.Tiles.Skip(1).Select(tile => tile.Rotation).ToArray();
        Assert.Contains(Enumerable.Range(0, rotations.Length - 2), i =>
            Math.Abs(rotations[i] - rotations[i + 1]) % 180 == 90
            && Math.Abs(rotations[i + 1] - rotations[i + 2]) % 180 == 90);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    [InlineData(5, true)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(8, false)]
    [InlineData(9, true)]
    [InlineData(10, true)]
    [InlineData(11, false)]
    [InlineData(12, true)]
    [InlineData(13, true)]
    [InlineData(14, false)]
    [InlineData(15, true)]
    public void Actual_double_nine_rounds_stay_connected_and_nonoverlapping(int seed, bool spinner)
    {
        var random = new Random(seed);
        var game = new DominoesGame(8, new DominoesRules(DominoesStyle.Block, Set: 9, Spinner: spinner), random.Shuffle);
        while (game.Phase == DominoesPhase.Playing)
        {
            var moves = game.Moves(game.Turn);
            if (moves.Count == 0)
            {
                Assert.True(game.TryPass(game.Turn, out var passError), passError);
                continue;
            }

            var move = moves[random.Next(moves.Count)];
            Assert.True(game.TryPlay(game.Turn, move.Tile, move.Target, out var error), error);
            var board = DominoesLayout.Create(game.Line, game.Spinner, game.North, game.South);
            Assert.Equal(game.Line.Count + game.North.Count + game.South.Count, board.Tiles.Count);
            var root = game.Spinner is { } value
                ? Enumerable.Range(0, game.Line.Count).First(i => game.Line[i].IsDouble && game.Line[i].Left == value)
                : game.Line.Count / 2;
            AssertBoardGeometry(board, root, game.Line.Count - root - 1, game.North.Count, game.South.Count);
        }
    }

    [Theory]
    [InlineData(21, 2)]
    [InlineData(22, 6)]
    public void Draw_rounds_with_a_boneyard_stay_connected(int seed, int players)
    {
        var random = new Random(seed);
        var game = new DominoesGame(players, new DominoesRules(DominoesStyle.Draw, Set: 9, Spinner: true), random.Shuffle);
        while (game.Phase == DominoesPhase.Playing)
        {
            var moves = game.Moves(game.Turn);
            if (moves.Count == 0)
            {
                var done = game.CanDraw(game.Turn)
                    ? game.TryDraw(game.Turn, out var error)
                    : game.TryPass(game.Turn, out error);
                Assert.True(done, error);
                continue;
            }

            var move = moves[random.Next(moves.Count)];
            Assert.True(game.TryPlay(game.Turn, move.Tile, move.Target, out var playError), playError);
            var board = DominoesLayout.Create(game.Line, game.Spinner, game.North, game.South);
            var root = game.Spinner is { } value
                ? Enumerable.Range(0, game.Line.Count).First(i => game.Line[i].IsDouble && game.Line[i].Left == value)
                : game.Line.Count / 2;
            AssertBoardGeometry(board, root, game.Line.Count - root - 1, game.North.Count, game.South.Count);
        }
    }

    private static LaidTile Laid(string text)
    {
        var ends = text.Split('-').Select(int.Parse).ToArray();
        return new LaidTile(ends[0], ends[1]);
    }

    private static void AssertBoardGeometry(DominoesBoard board, params int[] arms)
    {
        var edges = new HashSet<(int, int)>();
        var index = 1;
        foreach (var length in arms)
        {
            var previous = 0;
            for (var n = 0; n < length; n++)
            {
                edges.Add((previous, index));
                previous = index++;
            }
        }
        Assert.Equal(board.Tiles.Count, index);
        for (var i = 0; i < board.Tiles.Count; i++)
        {
            var first = board.Tiles[i];
            var a = Bounds(first);
            Assert.InRange(a.Left, 0, board.Width);
            Assert.InRange(a.Top, 0, board.Height);
            Assert.InRange(a.Right, 0, board.Width);
            Assert.InRange(a.Bottom, 0, board.Height);
            for (var j = i + 1; j < board.Tiles.Count; j++)
            {
                var second = board.Tiles[j];
                var b = Bounds(second);
                var overlapX = Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
                var overlapY = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
                var connected = edges.Contains((i, j));
                if (!connected)
                {
                    Assert.True(overlapX < 0 || overlapY < 0 || overlapX == 0 && overlapY == 0,
                        $"Unrelated tiles {i} and {j} touch or overlap.");
                    continue;
                }
                Assert.True(overlapX == 0 && overlapY > 0 || overlapY == 0 && overlapX > 0,
                    $"Connected tiles {i} and {j} must touch without overlapping.");
                if (!Tile.Parse(first.Tile).IsDouble && !Tile.Parse(second.Tile).IsDouble
                    && first.Rotation % 180 != second.Rotation % 180)
                {
                    Assert.True(overlapX == 2 || overlapY == 2, $"Corner tiles {i} and {j} must connect flush.");
                }
                CheckDouble(first, a, b);
                CheckDouble(second, b, a);
            }
        }

        static (int Left, int Top, int Right, int Bottom) Bounds(DominoesBoardTile tile)
        {
            var vertical = tile.Rotation % 180 != 0;
            return (tile.X, tile.Y, tile.X + (vertical ? 2 : 4), tile.Y + (vertical ? 4 : 2));
        }

        static void CheckDouble(DominoesBoardTile tile, (int Left, int Top, int Right, int Bottom) bounds,
            (int Left, int Top, int Right, int Bottom) neighbor)
        {
            if (!Tile.Parse(tile.Tile).IsDouble) return;
            if (tile.Rotation % 180 != 0 && (bounds.Left == neighbor.Right || bounds.Right == neighbor.Left))
            {
                var middle = (bounds.Top + bounds.Bottom) / 2;
                Assert.Equal(middle, (neighbor.Top + neighbor.Bottom) / 2);
            }
            if (tile.Rotation % 180 == 0 && (bounds.Top == neighbor.Bottom || bounds.Bottom == neighbor.Top))
            {
                var middle = (bounds.Left + bounds.Right) / 2;
                Assert.Equal(middle, (neighbor.Left + neighbor.Right) / 2);
            }
        }
    }

    [Fact]
    public void The_sets_have_28_and_91_tiles_written_low_end_first()
    {
        Assert.Equal(28, DominoesTiles.Set(6).Length);
        Assert.Equal(91, DominoesTiles.Set(12).Length);
        Assert.Equal((new Tile(3, 5), "3-5"), (Tile.Parse("5-3"), Tile.Of(5, 3).ToString()));
        Assert.Throws<FormatException>(() => Tile.Parse("3"));
    }

    [Fact]
    public void The_holder_of_the_highest_double_starts_and_each_play_matches_an_end_of_the_line()
    {
        var game = Game(new(DominoesStyle.Draw), "0-0 0-1 0-2 0-3 0-4 0-5 0-6", "6-6 1-1 1-2 1-3 1-4 1-5 1-6");
        Assert.Equal((1, 7, 14), (game.Turn, game.Hand(0).Count, game.BoneyardCount));
        AssertRefused(game.TryPlay(0, Tile.Parse("0-6"), 0, out var error), error, "It is not your turn");
        AssertRefused(game.TryPlay(1, Tile.Parse("2-2"), 0, out error), error, "You do not have that tile");

        Assert.True(game.TryPlay(1, Tile.Parse("6-6"), 0, out error), error);
        Assert.Equal([new DominoesMove(Tile.Parse("0-6"), 0)], game.Moves(0));
        AssertRefused(game.TryPlay(0, Tile.Parse("0-1"), 0, out error), error, "That tile does not match there");
        Assert.True(game.TryPlay(0, Tile.Parse("0-6"), 0, out error), error);
        Assert.True(game.TryPlay(1, Tile.Parse("1-6"), 1, out error), error);

        Assert.Equal(["0-6", "6-6", "6-1"], game.Line.Select(t => t.ToString()));
        Assert.Equal(new DominoesAction(1, DominoesActionKind.Played, Tile.Parse("1-6"), 1), game.LastAction);
    }

    [Fact]
    public void The_tiles_drawn_are_marked_until_the_player_acts_after_another_player()
    {
        var game = Game(new(DominoesStyle.Draw), "6-6 5-5 4-4 3-3 2-2 1-1 0-1", "0-2 0-3 0-4 0-5 1-2 1-3 1-4");
        Assert.True(game.TryPlay(0, Tile.Parse("6-6"), 0, out var error), error);
        Assert.True(game.TryDraw(1, out error), error);
        Assert.True(game.TryDraw(1, out error), error);
        var first = Assert.Single(game.DrawnTiles(1), t => t != Tile.Parse("0-6"));
        Assert.Equal([first, Tile.Parse("0-6")], game.DrawnTiles(1));

        var move = game.Moves(1).First(m => m.Tile == Tile.Parse("0-6"));
        Assert.True(game.TryPlay(1, move.Tile, move.Target, out error), error);
        Assert.Equal([first], game.DrawnTiles(1));
        Assert.Empty(game.DrawnTiles(0));

        Assert.True(game.Moves(0).Count > 0 ? game.TryPlay(0, game.Moves(0)[0].Tile, game.Moves(0)[0].Target, out error)
            : game.TryDraw(0, out error), error);
        Assert.Equal([first], game.DrawnTiles(1));
        Assert.True(game.Moves(1).Count > 0 ? game.TryPlay(1, game.Moves(1)[0].Tile, game.Moves(1)[0].Target, out error)
            : game.TryDraw(1, out error), error);
        Assert.DoesNotContain(first, game.DrawnTiles(1));
    }

    [Fact]
    public void In_draw_a_player_who_cannot_play_draws_until_they_can()
    {
        var game = Game(new(DominoesStyle.Draw), "6-6 5-5 4-4 3-3 2-2 1-1 0-1", "0-2 0-3 0-4 0-5 1-2 1-3 1-4");
        Assert.True(game.TryPlay(0, Tile.Parse("6-6"), 0, out var error), error);

        Assert.True(game.CanDraw(1));
        AssertRefused(game.TryPass(1, out error), error, "Draw a tile first");
        Assert.True(game.TryDraw(1, out error), error);
        Assert.True(game.CanDraw(1));
        Assert.True(game.TryDraw(1, out error), error);
        Assert.Equal([Tile.Parse("0-6")], game.Moves(1).Select(m => m.Tile).Distinct());
        AssertRefused(game.TryDraw(1, out error), error, "You can play a tile");
        Assert.Equal(12, game.BoneyardCount);
    }

    [Fact]
    public void In_block_a_player_who_cannot_play_passes_and_a_blocked_round_goes_to_the_fewest_pips()
    {
        var game = Game(new(DominoesStyle.Block), "6-6 0-6 0-0 0-1 0-2 0-3 0-4", "5-5 4-4 3-3 2-2 1-1 1-2 1-3");
        Assert.True(game.TryPlay(0, Tile.Parse("6-6"), 0, out var error), error);
        AssertRefused(game.TryDraw(1, out error), error, "In Block, a player who cannot play passes");
        Assert.True(game.TryPass(1, out error), error);
        Assert.Equal(0, game.Turn);

        game = Game(new(DominoesStyle.Block), "6-6 0-0 0-1 0-2 0-3 0-4 0-5", "5-5 4-4 3-3 2-2 1-1 1-2 1-3");
        Assert.True(game.TryPlay(0, Tile.Parse("6-6"), 0, out error), error);

        var result = game.LastResult!;
        Assert.Equal((DominoesPhase.RoundOver, true, null), (game.Phase, result.Blocked, result.Domino));
        Assert.Equal([15, 37], result.Pips);
        Assert.Equal([37, 0], result.Points);
        Assert.True(game.TryNextRound(1, out error), error);
        Assert.Equal((2, 1), (game.RoundNumber, game.Turn));
    }

    [Fact]
    public void In_all_fives_open_ends_that_add_up_to_a_multiple_of_5_score()
    {
        var game = Game(new(DominoesStyle.AllFives), "5-5 0-1 0-2 0-3 0-4 0-6 1-1", "0-0 2-2 1-2 1-3 1-4 2-3 2-4");
        Assert.True(game.TryPlay(0, Tile.Parse("5-5"), 0, out var error), error);

        Assert.Equal(10, game.LastAction!.Points);
        Assert.Equal([10, 0], game.Scores);
    }

    [Fact]
    public void Four_players_can_play_as_two_teams_of_partners_across()
    {
        var game = new DominoesGame(4, new DominoesRules(DominoesStyle.Draw, Teams: true));
        Assert.Equal((true, 2, 0, 1), (game.HasTeams, game.Sides, game.SideOf(2), game.SideOf(3)));
        Assert.Equal(5, game.Hand(0).Count);
        Assert.False(new DominoesGame(3, new DominoesRules(DominoesStyle.Draw, Teams: true)).HasTeams);
    }

    [Theory]
    [InlineData(DominoesStyle.Block, 2, false)]
    [InlineData(DominoesStyle.Draw, 3, false)]
    [InlineData(DominoesStyle.Draw, 4, true)]
    [InlineData(DominoesStyle.AllFives, 2, false)]
    public void A_game_is_played_to_its_end(DominoesStyle style, int players, bool teams)
    {
        var game = new DominoesGame(players, new DominoesRules(style, teams), new Random(players).Shuffle);
        while (!game.IsOver)
        {
            var p = game.Turn;
            var done = game.Moves(p) is [var move, ..] ? game.TryPlay(p, move.Tile, move.Target, out var error)
                : game.CanDraw(p) ? game.TryDraw(p, out error)
                : game.TryPass(p, out error);
            Assert.True(done, error);
            if (game.Phase == DominoesPhase.RoundOver)
            {
                var result = game.LastResult!;
                if (result.Domino is { } domino)
                {
                    var others = Enumerable.Range(0, players).Where(q => game.SideOf(q) != game.SideOf(domino)).Sum(q => result.Pips[q]);
                    Assert.Equal(style == DominoesStyle.AllFives ? (others + 2) / 5 * 5 : others, result.Points[game.SideOf(domino)]);
                }

                Assert.True(game.TryNextRound(game.RoundNumber, out error), error);
            }
        }

        var best = game.Scores.Max();
        Assert.Equal(Enumerable.Range(0, game.Sides).Where(s => game.Scores[s] == best), game.Winners);
        Assert.True(best >= 100);
    }

    // A game for as many players as deals, whose first deal gives each player the given tiles (short text, separated by
    // spaces), the rest of the set staying in order.
    private static DominoesGame Game(DominoesRules rules, params string[] hands)
    {
        var dealt = false;
        return new DominoesGame(hands.Length, rules, tiles =>
        {
            if (dealt)
            {
                return;
            }

            dealt = true;
            var first = hands.SelectMany(h => h.Split(' ').Select(Tile.Parse)).ToList();
            var rest = tiles.ToList();
            Assert.All(first, tile => Assert.True(rest.Remove(tile), $"The set has no {tile}."));
            first.Concat(rest).ToArray().CopyTo(tiles, 0);
        });
    }

    private static void AssertRefused(bool done, string? error, string expected)
    {
        Assert.False(done);
        Assert.Equal(expected, error);
    }
}
