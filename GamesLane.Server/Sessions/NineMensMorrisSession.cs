using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.NineMensMorris;

namespace GamesLane.Server.Sessions;

public record NineMensMorrisState(
    IReadOnlyList<MorrisPiece> Board,
    MorrisPhase Phase,
    int[] PiecesToPlace,
    int CurrentTurn,
    int? Winner,
    bool IsDraw,
    bool MustRemove,
    int QuietMoves);

public class NineMensMorrisSession(string id) : GameSession(id), INineMensMorrisSession
{
    private NineMensMorrisGame _game = new();

    public override GameType Type => GameType.NineMensMorris;
    protected override int MinSeats => 2;
    protected override int MaxSeats => 2;
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) => ["White", "Black"];
    protected override bool IsGameOver => _game.IsOver;

    public bool TryPlace(string userKey, int seat, int point, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            return _game.TryPlace(seat, point, out error);
        }
    }

    public bool TryMove(string userKey, int seat, int from, int to, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            return _game.TryMove(seat, from, to, out error);
        }
    }

    public bool TryRemove(string userKey, int seat, int point, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            return _game.TryRemove(seat, point, out error);
        }
    }

    protected override void StartNewGame(IReadOnlyList<int> seats) => _game = new NineMensMorrisGame();

    protected override IEnumerable<int> AwaitedSeats => _game.IsOver ? [] : [_game.CurrentTurn];

    protected override object GetGameState() => new NineMensMorrisState(
        _game.Board.ToArray(), _game.Phase, _game.PiecesToPlace.ToArray(), _game.CurrentTurn,
        _game.Winner, _game.IsDraw, _game.MustRemove, _game.QuietMoves);
}
