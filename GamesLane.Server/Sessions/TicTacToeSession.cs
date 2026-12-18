using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games;
using GamesLane.Server.Games.TicTacToe;

namespace GamesLane.Server.Sessions;

/// <summary>
/// Public tic-tac-toe state: the current round's board, and the wins of each seat (in seat order) and draws so far.
/// Seat 0 plays X, seat 1 plays O. <see cref="Target"/> is the wins that win the match (see <see cref="Match"/>).
/// </summary>
public record TicTacToeState(
    int Round,
    IReadOnlyList<Mark> Board,
    Mark CurrentTurn,
    Mark Winner,
    bool IsDraw,
    IReadOnlyList<int> Scores,
    int Draws,
    int Target);

/// <summary>
/// A tic-tac-toe match for two seats that continues round after round, keeping score: one round, until a player has
/// won the number of rounds chosen, or endless (see <see cref="MatchOptions"/>).
/// Seat 0 plays X, seat 1 plays O. X starts the odd rounds and O the even ones.
/// </summary>
public class TicTacToeSession(string id) : GameSession(id), ITicTacToeSession
{
    private TicTacToeGame _game = new();
    private Match _match = new(Match.EndlessTarget);

    /// <inheritdoc />
    public override GameType Type => GameType.TicTacToe;

    /// <inheritdoc />
    protected override int MinSeats => 2;

    /// <inheritdoc />
    protected override int MaxSeats => 2;

    /// <inheritdoc />
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) => ["X", "O"];

    /// <inheritdoc />
    protected override bool IsGameOver => _match.IsOver;

    /// <inheritdoc />
    public bool TryMove(string userKey, int seat, int cell, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            var moved = _game.TryMove(MarkFor(seat), cell, out var moveError);
            if (moved && _game.IsOver)
            {
                _match.Record(_game.Winner == Mark.None ? null : SeatOf(_game.Winner));
            }

            error = moveError ?? (moved ? null : "That move is not allowed");
            return moved;
        }
    }

    /// <inheritdoc />
    public bool TryNextRound(string userKey, int round, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!IsInGame(userKey, out error))
            {
                return false;
            }

            if (round != _match.GameNumber)
            {
                return true;
            }

            if (!_match.TryNext(out error))
            {
                return false;
            }

            _game = new TicTacToeGame(FirstTurnOf(_match.GameNumber));
            return true;
        }
    }

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats)
    {
        _match = MatchOptions.MatchFrom(Options);
        _game = new TicTacToeGame(FirstTurnOf(_match.GameNumber));
    }

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats => _game.IsOver ? [] : [_game.CurrentTurn == Mark.X ? 0 : 1];

    /// <inheritdoc />
    protected override object GetGameState() => new TicTacToeState(
        _match.GameNumber, _game.Board.ToArray(), _game.CurrentTurn, _game.Winner, _game.IsDraw, _match.Wins.ToArray(), _match.Draws,
        _match.Target);

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments() => !_game.IsOver ? []
        : _game.Winner == Mark.None ? [Celebrations.Quiet($"round-{_match.GameNumber}", "Round {n} is a draw", values: new Dictionary<string, int> { ["n"] = _match.GameNumber })]
        : [Celebrations.WonBy($"round-{_match.GameNumber}", [0, 1], SeatOf(_game.Winner), "{name} wins the round", "You win the round")];

    /// <inheritdoc />
    protected override GameResult? GetResult() => !_match.IsOver ? null
        : Celebrations.Decided(Celebrations.Alone([0, 1]), _match.Winner is { } winner ? [winner] : [], _match.Wins);

    /// <summary>
    /// The mark played by <paramref name="seat"/>: X for seat 0, O for seat 1.
    /// </summary>
    private static Mark MarkFor(int seat) => seat == 0 ? Mark.X : Mark.O;

    /// <summary>
    /// The seat that plays <paramref name="mark"/>.
    /// </summary>
    private static int SeatOf(Mark mark) => mark == Mark.X ? 0 : 1;

    /// <summary>
    /// The mark that moves first in <paramref name="round"/>: X in odd rounds, O in even rounds.
    /// </summary>
    private static Mark FirstTurnOf(int round) => round % 2 == 1 ? Mark.X : Mark.O;
}
