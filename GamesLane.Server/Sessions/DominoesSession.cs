using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.Dominoes;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A player as everyone sees them: their seat, their side (their team, or their own place in the scores), and how many
/// tiles they hold.
/// </summary>
public record DominoesPlayerState(int Seat, int Side, int TileCount);

/// <summary>
/// A side as everyone sees it: its seats (one, or a team's two) and its score.
/// </summary>
public record DominoesSideState(int Side, IReadOnlyList<int> Seats, int Score);

/// <summary>
/// The last action: the seat, what it did, the tile played and where, and the points it scored.
/// </summary>
public record DominoesActionState(int Seat, DominoesActionKind Kind, string? Tile, int Target, int Points);

/// <summary>
/// A player at the end of a round: the tiles left in their hand and their pips.
/// </summary>
public record DominoesResultPlayerState(int Seat, IReadOnlyList<string> Tiles, int Pips);

/// <summary>
/// How a round ended: the seat that played its last tile (or null when blocked), the players, and per side the points
/// gained and the score after the round.
/// </summary>
public record DominoesResultState(int Round, int? DominoSeat, bool Blocked, IReadOnlyList<DominoesResultPlayerState> Players,
    IReadOnlyList<int> Points, IReadOnlyList<int> Scores);

/// <summary>
/// Public dominoes state. <see cref="Turn"/>, <see cref="Winners"/> and the seats in the players, sides and actions
/// are seats; <see cref="Line"/> holds the line's tiles from left to right, in the direction laid (e.g. "6-3", "3-3",
/// "3-1"). <see cref="Actions"/> counts the actions, so a page can tell a new one.
/// </summary>
public record DominoesState(
    DominoesStyle Style,
    bool Teams,
    int Target,
    int RoundNumber,
    DominoesPhase Phase,
    int Turn,
    bool HasDrawn,
    IReadOnlyList<string> Line,
    int? Spinner,
    IReadOnlyList<string> North,
    IReadOnlyList<string> South,
    DominoesBoard Board,
    int OpenEndSum,
    int Boneyard,
    IReadOnlyList<DominoesPlayerState> Players,
    IReadOnlyList<DominoesSideState> SideScores,
    DominoesActionState? LastAction,
    int Actions,
    DominoesResultState? LastResult,
    IReadOnlyList<int> Winners);

/// <summary>
/// A legal play of a seat: a tile and its target end.
/// </summary>
public record DominoesMoveState(string Tile, int Target);

/// <summary>
/// A seat's private dominoes information: its tiles (in hand order), the plays it may make now, whether it may draw or
/// pass, and the tiles it drew while they are marked (see <see cref="Games.DrawnCards{T}"/>).
/// </summary>
public record DominoesHand(int Seat, IReadOnlyList<string> Tiles, IReadOnlyList<DominoesMoveState> Moves, bool CanDraw, bool CanPass,
    IReadOnlyList<string> Drawn);

/// <summary>
/// The private information of a user's seats in the game.
/// </summary>
public record DominoesPrivateState(IReadOnlyList<DominoesHand> Hands);

/// <summary>
/// A dominoes game with the options' style, teams, score target, set and spinner. The players are the game's seats in
/// seat order. The players can skip the turn of an absent player.
/// </summary>
public class DominoesSession(string id, Action<Tile[]>? shuffle = null) : GameSession(id), IDominoesSession
{
    private DominoesGame? _game;

    /// <inheritdoc />
    public override GameType Type => GameType.Dominoes;

    /// <inheritdoc />
    protected override int MinSeats => DominoesRules.MinPlayers;

    /// <inheritdoc />
    protected override int MaxSeats => DominoesRules.MaximumPlayers;

    /// <inheritdoc />
    protected override int SeatLimitFor(IReadOnlyDictionary<string, string> options) => DominoesOptions.RulesFrom(options).MaxPlayers;

    /// <summary>With teams, the 4 seats around the table, partners across (North and South, East and West).</summary>
    protected override IReadOnlyList<string> SeatNamesFor(IReadOnlyDictionary<string, string> options) =>
        DominoesOptions.RulesFrom(options).Teams ? CompassSeats : [];

    /// <inheritdoc />
    protected override bool IsGameOver => _game?.IsOver ?? false;

    private DominoesGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    /// <inheritdoc />
    public bool TryPlayTile(string userKey, int seat, string? tile, int target, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) =>
        {
            if (!TryParse(tile, out var parsed))
            {
                return (false, "Unknown tile");
            }

            return game.TryPlay(player, parsed, target, out var e)
                ? (true, null)
                : (false, e);
        }, out error);

    /// <inheritdoc />
    public bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryDraw(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryPass(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryPass(player, out var e), e), out error);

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
            error = gameError ?? (started ? null : "The next round cannot start yet");
            return started;
        }
    }

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats) =>
        _game = new DominoesGame(seats.Count, DominoesOptions.RulesFrom(Options), shuffle);

    /// <inheritdoc />
    protected override void OnRestored() => _game?.Reattach(shuffle);

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats =>
        _game is { Phase: DominoesPhase.Playing } game ? [GameSeats[game.Turn]] : [];

    /// <inheritdoc />
    protected override bool CanSkipAwaited => _game?.Phase == DominoesPhase.Playing;

    /// <inheritdoc />
    protected override bool TrySkipAwaited(int seat, [NotNullWhen(false)] out string? error)
    {
        var skipped = Game.TrySkip(PlayerOf(seat), out error);
        error ??= skipped ? null : "This player cannot be skipped";
        return skipped;
    }

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments()
    {
        if (_game is not { Phase: DominoesPhase.RoundOver, LastResult: { } result } game)
        {
            return [];
        }

        var key = $"round-{result.Round}";
        var sides = Sides(game);
        var scorer = Enumerable.Range(0, sides.Count).Where(side => result.Points[side] > 0).ToArray();
        var values = new Dictionary<string, int> { ["points"] = scorer.Length == 1 ? result.Points[scorer[0]] : 0 };
        if (result.Domino is { } domino)
        {
            return [Celebrations.Won(key, sides, [game.SideOf(domino)], "Domino! {name} scores {points}", "Domino! You score {points}",
                values, [SeatOf(domino)])];
        }

        return scorer.Length == 1
            ? [Celebrations.Won(key, sides, scorer, "Blocked: {name} scores {points}", "Blocked: you score {points}", values)]
            : [Celebrations.Quiet(key, "Blocked: nobody scores")];
    }

    /// <inheritdoc />
    protected override GameResult? GetResult() =>
        _game is { IsOver: true } game ? Celebrations.Ranked(Sides(game), game.Scores) : null;

    /// <summary>
    /// The seats of each side (a player, or a team), by side.
    /// </summary>
    private IReadOnlyList<IReadOnlyList<int>> Sides(DominoesGame game) =>
        [.. Enumerable.Range(0, game.Sides).Select(side => (IReadOnlyList<int>)[.. Enumerable.Range(0, GameSeats.Count)
            .Where(p => game.SideOf(p) == side).Select(SeatOf)])];

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        var players = Enumerable.Range(0, game.Players).ToArray();
        return new DominoesState(
            game.Rules.Style,
            game.HasTeams,
            game.Rules.Target,
            game.RoundNumber,
            game.Phase,
            SeatOf(game.Turn),
            game.HasDrawn,
            Text(game.Line),
            game.Spinner,
            Text(game.North),
            Text(game.South),
            DominoesLayout.Create(game.Line, game.Spinner, game.North, game.South),
            game.OpenEndSum,
            game.BoneyardCount,
            [.. players.Select(p => new DominoesPlayerState(SeatOf(p), game.SideOf(p), game.Hand(p).Count))],
            [.. Enumerable.Range(0, game.Sides).Select(s => new DominoesSideState(s,
                [.. players.Where(p => game.SideOf(p) == s).Select(SeatOf)], game.Scores[s]))],
            game.LastAction is { } action
                ? new DominoesActionState(SeatOf(action.Player), action.Kind, action.Tile?.ToString(), action.Target, action.Points)
                : null,
            game.Actions,
            game.LastResult is { } result
                ? new DominoesResultState(result.Round, result.Domino is { } d ? SeatOf(d) : null, result.Blocked,
                    [.. players.Select(p => new DominoesResultPlayerState(SeatOf(p), Text(result.Hands[p]), result.Pips[p]))],
                    result.Points, result.Scores)
                : null,
            [.. game.Winners]);
    }

    /// <inheritdoc />
    protected override object? GetPrivateGameState(IReadOnlyList<int> seats)
    {
        var game = Game;
        return new DominoesPrivateState([.. seats.Select(PlayerOf).Select(player => new DominoesHand(
            SeatOf(player),
            Text(game.Hand(player)),
            [.. game.Moves(player).Select(m => new DominoesMoveState(m.Tile.ToString(), m.Target))],
            game.CanDraw(player),
            game.CanPass(player),
            Text(game.DrawnTiles(player))))]);
    }

    private int PlayerOf(int seat) => GameSeats.ToList().IndexOf(seat);

    private int SeatOf(int player) => GameSeats[player];

    private static string[] Text<T>(IEnumerable<T> tiles) where T : notnull => [.. tiles.Select(t => t.ToString()!)];

    private static bool TryParse(string? text, [NotNullWhen(true)] out Tile? tile)
    {
        try
        {
            tile = Tile.Parse(text ?? "");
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
    private bool WithPlayer(string userKey, int seat, Func<DominoesGame, int, (bool, string?)> action, [NotNullWhen(false)] out string? error)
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
                error ??= "Something went wrong";
            }

            return done;
        }
    }
}
