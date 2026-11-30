using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.TileRummy;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A player as everyone sees them: their seat, how many tiles they hold, whether they have made their first play, and
/// their score.
/// </summary>
public record TileRummyPlayerState(int Seat, int TileCount, bool Opened, int Score);

/// <summary>
/// A set on the table: its tiles (short text, in order once valid) and whether it is valid.
/// </summary>
public record TileRummySetState(IReadOnlyList<string> Tiles, bool Valid);

/// <summary>
/// The last turn: the seat, how it ended, and how many tiles were played or drawn.
/// </summary>
public record TileRummyActionState(int Seat, TileRummyActionKind Kind, int Tiles);

/// <summary>
/// A player at the end of a round: the tiles left in their rack, what they count for, the points gained (negative for a
/// loss) and the score after the round.
/// </summary>
public record TileRummyResultPlayerState(int Seat, IReadOnlyList<string> Tiles, int Penalty, int Points, int Score);

/// <summary>
/// How a round ended: the seat that played its last tile (or null when the pool ran out and everyone passed), and the
/// players.
/// </summary>
public record TileRummyResultState(int Round, int? WinnerSeat, bool Blocked, IReadOnlyList<TileRummyResultPlayerState> Players);

/// <summary>
/// Public Tile Rummy state. <see cref="Turn"/>, <see cref="Winners"/> and the seats in the players, actions and results
/// are seats. <see cref="Table"/> holds the sets with the changes of the player to play (<see cref="Changed"/>), of which
/// <see cref="Played"/> are the tiles from their rack and <see cref="DraftValue"/> what their own new sets are worth (their
/// first play so far). <see cref="LastPlayed"/> are the tiles played in the last turn that played some.
/// <see cref="TurnEndsAt"/> is when the turn timer runs out, once known. <see cref="Actions"/> counts the turns ended, so
/// a page can tell a new one.
/// </summary>
public record TileRummyState(
    int Opening,
    int Target,
    int TurnSeconds,
    int RoundNumber,
    TileRummyPhase Phase,
    int Turn,
    IReadOnlyList<TileRummySetState> Table,
    bool Changed,
    bool CanUndo,
    IReadOnlyList<string> Played,
    int DraftValue,
    IReadOnlyList<string> LastPlayed,
    int Pool,
    IReadOnlyList<TileRummyPlayerState> Players,
    TileRummyActionState? LastAction,
    int Actions,
    DateTimeOffset? TurnEndsAt,
    TileRummyResultState? LastResult,
    IReadOnlyList<int> Winners);

/// <summary>
/// A seat's private Tile Rummy information: its tiles (in rack order, with its draft), and whether it may draw or pass.
/// </summary>
public record TileRummyHand(int Seat, IReadOnlyList<string> Tiles, bool CanDraw, bool CanPass);

/// <summary>
/// The private information of a user's seats in the game.
/// </summary>
public record TileRummyPrivateState(IReadOnlyList<TileRummyHand> Hands);

/// <summary>
/// A Tile Rummy game with the options' first play, score target and turn timer: 2 to 4 seats. The players are the game's
/// seats in seat order. The players can skip the turn of an absent player. The turn timer starts when the session first
/// sees a turn (see <see cref="GameSession.UpdateTimers"/>) and is not saved: after loading, the turn gets its full time.
/// </summary>
public class TileRummySession(string id, Action<RummyTile[]>? shuffle = null) : GameSession(id), ITileRummySession
{
    private TileRummyGame? _game;

    [NotSaved]
    private TileRummyGame? _timedGame;

    [NotSaved]
    private int _timedTurn;

    [NotSaved]
    private DateTimeOffset? _turnEndsAt;

    /// <inheritdoc />
    public override GameType Type => GameType.TileRummy;

    /// <inheritdoc />
    protected override int MinSeats => TileRummyRules.MinPlayers;

    /// <inheritdoc />
    protected override int MaxSeats => TileRummyRules.MaxPlayers;

    /// <inheritdoc />
    protected override bool IsGameOver => _game?.IsOver ?? false;

    private TileRummyGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    /// <inheritdoc />
    public bool TryMoveTile(string userKey, int seat, string? tile, int target, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(tile, out var parsed)
            ? (game.TryMove(player, parsed, target, out var e), e)
            : (false, "Unknown tile."), out error);

    /// <inheritdoc />
    public bool TryUndo(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryUndo(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryReset(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryReset(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryDraw(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryEndTurn(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryEndTurn(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryNextRound(string userKey, int round, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!IsInGame(userKey, out error))
            {
                return false;
            }

            var started = Game.TryNextRound(round, out var gameError);
            error = gameError ?? (started ? null : "The next round cannot start yet.");
            return started;
        }
    }

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats) =>
        _game = new TileRummyGame(seats.Count, TileRummyOptions.RulesFrom(Options), shuffle);

    /// <inheritdoc />
    protected override void OnRestored() => _game?.Reattach(shuffle);

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats =>
        _game is { Phase: TileRummyPhase.Playing } game ? [GameSeats[game.Turn]] : [];

    /// <inheritdoc />
    protected override bool CanSkipAwaited => _game?.Phase == TileRummyPhase.Playing;

    /// <inheritdoc />
    protected override bool TrySkipAwaited(int seat, [NotNullWhen(false)] out string? error)
    {
        var skipped = Game.TrySkip(PlayerOf(seat), out error);
        error ??= skipped ? null : "This player cannot be skipped.";
        return skipped;
    }

    /// <summary>
    /// The turn timer: a turn seen for the first time gets the options' time from <paramref name="now"/>; once it runs
    /// out, the game times the turn out and the next turn starts its time.
    /// </summary>
    protected override bool OnTimer(DateTimeOffset now)
    {
        if (_game is not { Phase: TileRummyPhase.Playing, Rules.TurnSeconds: > 0 } game)
        {
            var had = _turnEndsAt is not null;
            _turnEndsAt = null;
            return had;
        }

        if (_timedGame == game && _timedTurn == game.TurnNumber && now < _turnEndsAt)
        {
            return false;
        }

        if (_timedGame == game && _timedTurn == game.TurnNumber)
        {
            game.TimeOut();
        }

        (_timedGame, _timedTurn) = (game, game.TurnNumber);
        _turnEndsAt = game.Phase == TileRummyPhase.Playing ? now.AddSeconds(game.Rules.TurnSeconds) : null;
        return true;
    }

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        var players = Enumerable.Range(0, game.Players).ToArray();
        return new TileRummyState(
            game.Rules.Opening,
            game.Rules.Target,
            game.Rules.TurnSeconds,
            game.RoundNumber,
            game.Phase,
            SeatOf(game.Turn),
            [.. game.Table.Select(set => new TileRummySetState(Text(set), TileRummyTiles.TryArrange(set, out _, out _)))],
            game.Phase == TileRummyPhase.Playing && game.HasChanges,
            game.Phase == TileRummyPhase.Playing && game.CanUndo,
            Text(game.Played),
            game.DraftValue,
            Text(game.LastPlayed),
            game.PoolCount,
            [.. players.Select(p => new TileRummyPlayerState(SeatOf(p), game.Hand(p).Count, game.HasOpened(p), game.Scores[p]))],
            game.LastAction is { } action ? new TileRummyActionState(SeatOf(action.Player), action.Kind, action.Tiles) : null,
            game.Actions,
            _timedGame == game && _timedTurn == game.TurnNumber ? _turnEndsAt : null,
            game.LastResult is { } result
                ? new TileRummyResultState(result.Round, result.Winner is { } w ? SeatOf(w) : null, result.Blocked,
                    [.. players.Select(p => new TileRummyResultPlayerState(SeatOf(p), Text(result.Hands[p]), result.Penalties[p],
                        result.Points[p], result.Scores[p]))])
                : null,
            [.. game.Winners.Select(SeatOf)]);
    }

    /// <inheritdoc />
    protected override object? GetPrivateGameState(IReadOnlyList<int> seats)
    {
        var game = Game;
        return new TileRummyPrivateState([.. seats.Select(PlayerOf).Select(player =>
        {
            var free = game.Phase == TileRummyPhase.Playing && game.Turn == player && !game.HasChanges;
            return new TileRummyHand(SeatOf(player), Text(game.Hand(player)), free && game.PoolCount > 0, free && game.PoolCount == 0);
        })]);
    }

    private int PlayerOf(int seat) => GameSeats.ToList().IndexOf(seat);

    private int SeatOf(int player) => GameSeats[player];

    private static string[] Text(IEnumerable<RummyTile> tiles) => [.. tiles.Select(t => t.ToString())];

    private static bool TryParse(string? text, [NotNullWhen(true)] out RummyTile? tile)
    {
        try
        {
            tile = RummyTile.Parse(text ?? "");
            return true;
        }
        catch (FormatException)
        {
            tile = null;
            return false;
        }
    }

    /// <summary>
    /// Runs an action of <paramref name="seat"/>'s player, after checking that <paramref name="userKey"/> holds it in
    /// the game being played.
    /// </summary>
    private bool WithPlayer(string userKey, int seat, Func<TileRummyGame, int, (bool, string?)> action, [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            (var done, error) = action(Game, PlayerOf(seat));
            if (!done)
            {
                error ??= "Something went wrong.";
            }

            return done;
        }
    }
}
