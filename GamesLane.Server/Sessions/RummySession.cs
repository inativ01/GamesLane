using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.Rummy;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A player as everyone sees them: their seat, how many cards they hold, whether they have made their first play, and
/// their score.
/// </summary>
public record RummyPlayerState(int Seat, int CardCount, bool Opened, int Score);

/// <summary>
/// A set on the table: its cards (short text, in order once valid) and whether it is valid.
/// </summary>
public record RummySetState(IReadOnlyList<string> Cards, bool Valid);

/// <summary>
/// The last turn: the seat, how it ended, how many cards were played (or drawn, when it drew), the card discarded, and the
/// cards taken when it timed out.
/// </summary>
public record RummyActionState(int Seat, RummyActionKind Kind, int Cards, string? Discard, int Drawn = 0);

/// <summary>
/// A player at the end of a round: the cards left in their hand, what they count for, the points gained (negative for
/// a loss) and the score after the round.
/// </summary>
public record RummyResultPlayerState(int Seat, IReadOnlyList<string> Cards, int Penalty, int Points, int Score);

/// <summary>
/// How a round ended: the seat that went out (or null when the cards ran out), and the players.
/// </summary>
public record RummyResultState(int Round, int? WinnerSeat, bool Blocked, IReadOnlyList<RummyResultPlayerState> Players);

/// <summary>
/// Public Rummy state. <see cref="Tiles"/> tells whether the cards are shown as tiles, and <see cref="Values"/> what the
/// face cards count for, and so whether a tile shows them as letters or numbers. <see cref="Turn"/>,
/// <see cref="Winners"/> and the seats in the players, actions and results are seats. <see cref="Table"/> holds the sets
/// with the changes of the player to play (<see cref="Changed"/>), of which <see cref="Played"/> are the cards from
/// their hand and <see cref="DraftValue"/> what their own new sets are worth (their first play so far). <see cref="LastPlayed"/> are the cards played in the last turn that played some.
/// <see cref="Discard"/> is the discard pile's top card (Classic), <see cref="HasDrawn"/> whether the player to play has
/// drawn, and <see cref="TookDiscard"/> the card they took from the discard pile, if they did. <see cref="Target"/> is
/// null for a single round. <see cref="TurnEndsAt"/> is when the turn timer runs out, once known; while it is paused
/// (the player to play is disconnected), <see cref="TurnPausedSeconds"/> holds the seconds left instead.
/// <see cref="Actions"/> counts the turns ended and the draws, so a page can tell a new one.
/// </summary>
public record RummyState(
    RummyStyle Style,
    bool Tiles,
    RummyValues Values,
    int Opening,
    bool OpeningRequiresRun,
    int? Target,
    int TurnSeconds,
    int RoundNumber,
    RummyPhase Phase,
    int Turn,
    bool HasDrawn,
    string? TookDiscard,
    IReadOnlyList<RummySetState> Table,
    bool Changed,
    bool CanUndo,
    IReadOnlyList<string> Played,
    int DraftValue,
    IReadOnlyList<string> LastPlayed,
    int Deck,
    string? Discard,
    int DiscardCount,
    IReadOnlyList<RummyPlayerState> Players,
    RummyActionState? LastAction,
    int Actions,
    DateTimeOffset? TurnEndsAt,
    int? TurnPausedSeconds,
    RummyResultState? LastResult,
    IReadOnlyList<int> Winners);

/// <summary>
/// A seat's private Rummy information: its cards (in hand order, with its draft), the cards it drew or took (see
/// <see cref="Games.DrawnCards{T}"/>), and what it may do now: draw from the deck, take the discard pile's top card (Classic), pass (Tile style, the
/// deck empty), discard (Classic) or end its turn.
/// </summary>
public record RummyHand(
    int Seat,
    IReadOnlyList<string> Cards,
    bool CanDraw,
    bool CanTakeDiscard,
    bool CanPass,
    bool CanDiscard,
    bool CanEndTurn,
    IReadOnlyList<string> Drawn);

/// <summary>
/// The private information of a user's seats in the game.
/// </summary>
public record RummyPrivateState(IReadOnlyList<RummyHand> Hands);

/// <summary>
/// A game of Tile Rummy or Classic Rummy (its style, from the game type) with the options' cards, jokers, first play and
/// run requirement, card values, game end and turn timer: 2 to 4 seats in Tile Rummy, 2 to 6 in Classic Rummy (fewer
/// when the cards are not enough). The players are the game's seats in seat order.
/// An absent player's turn cannot be skipped: the players wait for them or end the game. The turn timer starts when the
/// session first sees a turn (see <see cref="GameSession.UpdateTimers"/>), pauses while the player to play is
/// disconnected (from when they lost their connection) and goes on with the time left once they are back. It is not
/// saved: after loading, the turn gets its full time.
/// </summary>
public class RummySession(string id, Action<RummyCard[]>? shuffle = null, RummyStyle style = RummyStyle.Tile) : GameSession(id), IRummySession
{
    [NotSaved]
    private readonly RummyStyle _style = style;

    private RummyGame? _game;

    [NotSaved]
    private RummyGame? _timedGame;

    [NotSaved]
    private int _timedTurn;

    [NotSaved]
    private DateTimeOffset? _turnEndsAt;

    [NotSaved]
    private TimeSpan? _pausedLeft;

    /// <inheritdoc />
    public override GameType Type => _style == RummyStyle.Tile ? GameType.TileRummy : GameType.ClassicRummy;

    /// <inheritdoc />
    protected override int MinSeats => RummyRules.MinPlayers;

    /// <inheritdoc />
    protected override int MaxSeats => RummyRules.For(_style).MaxPlayers;

    /// <inheritdoc />
    protected override int SeatLimitFor(IReadOnlyDictionary<string, string> options) => RummyOptions.RulesFrom(_style, options).MaxPlayers;

    /// <inheritdoc />
    protected override bool IsGameOver => _game?.IsOver ?? false;

    private RummyGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    /// <inheritdoc />
    public bool TryMoveCard(string userKey, int seat, string? card, int target, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(card, out var parsed)
            ? (game.TryMove(player, parsed, target, out var e), e)
            : (false, "Unknown card"), out error);

    /// <inheritdoc />
    public bool TryUndo(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryUndo(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryReset(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryReset(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryDraw(string userKey, int seat, bool fromDiscard, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryDraw(player, fromDiscard, out var e), e), out error);

    /// <inheritdoc />
    public bool TryDiscard(string userKey, int seat, string? card, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(card, out var parsed)
            ? (game.TryDiscard(player, parsed, out var e), e)
            : (false, "Unknown card"), out error);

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
            error = gameError ?? (started ? null : "The next round cannot start yet");
            return started;
        }
    }

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats) =>
        _game = new RummyGame(seats.Count, RummyOptions.RulesFrom(_style, Options), shuffle);

    /// <inheritdoc />
    protected override void OnRestored() => _game?.Reattach(shuffle);

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats =>
        _game is { Phase: RummyPhase.Playing } game ? [GameSeats[game.Turn]] : [];

    /// <summary>
    /// The turn timer: a turn seen for the first time gets the options' time from <paramref name="now"/>. While the player
    /// to play is disconnected it is paused, keeping the time that was left when they lost their connection, and once they
    /// are back it goes on from <paramref name="now"/> with that time. Once it runs out, the game times the turn out and
    /// the next turn starts its time.
    /// </summary>
    protected override bool OnTimer(DateTimeOffset now)
    {
        if (_game is not { Phase: RummyPhase.Playing, Rules.TurnSeconds: > 0 } game)
        {
            var had = _turnEndsAt is not null || _pausedLeft is not null;
            (_turnEndsAt, _pausedLeft) = (null, null);
            return had;
        }

        if (_timedGame == game && _timedTurn == game.TurnNumber)
        {
            var seat = GameSeats[game.Turn];
            if (_pausedLeft is { } left)
            {
                if (IsAbsent(seat))
                {
                    return false;
                }

                (_turnEndsAt, _pausedLeft) = (now + left, null);
                return true;
            }

            if (IsAbsent(seat) && (DisconnectedSince(seat) ?? now) is var since && since < _turnEndsAt)
            {
                (_pausedLeft, _turnEndsAt) = (_turnEndsAt - since, null);
                return true;
            }

            if (now < _turnEndsAt)
            {
                return false;
            }

            game.TimeOut();
        }

        (_timedGame, _timedTurn) = (game, game.TurnNumber);
        var time = TimeSpan.FromSeconds(game.Rules.TurnSeconds);
        var paused = game.Phase == RummyPhase.Playing && IsAbsent(GameSeats[game.Turn]);
        _turnEndsAt = game.Phase == RummyPhase.Playing && !paused ? now + time : null;
        _pausedLeft = paused ? time : null;
        return true;
    }

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments()
    {
        if (_game is not { Phase: RummyPhase.RoundOver, LastResult: { } result })
        {
            return [];
        }

        var key = $"round-{result.Round}";
        var seats = GameSeats.ToArray();
        if (result.Winner is { } winner)
        {
            return [Celebrations.WonBy(key, seats, seats[winner], "Rummy! {name} gains {points}", "Rummy! You gain {points}",
                new Dictionary<string, int> { ["points"] = result.Points[winner] })];
        }

        var lowest = Enumerable.Range(0, seats.Length).Where(p => result.Penalties[p] == result.Penalties.Min()).ToArray();
        return lowest is [var best]
            ? [Celebrations.WonBy(key, seats, seats[best], "Nobody went out: {name} gains {points}", "Nobody went out: you gain {points}",
                new Dictionary<string, int> { ["points"] = result.Points[best] })]
            : [Celebrations.Quiet(key, "Nobody went out")];
    }

    /// <inheritdoc />
    protected override GameResult? GetResult() =>
        _game is { IsOver: true } game ? Celebrations.Ranked(Celebrations.Alone(GameSeats), game.Scores) : null;

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        var players = Enumerable.Range(0, game.Players).ToArray();
        var playing = game.Phase == RummyPhase.Playing;
        var timed = _timedGame == game && _timedTurn == game.TurnNumber;
        return new RummyState(
            game.Rules.Style,
            RummyOptions.ShowsTiles(_style, Options),
            game.Rules.Values,
            game.Rules.Opening,
            game.Rules.OpeningRequiresRun,
            game.Rules.Target,
            game.Rules.TurnSeconds,
            game.RoundNumber,
            game.Phase,
            SeatOf(game.Turn),
            playing && game.HasDrawn,
            playing ? game.TookDiscard?.ToString() : null,
            [.. game.Table.Select(set => new RummySetState(Text(set), RummyCards.TryArrange(set, game.Rules.Values, game.Rules.AceHigh, out _, out _)))],
            playing && game.HasChanges,
            playing && game.CanUndo,
            Text(game.Played),
            game.DraftValue,
            Text(game.LastPlayed),
            game.DeckCount,
            game.Discards is [.., var top] ? top.ToString() : null,
            game.Discards.Count,
            [.. players.Select(p => new RummyPlayerState(SeatOf(p), game.Hand(p).Count, game.HasOpened(p), game.Scores[p]))],
            game.LastAction is { } action
                ? new RummyActionState(SeatOf(action.Player), action.Kind, action.Cards, action.Discard?.ToString(), action.Drawn)
                : null,
            game.Actions,
            timed ? _turnEndsAt : null,
            timed && _pausedLeft is { } left ? (int)Math.Ceiling(left.TotalSeconds) : null,
            game.LastResult is { } result
                ? new RummyResultState(result.Round, result.Winner is { } w ? SeatOf(w) : null, result.Blocked,
                    [.. players.Select(p => new RummyResultPlayerState(SeatOf(p), Text(result.Hands[p]), result.Penalties[p],
                        result.Points[p], result.Scores[p]))])
                : null,
            [.. game.Winners.Select(SeatOf)]);
    }

    /// <inheritdoc />
    protected override object? GetPrivateGameState(IReadOnlyList<int> seats)
    {
        var game = Game;
        return new RummyPrivateState([.. seats.Select(PlayerOf).Select(player =>
        {
            var turn = game.Phase == RummyPhase.Playing && game.Turn == player;
            var classic = game.Rules.HasDiscard;
            var toDraw = classic ? turn && !game.HasDrawn : turn && !game.HasChanges;
            return new RummyHand(
                SeatOf(player),
                Text(game.Hand(player)),
                toDraw && (classic || game.DeckCount > 0),
                toDraw && classic && game.Discards.Count > 0,
                toDraw && !classic && game.DeckCount == 0,
                turn && classic && game.HasDrawn,
                turn && (classic ? game.HasDrawn && game.Hand(player).Count == 0 : game.Played.Count > 0),
                Text(game.DrawnCards(player)));
        })]);
    }

    private int PlayerOf(int seat) => GameSeats.ToList().IndexOf(seat);

    private int SeatOf(int player) => GameSeats[player];

    private static string[] Text(IEnumerable<RummyCard> cards) => [.. cards.Select(c => c.ToString())];

    private static bool TryParse(string? text, [NotNullWhen(true)] out RummyCard? card)
    {
        try
        {
            card = RummyCard.Parse(text ?? "");
            return true;
        }
        catch (FormatException)
        {
            card = null;
            return false;
        }
    }

    /// <summary>
    /// Runs an action of <paramref name="seat"/>'s player, after checking that <paramref name="userKey"/> holds it in
    /// the game being played.
    /// </summary>
    private bool WithPlayer(string userKey, int seat, Func<RummyGame, int, (bool, string?)> action, [NotNullWhen(false)] out string? error)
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
