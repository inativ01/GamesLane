using GamesLane.Server.Games.NineMensMorris;

namespace GamesLane.Server.Tests;

public class NineMensMorrisGameTests
{
    private static readonly int[][] Mills =
    [
        [0, 1, 2], [2, 3, 4], [4, 5, 6], [6, 7, 0],
        [8, 9, 10], [10, 11, 12], [12, 13, 14], [14, 15, 8],
        [16, 17, 18], [18, 19, 20], [20, 21, 22], [22, 23, 16],
        [1, 9, 17], [3, 11, 19], [5, 13, 21], [7, 15, 23],
    ];

    [Fact]
    public void A_mill_allows_removing_an_opponent_piece_outside_a_mill()
    {
        var game = new NineMensMorrisGame();
        Place(game, 0, 0);
        Place(game, 1, 8);
        Place(game, 0, 1);
        Place(game, 1, 9);
        Place(game, 0, 2);

        Assert.True(game.MustRemove);
        Assert.True(game.TryRemove(0, 8, out var error), error);
        Assert.False(game.MustRemove);
        Assert.Equal(MorrisPiece.None, game.Board[8]);
    }

    [Fact]
    public void A_mill_must_be_resolved_before_another_placement()
    {
        var game = new NineMensMorrisGame();
        foreach (var (seat, point) in new[] { (0, 0), (1, 8), (0, 1), (1, 9), (0, 2) })
        {
            Place(game, seat, point);
        }

        Assert.False(game.TryPlace(0, 3, out var error));
        Assert.Equal("You must remove an opponent's piece first.", error);
        Assert.Equal(MorrisPiece.None, game.Board[3]);
        Assert.Equal(0, game.CurrentTurn);
        Assert.True(game.MustRemove);
        Assert.True(game.TryRemove(0, 8, out error), error);
        Assert.Equal(1, game.CurrentTurn);
    }

    [Fact]
    public void A_mill_must_be_resolved_before_another_move()
    {
        var game = new NineMensMorrisGame();
        var places = new[]
        {
            (0, 0), (1, 3), (0, 2), (1, 5), (0, 4), (1, 7), (0, 8), (1, 10), (0, 12),
            (1, 14), (0, 17), (1, 18), (0, 20), (1, 22), (0, 6), (1, 11), (0, 9), (1, 15),
        };
        foreach (var (seat, point) in places)
        {
            Place(game, seat, point);
        }

        Assert.True(game.TryMove(0, 0, 1, out var error), error);
        Assert.True(game.MustRemove);
        Assert.False(game.TryMove(0, 17, 16, out error));
        Assert.Equal("You must remove an opponent's piece first.", error);
        Assert.Equal(MorrisPiece.PlayerOne, game.Board[17]);
        Assert.Equal(MorrisPiece.None, game.Board[16]);
        Assert.Equal(0, game.CurrentTurn);
        Assert.True(game.TryRemove(0, 3, out error), error);
        Assert.Equal(1, game.CurrentTurn);
    }

    [Fact]
    public void A_piece_in_a_mill_cannot_be_removed_while_the_opponent_has_a_piece_outside_one()
    {
        var game = new NineMensMorrisGame();
        Place(game, 0, 0);
        Place(game, 1, 8);
        Place(game, 0, 1);
        Place(game, 1, 9);
        Place(game, 0, 2);
        Assert.True(game.TryRemove(0, 8, out _));
        Place(game, 1, 10);
        Place(game, 0, 3);
        Place(game, 1, 8);

        Assert.True(game.MustRemove);
        Assert.False(game.TryRemove(1, 0, out _));
        Assert.True(game.TryRemove(1, 3, out var error), error);
        Assert.Equal(MorrisPiece.None, game.Board[3]);
    }

    [Fact]
    public void Rejects_moves_before_all_pieces_are_placed_and_to_occupied_points()
    {
        var game = new NineMensMorrisGame();
        Place(game, 0, 0);
        Place(game, 1, 3);

        Assert.False(game.TryMove(0, 0, 1, out _));
        Assert.False(game.TryPlace(0, 3, out _));
        Assert.Equal(8, game.PiecesToPlace[0]);
    }

    [Fact]
    public void After_placement_a_piece_moves_to_an_adjacent_point()
    {
        var game = new NineMensMorrisGame();
        var places = new[]
        {
            (0, 0), (1, 3), (0, 2), (1, 5), (0, 4), (1, 7), (0, 8), (1, 10), (0, 12),
            (1, 14), (0, 16), (1, 18), (0, 20), (1, 22), (0, 6), (1, 11), (0, 13), (1, 15),
        };
        foreach (var (seat, point) in places)
        {
            Place(game, seat, point);
        }

        Assert.Equal(MorrisPhase.Moving, game.Phase);
        Assert.False(game.TryMove(0, 0, 23, out _));
        Assert.True(game.TryMove(0, 0, 1, out var error), error);
        Assert.Equal(MorrisPiece.None, game.Board[0]);
        Assert.Equal(MorrisPiece.PlayerOne, game.Board[1]);
    }

    [Fact]
    public void Three_repetitions_of_a_position_are_a_draw()
    {
        var game = new NineMensMorrisGame();
        Place(game, 0, 1);
        Place(game, 1, 9);
        while (game.PiecesToPlace.Sum() > 0)
        {
            var seat = game.CurrentTurn;
            var forbidden = seat == 0 ? new[] { 0, 2, 6, 7, 8 } : new[] { 0, 8, 10, 14, 15 };
            var piece = seat == 0 ? MorrisPiece.PlayerOne : MorrisPiece.PlayerTwo;
            var point = Enumerable.Range(0, 24).First(candidate =>
                !forbidden.Contains(candidate)
                && game.Board[candidate] == MorrisPiece.None
                && !Mills.Any(mill => mill.Contains(candidate)
                    && mill.All(position => position == candidate || game.Board[position] == piece)));
            Place(game, seat, point);
        }

        for (var cycle = 0; cycle < 2; cycle++)
        {
            Assert.True(game.TryMove(0, 1, 0, out var error), error);
            Assert.True(game.TryMove(1, 9, 8, out error), error);
            Assert.True(game.TryMove(0, 0, 1, out error), error);
            Assert.True(game.TryMove(1, 8, 9, out error), error);
            Assert.Equal(cycle == 1, game.IsDraw);
        }
    }

    private static void Place(NineMensMorrisGame game, int seat, int point)
    {
        Assert.True(game.TryPlace(seat, point, out var error), error);
    }
}
