namespace GamesLane.Server.Games.NineMensMorris;

public enum MorrisPhase
{
    Placing,
    Moving,
}

public enum MorrisPiece
{
    None,
    PlayerOne,
    PlayerTwo,
}

/// <summary>
/// Nine Men's Morris for players 0 (white) and 1 (black); <paramref name="firstTurn"/> moves first.
/// </summary>
public sealed class NineMensMorrisGame(int firstTurn = 0) : INineMensMorrisGame
{
    private static readonly int[][] Mills =
    [
        [0, 1, 2], [2, 3, 4], [4, 5, 6], [6, 7, 0],
        [8, 9, 10], [10, 11, 12], [12, 13, 14], [14, 15, 8],
        [16, 17, 18], [18, 19, 20], [20, 21, 22], [22, 23, 16],
        [1, 9, 17], [3, 11, 19], [5, 13, 21], [7, 15, 23],
    ];

    private static readonly int[][] Adjacent =
    [
        [1, 7], [0, 2, 9], [1, 3], [2, 4, 11], [3, 5], [4, 6, 13], [5, 7], [6, 0, 15],
        [9, 15], [8, 10, 1, 17], [9, 11], [10, 12, 3, 19], [11, 13], [12, 14, 5, 21], [13, 15], [14, 8, 7, 23],
        [17, 23], [16, 18, 9], [17, 19], [18, 20, 11], [19, 21], [20, 22, 13], [21, 23], [22, 16, 15],
    ];

    private readonly MorrisPiece[] _board = new MorrisPiece[24];
    private readonly int[] _piecesToPlace = [9, 9];
    private readonly Dictionary<string, int> _positions = [];
    private int _quietMoves;
    private bool _mustRemove;

    public int CurrentTurn { get; private set; } = firstTurn is 0 or 1
        ? firstTurn
        : throw new ArgumentOutOfRangeException(nameof(firstTurn), "The first turn must be player 0 or 1.");
    public MorrisPhase Phase { get; private set; } = MorrisPhase.Placing;
    public IReadOnlyList<int> PiecesToPlace => _piecesToPlace;
    public IReadOnlyList<MorrisPiece> Board => _board;
    public int? Winner { get; private set; }
    public bool IsDraw { get; private set; }
    public bool IsOver => Winner.HasValue || IsDraw;
    public bool MustRemove => _mustRemove;
    public int QuietMoves => _quietMoves;

    public bool TryPlace(int seat, int point, out string? error)
    {
        if (!CanAct(seat, out error))
        {
            return false;
        }

        if (_mustRemove)
        {
            error = "You must remove an opponent's piece first";
            return false;
        }

        if (Phase != MorrisPhase.Placing || _piecesToPlace[seat] == 0)
        {
            error = "You cannot place a piece now";
            return false;
        }

        if (!IsPoint(point) || _board[point] != MorrisPiece.None)
        {
            error = "That point is not empty";
            return false;
        }

        _board[point] = PieceFor(seat);
        _piecesToPlace[seat]--;
        if (FormsMill(point, seat))
        {
            _mustRemove = true;
        }
        else
        {
            FinishTurn(captured: false);
        }

        error = null;
        return true;
    }

    public bool TryMove(int seat, int from, int to, out string? error)
    {
        if (!CanAct(seat, out error))
        {
            return false;
        }

        if (_mustRemove)
        {
            error = "You must remove an opponent's piece first";
            return false;
        }

        if (Phase != MorrisPhase.Moving)
        {
            error = "You must place all your pieces first";
            return false;
        }

        if (!IsPoint(from) || _board[from] != PieceFor(seat))
        {
            error = "That is not your piece";
            return false;
        }

        if (!IsPoint(to) || _board[to] != MorrisPiece.None)
        {
            error = "That point is not empty";
            return false;
        }

        var pieces = _board.Count(piece => piece == PieceFor(seat));
        if (pieces > 3 && !Adjacent[from].Contains(to))
        {
            error = "You can only move to an adjacent point";
            return false;
        }

        _board[from] = MorrisPiece.None;
        _board[to] = PieceFor(seat);
        if (FormsMill(to, seat))
        {
            _mustRemove = true;
        }
        else
        {
            FinishTurn(captured: false);
        }

        error = null;
        return true;
    }

    public bool TryRemove(int seat, int point, out string? error)
    {
        if (!CanAct(seat, out error))
        {
            return false;
        }

        var opponent = 1 - seat;
        if (!_mustRemove)
        {
            error = "You have not formed a mill";
            return false;
        }

        if (!IsPoint(point) || _board[point] != PieceFor(opponent))
        {
            error = "That is not an opponent's piece";
            return false;
        }

        if (InMill(point, opponent) && HasPieceOutsideMills(opponent))
        {
            error = "You cannot remove a piece in a mill while another piece is outside a mill";
            return false;
        }

        _board[point] = MorrisPiece.None;
        _mustRemove = false;
        FinishTurn(captured: true);
        error = null;
        return true;
    }

    private bool CanAct(int seat, out string? error)
    {
        if (IsOver)
        {
            error = "The game is over";
            return false;
        }

        if (seat != CurrentTurn)
        {
            error = "It is not your turn";
            return false;
        }

        error = null;
        return true;
    }

    private void FinishTurn(bool captured)
    {
        var wasMoving = Phase == MorrisPhase.Moving;
        if (Phase == MorrisPhase.Placing && _piecesToPlace.All(count => count == 0))
        {
            Phase = MorrisPhase.Moving;
        }

        if (wasMoving)
        {
            _quietMoves = captured ? 0 : _quietMoves + 1;
        }

        var previousTurn = CurrentTurn;
        CurrentTurn = 1 - CurrentTurn;

        if (Phase == MorrisPhase.Moving)
        {
            if (_board.Count(piece => piece == PieceFor(CurrentTurn)) < 3 || !HasLegalMove(CurrentTurn))
            {
                Winner = previousTurn;
                return;
            }

            var position = PositionKey();
            var repetitions = _positions.GetValueOrDefault(position) + 1;
            _positions[position] = repetitions;
            if (repetitions >= 3)
            {
                IsDraw = true;
            }
            else if (_quietMoves >= 50)
            {
                IsDraw = true;
            }
        }
    }

    private bool HasLegalMove(int seat)
    {
        var pieceCount = _board.Count(piece => piece == PieceFor(seat));
        var pieces = _board.Select((piece, point) => (piece, point))
            .Where(item => item.piece == PieceFor(seat))
            .Select(item => item.point);
        return pieces.Any(from => pieceCount == 3
            ? _board.Contains(MorrisPiece.None)
            : Adjacent[from].Any(to => _board[to] == MorrisPiece.None));
    }

    private bool FormsMill(int point, int seat) =>
        Mills.Any(mill => mill.Contains(point) && mill.All(position => _board[position] == PieceFor(seat)));

    private bool InMill(int point, int seat) => FormsMill(point, seat);

    private bool HasPieceOutsideMills(int seat) =>
        _board.Select((piece, point) => (piece, point))
            .Any(item => item.piece == PieceFor(seat) && !InMill(item.point, seat));

    private string PositionKey() => $"{CurrentTurn}:{string.Concat(_board.Select(piece => (char)('0' + (int)piece)))}";

    private static bool IsPoint(int point) => point is >= 0 and < 24;

    private static MorrisPiece PieceFor(int seat) => seat == 0 ? MorrisPiece.PlayerOne : MorrisPiece.PlayerTwo;
}
