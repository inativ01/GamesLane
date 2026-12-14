using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.WolfAndSheep;

namespace GamesLane.Server.Sessions;

public record WolfAndSheepState(
    IReadOnlyList<WolfSheepPiece> Board,
    WolfSheepSide CurrentTurn,
    WolfSheepSide? Winner);

public class WolfAndSheepSession(string id) : GameSession(id), IWolfAndSheepSession
{
    private WolfAndSheepGame _game = new();

    public override GameType Type => GameType.WolfAndSheep;
    protected override int MinSeats => 2;
    protected override int MaxSeats => 2;
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) => ["Wolf", "Sheep"];
    protected override bool IsGameOver => _game.IsOver;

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

            var side = seat == 0 ? WolfSheepSide.Wolf : WolfSheepSide.Sheep;
            return _game.TryMove(side, fromRow, fromColumn, toRow, toColumn, out error);
        }
    }

    protected override void StartNewGame(IReadOnlyList<int> seats) => _game = new WolfAndSheepGame();

    protected override IEnumerable<int> AwaitedSeats => _game.IsOver ? [] : [_game.CurrentTurn == WolfSheepSide.Wolf ? 0 : 1];

    protected override object GetGameState() =>
        new WolfAndSheepState(_game.Board.ToArray(), _game.CurrentTurn, _game.Winner);
}
