using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.Mancala;

namespace GamesLane.Server.Sessions;

public record MancalaState(
    IReadOnlyList<int> Bowls,
    int CurrentTurn,
    int? Winner,
    bool IsDraw);

public class MancalaSession(string id) : GameSession(id), IMancalaSession
{
    private MancalaGame _game = new();

    public override GameType Type => GameType.Mancala;
    protected override int MinSeats => 2;
    protected override int MaxSeats => 2;
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) => ["South", "North"];
    protected override bool IsGameOver => _game.IsOver;

    public bool TrySow(string userKey, int seat, int pit, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            return _game.TrySow(seat, pit, out error);
        }
    }

    protected override void StartNewGame(IReadOnlyList<int> seats) => _game = new MancalaGame();

    protected override IEnumerable<int> AwaitedSeats => _game.IsOver ? [] : [_game.CurrentTurn];

    protected override object GetGameState() =>
        new MancalaState(_game.Bowls.ToArray(), _game.CurrentTurn, _game.Winner, _game.IsDraw);

    protected override GameResult? GetResult() => !_game.IsOver ? null
        : Celebrations.Decided(Celebrations.Alone([0, 1]), _game.Winner is { } winner ? [winner] : [], [_game.Bowls[6], _game.Bowls[13]]);
}
