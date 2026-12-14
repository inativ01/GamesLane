namespace GamesLane.Server.Games.WolfAndSheep;

public enum WolfSheepPiece
{
    None,
    Wolf,
    Sheep,
}

public enum WolfSheepSide
{
    Wolf,
    Sheep,
}

public sealed class WolfAndSheepGame : IWolfAndSheepGame
{
    private const int BoardSize = 8;
    private readonly WolfSheepPiece[] _board = new WolfSheepPiece[BoardSize * BoardSize];

    public WolfAndSheepGame()
    {
        foreach (var column in new[] { 1, 3, 5, 7 })
        {
            _board[column] = WolfSheepPiece.Sheep;
        }

        _board[7 * BoardSize + 4] = WolfSheepPiece.Wolf;
    }

    public IReadOnlyList<WolfSheepPiece> Board => _board;
    public WolfSheepSide CurrentTurn { get; private set; } = WolfSheepSide.Sheep;
    public WolfSheepSide? Winner { get; private set; }
    public bool IsOver => Winner.HasValue;

    public bool TryMove(WolfSheepSide side, int fromRow, int fromColumn, int toRow, int toColumn, out string? error)
    {
        if (IsOver)
        {
            error = "The game is over.";
            return false;
        }

        if (side != CurrentTurn)
        {
            error = "It is not your turn.";
            return false;
        }

        if (!Inside(fromRow, fromColumn) || !Inside(toRow, toColumn))
        {
            error = "That square is outside the board.";
            return false;
        }

        var from = fromRow * BoardSize + fromColumn;
        var to = toRow * BoardSize + toColumn;
        var piece = _board[from];
        if (piece != PieceFor(side))
        {
            error = "That is not your piece.";
            return false;
        }

        var rowStep = toRow - fromRow;
        var columnStep = Math.Abs(toColumn - fromColumn);
        if (columnStep != 1 || Math.Abs(rowStep) != 1
            || side == WolfSheepSide.Sheep && rowStep != 1
            || _board[to] != WolfSheepPiece.None)
        {
            error = "That move is not allowed.";
            return false;
        }

        _board[from] = WolfSheepPiece.None;
        _board[to] = piece;
        if (side == WolfSheepSide.Wolf && toRow == 0)
        {
            Winner = WolfSheepSide.Wolf;
        }
        else if (!HasLegalMove(Other(side)))
        {
            Winner = side;
        }
        else
        {
            CurrentTurn = Other(side);
        }

        error = null;
        return true;
    }

    private bool HasLegalMove(WolfSheepSide side)
    {
        for (var index = 0; index < _board.Length; index++)
        {
            if (_board[index] != PieceFor(side))
            {
                continue;
            }

            var row = index / BoardSize;
            var column = index % BoardSize;
            var rowSteps = side == WolfSheepSide.Wolf ? new[] { -1, 1 } : new[] { 1 };
            foreach (var rowStep in rowSteps)
            {
                foreach (var columnStep in new[] { -1, 1 })
                {
                    if (Inside(row + rowStep, column + columnStep)
                        && _board[(row + rowStep) * BoardSize + column + columnStep] == WolfSheepPiece.None)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool Inside(int row, int column) =>
        row is >= 0 and < BoardSize && column is >= 0 and < BoardSize;

    private static WolfSheepPiece PieceFor(WolfSheepSide side) =>
        side == WolfSheepSide.Wolf ? WolfSheepPiece.Wolf : WolfSheepPiece.Sheep;

    private static WolfSheepSide Other(WolfSheepSide side) =>
        side == WolfSheepSide.Wolf ? WolfSheepSide.Sheep : WolfSheepSide.Wolf;
}
