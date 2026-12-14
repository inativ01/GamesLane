using GamesLane.Server.Games.WolfAndSheep;

namespace GamesLane.Server.Tests;

public class WolfAndSheepGameTests
{
    [Fact]
    public void Sheep_move_first_and_each_side_moves_diagonally()
    {
        var game = new WolfAndSheepGame();

        Assert.Equal(WolfSheepPiece.Sheep, game.Board[1]);
        Assert.Equal(WolfSheepPiece.Wolf, game.Board[60]);
        Assert.True(game.TryMove(WolfSheepSide.Sheep, 0, 1, 1, 0, out var error), error);
        Assert.Equal(WolfSheepSide.Wolf, game.CurrentTurn);
        Assert.True(game.TryMove(WolfSheepSide.Wolf, 7, 4, 6, 3, out error), error);
        Assert.Equal(WolfSheepSide.Sheep, game.CurrentTurn);
    }

    [Fact]
    public void Rejects_backward_occupied_and_non_diagonal_moves()
    {
        var game = new WolfAndSheepGame();

        Assert.False(game.TryMove(WolfSheepSide.Sheep, 0, 1, 1, 1, out _));
        Assert.True(game.TryMove(WolfSheepSide.Sheep, 0, 1, 1, 0, out _));
        Assert.True(game.TryMove(WolfSheepSide.Wolf, 7, 4, 6, 3, out _));
        Assert.False(game.TryMove(WolfSheepSide.Sheep, 1, 0, 0, 1, out _));
        Assert.False(game.TryMove(WolfSheepSide.Sheep, 1, 0, 2, 0, out _));
        Assert.False(game.TryMove(WolfSheepSide.Sheep, 0, 3, 1, 0, out _));
    }

    [Fact]
    public void Wolf_wins_on_reaching_the_sheep_starting_edge()
    {
        var game = new WolfAndSheepGame();
        var path = new[] { (6, 3), (5, 2), (4, 1), (3, 0), (2, 1), (1, 2), (0, 3) };
        var wolfRow = 7;
        var wolfColumn = 4;

        foreach (var (toRow, toColumn) in path)
        {
            var sheepMove = Enumerable.Range(0, game.Board.Count)
                .Where(index => game.Board[index] == WolfSheepPiece.Sheep)
                .SelectMany(index =>
                {
                    var row = index / 8;
                    var column = index % 8;
                    return new[] { column - 1, column + 1 }
                        .Where(nextColumn => row < 7 && nextColumn is >= 0 and < 8)
                        .Select(nextColumn => (fromRow: row, fromColumn: column, toRow: row + 1, toColumn: nextColumn));
                })
                .First(move => game.Board[move.toRow * 8 + move.toColumn] == WolfSheepPiece.None
                    && (move.toRow, move.toColumn) != (toRow, toColumn));

            Assert.True(game.TryMove(WolfSheepSide.Sheep, sheepMove.fromRow, sheepMove.fromColumn, sheepMove.toRow, sheepMove.toColumn, out var error), error);
            Assert.True(game.TryMove(WolfSheepSide.Wolf, wolfRow, wolfColumn, toRow, toColumn, out error), error);
            wolfRow = toRow;
            wolfColumn = toColumn;
        }

        Assert.Equal(WolfSheepSide.Wolf, game.Winner);
        Assert.True(game.IsOver);
    }
}
