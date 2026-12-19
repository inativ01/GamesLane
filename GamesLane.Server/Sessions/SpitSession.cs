using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.PlayingCards;
using GamesLane.Server.Games.Spit;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A Spit stock pile as everyone sees it: its face-up cards (short text, from the bottom up) and how many are face down.
/// </summary>
public record SpitStockPileState(IReadOnlyList<string> FaceUp, int FaceDown);

/// <summary>
/// A player as everyone sees them: their seat, the cards they hold, whether they have called Spit, their stock piles and
/// their spit cards.
/// </summary>
public record SpitPlayerState(int Seat, int Cards, bool Called, IReadOnlyList<SpitStockPileState> Stock, int SpitCards);

/// <summary>
/// A centre pile: its top card (or null while empty) and how many cards it has.
/// </summary>
public record SpitPileState(string? Top, int Count);

/// <summary>
/// The last card played: the seat, the card and the centre pile.
/// </summary>
public record SpitPlayState(int Seat, string Card, int Pile);

/// <summary>
/// A player at the end of a deal: the centre pile they took (-1 for none) and the cards they then hold.
/// </summary>
public record SpitDealPlayerState(int Seat, int Taken, int Cards);

/// <summary>
/// How the last deal ended: the seat that played all its stock cards first (null when blocked) and the players.
/// </summary>
public record SpitDealState(int Deal, int? FirstOut, bool Blocked, IReadOnlyList<SpitDealPlayerState> Players);

/// <summary>
/// Public Spit state. <see cref="Chooser"/>, <see cref="Winner"/> and the players' seats are seats; the players
/// are in seat order. <see cref="OnePile"/> is the only centre pile of a deal that has one. <see cref="Slap"/> tells that
/// at the end of a deal both players tap a pile (there is no <see cref="Chooser"/>); <see cref="Claims"/> are the seats
/// that have tapped each centre pile (null for none) and <see cref="ClaimEndsAt"/> when the piles go to their players;
/// <see cref="FirstOut"/> is the seat that played all its stock cards first, while choosing; <see cref="SameRankMoves"/>
/// tells that a stock card may move onto a card of the same rank. <see cref="Stuck"/> tells
/// that neither player can play. <see cref="Countdowns"/> counts the countdowns, <see cref="Actions"/> the cards played
/// and moved, and <see cref="Shuffles"/> the shuffles, so a page can tell a new one.
/// </summary>
public record SpitState(
    SpitPhase Phase,
    int Deal,
    IReadOnlyList<SpitPileState> Piles,
    int? OnePile,
    IReadOnlyList<SpitPlayerState> Players,
    bool Stuck,
    int Countdowns,
    DateTimeOffset? FlipAt,
    SpitPlayState? LastPlay,
    int Actions,
    int? Chooser,
    SpitDealState? LastDeal,
    int? Winner,
    int Shuffles,
    bool Slap,
    bool SameRankMoves,
    int? FirstOut,
    IReadOnlyList<int?> Claims,
    DateTimeOffset? ClaimEndsAt);

/// <summary>
/// A Spit game for 2 seats, where every card is seen (there is no private information). The players are the game's seats
/// in seat order. To start a deal, and when neither can play, the game waits for the seats that have not called Spit; at
/// the end of a deal, for the one that chooses a pile (or in a slap, for the seats that have not tapped one). Absent players cannot be skipped. The countdown ends in <see cref="GameSession.UpdateTimers"/>.
/// </summary>
public class SpitSession(string id, Action<Card[]>? shuffle = null) : GameSession(id), ISpitSession
{
    private SpitGame? _game;
    private SpitSettings _settings = new();

    /// <inheritdoc />
    public override GameType Type => GameType.Spit;

    /// <inheritdoc />
    protected override int MinSeats => SpitRules.Players;

    /// <inheritdoc />
    protected override int MaxSeats => SpitRules.Players;

    /// <inheritdoc />
    protected override bool IsGameOver => _game?.IsOver ?? false;

    private SpitGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    /// <inheritdoc />
    public DateTimeOffset? CountdownEndsAt
    {
        get
        {
            lock (Sync)
            {
                return IsPlaying ? _game?.FlipAt ?? _game?.ClaimEndsAt : null;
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
    public bool TryMove(string userKey, int seat, int from, int to, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryMove(player, from, to, out var e), e), out error);

    /// <inheritdoc />
    public bool TryTurnUp(string userKey, int seat, int pile, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryTurnUp(player, pile, out var e), e), out error);

    /// <inheritdoc />
    public bool TryTakePile(string userKey, int seat, int pile, DateTimeOffset now, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryTakePile(player, pile, now, out var e), e), out error);

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats)
    {
        _settings = SpitOptions.SettingsFrom(Options);
        _game = new SpitGame(shuffle, _settings);
    }

    /// <inheritdoc />
    protected override void OnRestored() => _game?.Reattach(shuffle);

    /// <inheritdoc />
    protected override bool OnTimer(DateTimeOffset now) => _game?.Update(now) ?? false;

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats => _game switch
    {
        { Phase: SpitPhase.Ready } or { IsStuck: true } => Players.Where(p => !_game.HasCalled(p)).Select(SeatOf),
        { Phase: SpitPhase.Choosing, Chooser: { } chooser } => [SeatOf(chooser)],
        { Phase: SpitPhase.Choosing, Slap: true } => Players.Where(p => !_game.HasTaken(p)).Select(SeatOf),
        _ => [],
    };

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        return new SpitState(
            game.Phase,
            game.Deal,
            [.. Players.Select(i => new SpitPileState(game.Centre(i) is [.., var top] ? top.ToString() : null, game.Centre(i).Count))],
            game.OnePile,
            [.. Players.Select(p => new SpitPlayerState(
                SeatOf(p),
                game.CardCount(p),
                game.HasCalled(p),
                [.. Enumerable.Range(0, SpitRules.StockPiles).Select(i => new SpitStockPileState(
                    Text(game.Stock(p, i).TakeLast(game.FaceUp(p, i))), game.Stock(p, i).Count - game.FaceUp(p, i)))],
                game.SpitCount(p)))],
            game.IsStuck,
            game.Countdowns,
            game.FlipAt,
            game.LastPlay is { } play ? new SpitPlayState(SeatOf(play.Player), play.Card.ToString(), play.Pile) : null,
            game.Actions,
            game.Chooser is { } chooser ? SeatOf(chooser) : null,
            game.LastDeal is { } deal
                ? new SpitDealState(deal.Deal, deal.FirstOut is { } f ? SeatOf(f) : null, deal.Blocked,
                    [.. Players.Select(p => new SpitDealPlayerState(SeatOf(p), deal.Taken[p], deal.Cards[p]))])
                : null,
            game.Winner is { } winner ? SeatOf(winner) : null,
            game.Shuffles,
            game.Slap,
            game.SameRankMoves,
            game.Phase == SpitPhase.Choosing && game.FirstOut is { } first ? SeatOf(first) : null,
            [.. Players.Select(pile => game.ClaimedBy(pile) is { } p ? SeatOf(p) : (int?)null)],
            game.ClaimEndsAt);
    }

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments()
    {
        // A player out first takes a pile before the deal ends: the moment comes as they do.
        if (_game is { Phase: SpitPhase.Choosing, FirstOut: { } firstOut } choosing)
        {
            return [OutFirst(choosing.Deal, firstOut)];
        }

        return _game?.LastDeal is not { } deal ? []
            : deal.FirstOut is { } first ? [OutFirst(deal.Deal, first)]
            : [Celebrations.Quiet($"deal-{deal.Deal}", "Nobody is out")];
    }

    /// <inheritdoc />
    protected override GameResult? GetResult() => _game?.Winner is { } winner
        ? Celebrations.Decided(Celebrations.Alone(GameSeats), [winner])
        : null;

    private GameMoment OutFirst(int deal, int player) =>
        Celebrations.WonBy($"deal-{deal}", [.. GameSeats], SeatOf(player), "{name} is out first", "You are out first");

    private static IEnumerable<int> Players => Enumerable.Range(0, SpitRules.Players);

    private int PlayerOf(int seat) => GameSeats.ToList().IndexOf(seat);

    private int SeatOf(int player) => GameSeats[player];

    private static string[] Text(IEnumerable<Card> cards) => [.. cards.Select(c => c.ToString())];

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
    private bool WithPlayer(string userKey, int seat, Func<SpitGame, int, (bool, string?)> action, [NotNullWhen(false)] out string? error)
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
