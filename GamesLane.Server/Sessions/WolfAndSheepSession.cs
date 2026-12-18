using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games;
using GamesLane.Server.Games.WolfAndSheep;

namespace GamesLane.Server.Sessions;

/// <summary>
/// Public Wolf and Sheep state: the current game's board, whose turn it is and its winner, the seat playing the wolf in
/// it, and the match (see <see cref="Match"/>): the game's number, each seat's wins in seat order, and the wins that win
/// the match.
/// </summary>
public record WolfAndSheepState(
    IReadOnlyList<WolfSheepPiece> Board,
    WolfSheepSide CurrentTurn,
    WolfSheepSide? Winner,
    int WolfSeat,
    int Round,
    IReadOnlyList<int> Wins,
    int Target);

/// <summary>
/// Wolf and Sheep for two seats: one game, or a match to a number of wins (see <see cref="MatchOptions"/>), in which the
/// players change sides after each game. Seat 0 plays the wolf in the first game.
/// </summary>
public class WolfAndSheepSession(string id) : GameSession(id), IWolfAndSheepSession
{
    private WolfAndSheepGame _game = new();
    private Match _match = new(Match.OneGameTarget);

    public override GameType Type => GameType.WolfAndSheep;
    protected override int MinSeats => 2;
    protected override int MaxSeats => 2;
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) => ["Wolf", "Sheep"];
    protected override bool IsGameOver => _match.IsOver;

    public bool TryMove(
        string userKey,
        int seat,
        int fromRow,
        int fromColumn,
        int toRow,
        int toColumn,
        [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            var moved = _game.TryMove(SideOf(seat), fromRow, fromColumn, toRow, toColumn, out error);
            if (moved && _game.Winner is { } winner)
            {
                _match.Record(SeatOf(winner));
            }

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

            _game = new WolfAndSheepGame();
            return true;
        }
    }

    protected override void StartNewGame(IReadOnlyList<int> seats)
    {
        _match = MatchOptions.MatchFrom(Options);
        _game = new WolfAndSheepGame();
    }

    protected override IEnumerable<int> AwaitedSeats => _game.IsOver ? [] : [SeatOf(_game.CurrentTurn)];

    protected override object GetGameState() =>
        new WolfAndSheepState(_game.Board.ToArray(), _game.CurrentTurn, _game.Winner, WolfSeat, _match.GameNumber, _match.Wins.ToArray(),
            _match.Target);

    protected override IReadOnlyList<GameMoment> GetMoments() => _game.Winner is not { } winner ? []
        : [Celebrations.WonBy($"game-{_match.GameNumber}", [0, 1], SeatOf(winner),
            winner == WolfSheepSide.Wolf ? "{name} wins as the wolf" : "{name} wins as the sheep",
            winner == WolfSheepSide.Wolf ? "You win as the wolf" : "You win as the sheep")];

    protected override GameResult? GetResult() => !_match.IsOver ? null
        : Celebrations.Decided(Celebrations.Alone([0, 1]), _match.Winner is { } winner ? [winner] : [], _match.Wins);

    /// <summary>
    /// The seat playing the wolf in the current game: seat 0 in odd games, seat 1 in even ones.
    /// </summary>
    private int WolfSeat => (_match.GameNumber - 1) % 2;

    private WolfSheepSide SideOf(int seat) => seat == WolfSeat ? WolfSheepSide.Wolf : WolfSheepSide.Sheep;

    private int SeatOf(WolfSheepSide side) => side == WolfSheepSide.Wolf ? WolfSeat : 1 - WolfSeat;
}
