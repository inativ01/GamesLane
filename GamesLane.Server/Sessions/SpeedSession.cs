using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Speed;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A player as everyone sees them: their seat, whether they have called Flip, and how many cards are in their hand and
/// their draw pile.
/// </summary>
public record SpeedPlayerState(int Seat, bool Called, int Hand, int Draw);

/// <summary>
/// A centre pile: its top card (or null while empty) and how many cards it has.
/// </summary>
public record SpeedPileState(string? Top, int Count);

/// <summary>
/// The last card played: the seat, the card and the centre pile.
/// </summary>
public record SpeedPlayState(int Seat, string Card, int Pile);

/// <summary>
/// Public Speed state. <see cref="Winner"/> and the players' seats are seats; the players are in seat order.
/// <see cref="SidePiles"/> are the cards left in the side pile next to each centre pile. <see cref="Stuck"/> tells that
/// neither player can play. <see cref="Countdowns"/> counts the countdowns, <see cref="Actions"/> the cards played and
/// <see cref="Shuffles"/> the shuffles, so a page can tell a new one. <see cref="Round"/>, <see cref="Wins"/> (in player
/// order) and <see cref="Target"/> are the match's (see <see cref="Match"/>): with <see cref="ByPoints"/>, the players'
/// points and the points that win, otherwise their wins and the wins that win. <see cref="Gained"/> is the points the
/// winner of the game scores (the cards the other player has left). <see cref="DrawByHand"/> tells that players draw their
/// cards by hand, and <see cref="DealSize"/> is the cards each player is dealt.
/// </summary>
public record SpeedState(
    SpeedPhase Phase,
    IReadOnlyList<SpeedPileState> Piles,
    IReadOnlyList<int> SidePiles,
    IReadOnlyList<SpeedPlayerState> Players,
    bool Stuck,
    int Countdowns,
    DateTimeOffset? FlipAt,
    SpeedPlayState? LastPlay,
    int Actions,
    int? Winner,
    int Shuffles,
    int Round,
    IReadOnlyList<int> Wins,
    int Target,
    bool ByPoints,
    int Gained,
    bool DrawByHand,
    int DealSize);

/// <summary>
/// A seat's private information: its hand, and whether it can play a card or draw one.
/// </summary>
public record SpeedHand(int Seat, IReadOnlyList<string> Cards, bool CanPlay, bool CanDraw);

/// <summary>
/// The private information of a user's seats in the game.
/// </summary>
public record SpeedPrivateState(IReadOnlyList<SpeedHand> Hands);

/// <summary>
/// A Speed game for 2 seats: one game, or a match to a number of points or wins (see <see cref="MatchOptions"/>), each game dealt
/// anew. The players are the game's seats in seat order. To start, and when neither can play, the
/// game waits for the seats that have not called Flip. Absent players cannot be skipped. The countdown ends in
/// <see cref="GameSession.UpdateTimers"/>.
/// </summary>
public class SpeedSession(string id, Action<Card[]>? shuffle = null) : GameSession(id), ISpeedSession
{
    private SpeedGame? _game;
    private Match _match = new(Match.OneGameTarget);
    private bool _byPoints;
    private SpeedSettings _settings = new();

    /// <inheritdoc />
    public override GameType Type => GameType.Speed;

    /// <inheritdoc />
    protected override int MinSeats => SpeedRules.Players;

    /// <inheritdoc />
    protected override int MaxSeats => SpeedRules.Players;

    /// <inheritdoc />
    protected override bool IsGameOver => _match.IsOver;

    private SpeedGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    /// <inheritdoc />
    public DateTimeOffset? CountdownEndsAt
    {
        get
        {
            lock (Sync)
            {
                return IsPlaying ? _game?.FlipAt : null;
            }
        }
    }

    /// <inheritdoc />
    public bool TryCall(string userKey, int seat, DateTimeOffset now, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryCall(player, now, out var e), e), out error);

    /// <inheritdoc />
    public bool TryPlay(string userKey, int seat, string? card, int pile, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(card, out var parsed)
            ? (game.TryPlay(player, parsed, pile, out var e), e)
            : (false, "Unknown card"), out error);

    /// <inheritdoc />
    public bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryDraw(player, out var e), e), out error);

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

            _game = new SpeedGame(shuffle, _settings);
            return true;
        }
    }

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats)
    {
        _match = MatchOptions.MatchFrom(Options);
        _byPoints = MatchOptions.IsPoints(Options);
        _settings = SpeedOptions.SettingsFrom(Options);
        _game = new SpeedGame(shuffle, _settings);
    }

    /// <inheritdoc />
    protected override void OnRestored() => _game?.Reattach(shuffle);

    /// <inheritdoc />
    protected override bool OnTimer(DateTimeOffset now) => _game?.Update(now) ?? false;

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats => _game switch
    {
        { Phase: SpeedPhase.Ready } or { IsStuck: true } => Players.Where(p => !_game.HasCalled(p)).Select(SeatOf),
        _ => [],
    };

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        return new SpeedState(
            game.Phase,
            [.. Players.Select(i => new SpeedPileState(game.Centre(i) is [.., var top] ? top.ToString() : null, game.Centre(i).Count))],
            [.. Players.Select(game.SideCount)],
            [.. Players.Select(p => new SpeedPlayerState(SeatOf(p), game.HasCalled(p), game.Hand(p).Count, game.DrawCount(p)))],
            game.IsStuck,
            game.Countdowns,
            game.FlipAt,
            game.LastPlay is { } play ? new SpeedPlayState(SeatOf(play.Player), play.Card.ToString(), play.Pile) : null,
            game.Actions,
            game.Winner is { } winner ? SeatOf(winner) : null,
            game.Shuffles,
            _match.GameNumber,
            _match.Wins.ToArray(),
            _match.Target,
            _byPoints,
            game.Points,
            game.DrawByHand,
            _settings.PlayerCards);
    }

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments() => _game?.Winner is not { } winner ? []
        : [Celebrations.WonBy($"game-{_match.GameNumber}", [.. GameSeats], SeatOf(winner), "{name} wins the game", "You win the game")];

    /// <inheritdoc />
    protected override GameResult? GetResult() => !_match.IsOver ? null
        : Celebrations.Decided(Celebrations.Alone(GameSeats), _match.Winner is { } winner ? [winner] : [], _match.Wins);

    /// <inheritdoc />
    protected override object? GetPrivateGameState(IReadOnlyList<int> seats)
    {
        var game = Game;
        return new SpeedPrivateState([.. seats.Select(PlayerOf).Select(player =>
            new SpeedHand(SeatOf(player), [.. game.Hand(player).Select(c => c.ToString())], game.CanPlay(player), game.CanDraw(player)))]);
    }

    private static IEnumerable<int> Players => Enumerable.Range(0, SpeedRules.Players);

    private int PlayerOf(int seat) => GameSeats.ToList().IndexOf(seat);

    private int SeatOf(int player) => GameSeats[player];

    private static bool TryParse(string? text, out Card card)
    {
        try
        {
            card = Card.Parse(text ?? "");
            return card.Suit is not (Suit.None or Suit.Joker);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            card = default;
            return false;
        }
    }

    /// <summary>
    /// Runs an action of <paramref name="seat"/>'s player, after checking that <paramref name="userKey"/> holds it in
    /// the game being played.
    /// </summary>
    private bool WithPlayer(string userKey, int seat, Func<SpeedGame, int, (bool, string?)> action, [NotNullWhen(false)] out string? error)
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
                return false;
            }

            if (Game.Winner is { } winner)
            {
                _match.Record(winner, _byPoints ? Game.Points : 1);
            }

            return true;
        }
    }
}
