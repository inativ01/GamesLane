using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.Canasta;

namespace GamesLane.Server.Sessions;

public record CanastaPlayerState(int Seat, int Team, int CardCount);

public record CanastaMeldState(int Rank, IReadOnlyList<string> Cards, bool IsCanasta, bool IsNatural);

public record CanastaTeamState(int Team, IReadOnlyList<int> Seats, int Score, bool HasMelded,
    IReadOnlyList<string> RedThrees,
    IReadOnlyList<CanastaMeldState> Melds);

public record CanastaActionState(int Seat, CanastaActionKind Kind, int Cards, string? Card);

public record CanastaResultState(int Round, int? OutSeat, bool Concealed, IReadOnlyList<int> Points,
    IReadOnlyList<int> Scores, IReadOnlyList<int> CardsLeft, string? SpecialHand);

public record CanastaState(int Players, int Target, int RoundNumber, CanastaPhase Phase, int Dealer, int Turn, int Deck,
    string? Discard, int DiscardCount, bool DiscardFrozen, IReadOnlyList<CanastaPlayerState> PlayersState,
    IReadOnlyList<CanastaTeamState> Teams, CanastaActionState? LastAction, int Actions,
    CanastaResultState? LastResult, IReadOnlyList<int> Winners, CanastaVariant Variant, bool TurnCardDrawn,
    int? TakingDiscardSeat);

public record CanastaHand(int Seat, IReadOnlyList<string> Cards, bool CanDraw, bool CanTakeDiscard, bool CanMeld,
    bool CanDiscard, bool CanAskToGoOut, bool CanAnswerGoOut, bool WaitingForPartner, bool CanPlayRedThree,
    bool CanLayThree, bool CanDeclareSpecialHand, string? TakingDiscardCard, int FaceDownCards,
    bool CanUndoTakingDiscard, IReadOnlyList<string> Drawn);

public record CanastaPrivateState(IReadOnlyList<CanastaHand> Hands);

/// <summary>
/// A Canasta game with two players or four players in partnerships. Hands remain private; the web-TV page receives
/// only the public state.
/// </summary>
public class CanastaSession(string id, Action<CanastaCard[]>? shuffle = null) : GameSession(id), ICanastaSession
{
    private CanastaGame? _game;

    public override GameType Type => GameType.Canasta;

    protected override int MinSeats => 2;

    protected override int MaxSeats => 4;

    protected override int MinSeatsFor(IReadOnlyDictionary<string, string> options) => CanastaOptions.PlayerCount(options);

    protected override int SeatLimitFor(IReadOnlyDictionary<string, string> options) => CanastaOptions.PlayerCount(options);

    protected override bool IsGameOver => _game?.IsOver ?? false;

    private CanastaGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    public bool TryDraw(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => game.TryDraw(player, out var e) ? (true, e) : (false, e), out error);

    public bool TryTakeDiscard(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => game.TryTakeDiscard(player, out var e) ? (true, e) : (false, e), out error);

    public bool TryUndoTakingDiscard(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => game.TryUndoTakingDiscard(player, out var e) ? (true, e) : (false, e), out error);

    public bool TryMeld(string userKey, int seat, int rank, IReadOnlyList<string>? cards, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(cards, out var parsed)
            ? (game.TryMeld(player, rank, parsed, out var e), e)
            : (false, "Unknown card"), out error);

    public bool TryMeldMultiple(string userKey, int seat, IReadOnlyList<string>? cards, IReadOnlyList<int>? wildRanks,
        [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(cards, out var parsed)
            ? (game.TryMeldMultiple(player, parsed, wildRanks, out var e), e)
            : (false, "Unknown card"), out error);

    public bool TryDiscard(string userKey, int seat, string? card, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(card, out var parsed)
            ? (game.TryDiscard(player, parsed!, out var e), e)
            : (false, "Unknown card"), out error);

    public bool TryPlayRedThree(string userKey, int seat, string? card, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(card, out var parsed)
            ? (game.TryPlayRedThree(player, parsed!, out var e), e)
            : (false, "Unknown card"), out error);

    public bool TryPlayRedThrees(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryPlayRedThrees(player, out var e), e), out error);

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

    protected override void StartNewGame(IReadOnlyList<int> seats) =>
        _game = new CanastaGame(seats.Count, CanastaOptions.RulesFrom(Options), shuffle);

    protected override void OnRestored() => _game?.Reattach(shuffle);

    // A player who gives up their seat while taking the discard pile puts it back, so whoever takes the seat starts the
    // turn afresh. A player who only disconnects keeps it.
    protected override void OnSeatsChanged()
    {
        if (_game is { IsTakingDiscard: true, Phase: CanastaPhase.Playing } game && HolderOf(SeatOf(game.Turn)) is null)
        {
            game.TryUndoTakingDiscard(game.Turn, out _);
        }
    }

    protected override IEnumerable<int> AwaitedSeats =>
        _game is { Phase: CanastaPhase.Playing, GoOutRequest: { } request } game ? [SeatOf(request.Partner)]
            : _game is { Phase: CanastaPhase.Playing } active ? [SeatOf(active.Turn)] : [];

    protected override IReadOnlyList<GameMoment> GetMoments()
    {
        if (_game is not { Phase: CanastaPhase.RoundOver, LastResult: { } result } game)
        {
            return [];
        }

        var key = $"round-{result.Round}";
        var sides = Sides(game);
        var values = new Dictionary<string, int> { ["points"] = result.Points.Max() };
        GameMoment hand = result.Points[0] == result.Points[1] ? Celebrations.Quiet(key, "The hand is a tie")
            : sides[0].Count == 1
                ? Celebrations.Won(key, sides, [result.Points[0] > result.Points[1] ? 0 : 1], "{name} wins the hand (+{points})",
                    "You win the hand (+{points})", values)
                : Celebrations.Won(key, sides, [result.Points[0] > result.Points[1] ? 0 : 1], "{name} win the hand (+{points})", values: values);
        return result is { Concealed: true, OutPlayer: { } outPlayer }
            ? [hand, Celebrations.Quiet($"{key}-concealed", "{name} went out concealed", [SeatOf(outPlayer)])]
            : [hand];
    }

    protected override GameResult? GetResult() => _game is { IsOver: true } game ? Celebrations.Ranked(Sides(game), game.Scores) : null;

    /// <summary>
    /// The seats of each team (one player each in a two-player game), by team.
    /// </summary>
    private IReadOnlyList<IReadOnlyList<int>> Sides(CanastaGame game) =>
        [.. Enumerable.Range(0, 2).Select(team => (IReadOnlyList<int>)[.. Enumerable.Range(0, game.Players)
            .Where(p => game.TeamOf(p) == team).Select(SeatOf)])];

    protected override object GetGameState()
    {
        var game = Game;
        var players = Enumerable.Range(0, game.Players).ToArray();
        return new CanastaState(
            game.Players,
            game.Rules.Target,
            game.RoundNumber,
            game.Phase,
            SeatOf(game.Dealer),
            SeatOf(game.Turn),
            game.DeckCount,
            game.IsTakingDiscard ? null : game.Discard?.ToString(),
            game.IsTakingDiscard ? game.FaceDownCount : game.DiscardCount,
            game.DiscardFrozen,
            [.. players.Select(p => new CanastaPlayerState(SeatOf(p), game.TeamOf(p), game.Hand(p).Count))],
            [.. Enumerable.Range(0, 2).Select(team => new CanastaTeamState(
                team,
                [.. players.Where(p => game.TeamOf(p) == team).Select(SeatOf)],
                game.Scores[team],
                game.HasMelded(team),
                [.. game.RedThrees(team).Select(c => c.ToString())],
                [.. game.TeamMelds(team).Select(m => new CanastaMeldState(
                    m.Rank,
                    [.. m.Cards.Select(c => c.ToString())],
                    m.Cards.Count >= 7,
                    m.Cards.All(c => !c.IsJoker && c.Card.Rank != 2)))]))],
            game.LastAction is { } action
                ? new CanastaActionState(SeatOf(action.Player), action.Kind, action.Cards, action.Card?.ToString())
                : null,
            game.Actions,
            game.LastResult is { } result
                ? new CanastaResultState(
                    result.Round,
                    result.OutPlayer is { } outPlayer ? SeatOf(outPlayer) : null,
                    result.Concealed,
                    result.Points,
                    result.Scores,
                    result.CardsLeft,
                    result.SpecialHand)
                : null,
            [.. game.Winners.Select(SeatOf)],
            game.Rules.Variant,
            game.TurnCardDrawn,
            game.IsTakingDiscard ? SeatOf(game.Turn) : null);
    }

    protected override object? GetPrivateGameState(IReadOnlyList<int> seats)
    {
        var game = Game;
        return new CanastaPrivateState([.. seats.Select(PlayerOf).Select(player =>
        {
            var turn = game.Phase == CanastaPhase.Playing && game.Turn == player;
            var canPlayRedThree = turn && game.CanPlayRedThree(player);
            var waiting = game.IsWaitingForGoOutAnswer(player);
            var taking = turn && game.IsTakingDiscard;
            return new CanastaHand(
                SeatOf(player),
                [.. game.Hand(player).Select(c => c.ToString())],
                turn && !canPlayRedThree && !waiting && !game.HasDrawn,
                turn && !canPlayRedThree && !waiting && game.CanTakeDiscard(player),
                turn && !canPlayRedThree && !waiting && game.CanMeldNow(player),
                turn && !canPlayRedThree && !waiting && game.HasDrawn && !taking,
                game.CanAskToGoOut(player),
                game.CanAnswerGoOut(player),
                game.IsWaitingForGoOutAnswer(player),
                canPlayRedThree,
                turn && !waiting && game.CanLayThree(player),
                turn && !waiting && game.CanDeclareSpecialHand(player),
                taking && game.TakingDiscardCard is { } top && game.Hand(player).Contains(top) ? top.ToString() : null,
                taking ? game.FaceDownCount : 0,
                taking,
                [.. game.DrawnCards(player).Select(c => c.ToString())]);
        })]);
    }

    public bool TryDeclareSpecialHand(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => game.TryDeclareSpecialHand(player, out var e) ? (true, e) : (false, e), out error);

    public bool TryAskToGoOut(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => game.TryAskToGoOut(player, out var e) ? (true, e) : (false, e), out error);

    public bool TryAnswerGoOut(string userKey, int seat, bool approve, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => game.TryAnswerGoOut(player, approve, out var e) ? (true, e) : (false, e), out error);

    private int PlayerOf(int seat) => GameSeats.ToList().IndexOf(seat);

    private int SeatOf(int player) => GameSeats[player];

    private static bool TryParse(IReadOnlyList<string>? text, [NotNullWhen(true)] out CanastaCard[]? cards)
    {
        try
        {
            cards = [.. (text ?? []).Select(CanastaCard.Parse)];
            return text is not null;
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentOutOfRangeException)
        {
            cards = null;
            return false;
        }
    }

    private static bool TryParse(string? text, [NotNullWhen(true)] out CanastaCard? card)
    {
        try
        {
            card = CanastaCard.Parse(text ?? "");
            return true;
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentOutOfRangeException)
        {
            card = null;
            return false;
        }
    }

    private bool WithPlayer(string userKey, int seat, Func<CanastaGame, int, (bool, string?)> action,
        [NotNullWhen(false)] out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            var result = action(Game, PlayerOf(seat));
            error = result.Item2;
            return result.Item1;
        }
    }
}
