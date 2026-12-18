using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games;
using GamesLane.Server.Games.NineMensMorris;

namespace GamesLane.Server.Sessions;

/// <summary>
/// Public Nine Men's Morris state: the current game's, and the match (see <see cref="Match"/>): the game's number, each
/// seat's wins in seat order, the draws, and the wins that win the match.
/// </summary>
public record NineMensMorrisState(
    IReadOnlyList<MorrisPiece> Board,
    MorrisPhase Phase,
    int[] PiecesToPlace,
    int CurrentTurn,
    int? Winner,
    bool IsDraw,
    bool MustRemove,
    int QuietMoves,
    int Round,
    IReadOnlyList<int> Wins,
    int Draws,
    int Target);

/// <summary>
/// Nine Men's Morris for two seats: one game, or a match to a number of wins (see <see cref="MatchOptions"/>). Seat 0
/// plays white and seat 1 black; white moves first in odd games and black in even ones.
/// </summary>
public class NineMensMorrisSession(string id) : GameSession(id), INineMensMorrisSession
{
    private NineMensMorrisGame _game = new();
    private Match _match = new(Match.OneGameTarget);

    public override GameType Type => GameType.NineMensMorris;
    protected override int MinSeats => 2;
    protected override int MaxSeats => 2;
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) => ["White", "Black"];
    protected override bool IsGameOver => _match.IsOver;

    public bool TryPlace(string userKey, int seat, int point, [NotNullWhen(false)] out string? error) =>
        Act(userKey, seat, () => (_game.TryPlace(seat, point, out var e), e), out error);

    public bool TryMove(string userKey, int seat, int from, int to, [NotNullWhen(false)] out string? error) =>
        Act(userKey, seat, () => (_game.TryMove(seat, from, to, out var e), e), out error);

    public bool TryRemove(string userKey, int seat, int point, [NotNullWhen(false)] out string? error) =>
        Act(userKey, seat, () => (_game.TryRemove(seat, point, out var e), e), out error);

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

            _game = new NineMensMorrisGame(FirstTurn);
            return true;
        }
    }

    protected override void StartNewGame(IReadOnlyList<int> seats)
    {
        _match = MatchOptions.MatchFrom(Options);
        _game = new NineMensMorrisGame(FirstTurn);
    }

    protected override IEnumerable<int> AwaitedSeats => _game.IsOver ? [] : [_game.CurrentTurn];

    protected override object GetGameState() => new NineMensMorrisState(
        _game.Board.ToArray(), _game.Phase, _game.PiecesToPlace.ToArray(), _game.CurrentTurn,
        _game.Winner, _game.IsDraw, _game.MustRemove, _game.QuietMoves,
        _match.GameNumber, _match.Wins.ToArray(), _match.Draws, _match.Target);

    protected override IReadOnlyList<GameMoment> GetMoments() => !_game.IsOver ? []
        : _game.Winner is { } winner ? [Celebrations.WonBy($"game-{_match.GameNumber}", [0, 1], winner, "{name} wins the game", "You win the game")]
        : [Celebrations.Quiet($"game-{_match.GameNumber}", "Game drawn")];

    protected override GameResult? GetResult() => !_match.IsOver ? null
        : Celebrations.Decided(Celebrations.Alone([0, 1]), _match.Winner is { } winner ? [winner] : [], _match.Wins);

    /// <summary>
    /// The seat that moves first in the current game: white (seat 0) in odd games, black in even ones.
    /// </summary>
    private int FirstTurn => (_match.GameNumber - 1) % 2;

    /// <summary>
    /// Runs a move of <paramref name="seat"/>, which <paramref name="userKey"/> must hold, and records the game's result
    /// once it has one.
    /// </summary>
    private bool Act(string userKey, int seat, Func<(bool, string?)> move, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            (var moved, error) = move();
            if (!moved)
            {
                error ??= "That move is not allowed";
                return false;
            }

            if (_game.IsOver)
            {
                _match.Record(_game.Winner);
            }

            return true;
        }
    }
}
