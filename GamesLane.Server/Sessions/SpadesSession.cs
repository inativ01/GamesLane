using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.Spades;
using GamesLane.Server.Games.PlayingCards;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A player as everyone sees them: their seat, their team (0 or 1), how many cards they hold, their bid (null before they
/// bid; 0 for Nil), whether it was blind, the tricks they have taken in this hand, and the cards they must give their
/// partner now while exchanging (0 or 2).
/// </summary>
public record SpadesPlayerState(int Seat, int Team, int CardCount, int? Bid, bool Blind, int Tricks, int ToGive);

/// <summary>
/// A team as everyone sees it: its seats, its score and its bags.
/// </summary>
public record SpadesTeamState(int Team, IReadOnlyList<int> Seats, int Score, int Bags);

/// <summary>
/// A team at the end of a hand (see <see cref="SpadesTeamResult"/>).
/// </summary>
public record SpadesTeamResultState(int Team, int Bid, int Tricks, bool Made, int Points, int NewBags, bool BagPenalty, int Score, int Bags);

/// <summary>
/// A Nil bid at the end of a hand: its seat, whether blind, and whether it was made.
/// </summary>
public record SpadesNilResultState(int Seat, bool Blind, bool Made);

/// <summary>
/// How the last hand ended: each team, and the Nil bids.
/// </summary>
public record SpadesResultState(IReadOnlyList<SpadesTeamResultState> Teams, IReadOnlyList<SpadesNilResultState> Nils);

/// <summary>
/// Public Spades state. <see cref="Turn"/>, <see cref="Dealer"/>, <see cref="Bidder"/> and the seats in the tricks,
/// players and teams are seats; <see cref="Players"/> are in seat order, <see cref="Teams"/> by team, and
/// <see cref="Winner"/> is a team. <see cref="Actions"/> counts the actions, so a page can tell a new one, and <see cref="Shuffles"/> the shuffles of
/// the deck, so a page can show each one.
/// </summary>
public record SpadesState(
    bool Nil,
    bool BlindNil,
    int Target,
    int? LosingScore,
    int HandNumber,
    SpadesPhase Phase,
    int Dealer,
    int Bidder,
    int Turn,
    bool SpadesBroken,
    TrickState Trick,
    TrickState? LastTrick,
    IReadOnlyList<SpadesPlayerState> Players,
    IReadOnlyList<SpadesTeamState> Teams,
    int Actions,
    SpadesResultState? LastResult,
    int? Winner,
    int Shuffles);

/// <summary>
/// A seat's private Spades information: its cards (by suit, from 2 to A; none while it has not looked at them), those it
/// may play now, whether it has looked at them, and those its partner gave it that are still marked (see
/// <see cref="Games.DrawnCards{T}"/>).
/// </summary>
public record SpadesHand(int Seat, IReadOnlyList<string> Cards, IReadOnlyList<string> Playable, bool Looked, IReadOnlyList<string> Drawn);

/// <summary>
/// The private information of a user's seats in the game.
/// </summary>
public record SpadesPrivateState(IReadOnlyList<SpadesHand> Hands);

/// <summary>
/// A Spades game for 4 seats in 2 teams of partners across (see <see cref="SpadesGame"/>), with the options' Nil, Blind
/// Nil, Blind Nil card exchange and losing score. A game that waits for an absent player cannot skip them.
/// </summary>
public class SpadesSession(string id, Action<Card[]>? shuffle = null) : TrickTakingSession<SpadesGame>(id, shuffle), ISpadesSession
{
    /// <inheritdoc />
    public override GameType Type => GameType.Spades;

    /// <inheritdoc />
    public bool TryLook(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryLook(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryBid(string userKey, int seat, int tricks, bool blind, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => (game.TryBid(player, tricks, blind, out var e), e), out error);

    /// <inheritdoc />
    public bool TryExchange(string userKey, int seat, IReadOnlyList<string>? cards, [NotNullWhen(false)] out string? error) =>
        WithPlayer(userKey, seat, (game, player) => TryParse(cards, out var parsed)
            ? (game.TryExchange(player, parsed, out var e), e)
            : (false, "Unknown card"), out error);

    /// <inheritdoc />
    protected override SpadesGame CreateGame(IReadOnlyDictionary<string, string> options) =>
        new(SpadesOptions.RulesFrom(options), Shuffle);

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments()
    {
        if (CurrentGame is not { Phase: SpadesPhase.HandOver, LastResult: { } result } game)
        {
            return [];
        }

        var key = $"hand-{game.HandNumber}";
        var sides = TeamSides;
        var points = result.Teams.Select(t => t.Points).ToArray();
        GameMoment hand = points[0] == points[1]
            ? Celebrations.Quiet(key, "The hand is a tie")
            : Celebrations.Won(key, sides, [points[0] > points[1] ? 0 : 1], "{name} win the hand");
        var nils = result.Nils.Select(n => n.Made
            ? Celebrations.Cheer($"{key}-nil-{SeatOf(n.Player)}", SeatOf(n.Player), "{name} made nil", "You made nil")
            : Celebrations.Quiet($"{key}-nil-{SeatOf(n.Player)}", "{name} failed nil", [SeatOf(n.Player)]));
        var bags = result.Teams.Where(t => t.BagPenalty)
            .Select(t => Celebrations.Quiet($"{key}-bags-{t.Team}", "{name} lose points for bags", sides[t.Team]));
        return [hand, .. nils, .. bags];
    }

    /// <inheritdoc />
    protected override GameResult? GetResult() => CurrentGame is { IsOver: true } game
        ? Celebrations.Decided(TeamSides, game.Winner is { } winner ? [winner] : [], game.Scores)
        : null;

    /// <summary>
    /// The seats of each team, by team.
    /// </summary>
    private IReadOnlyList<IReadOnlyList<int>> TeamSides =>
        [.. Enumerable.Range(0, 2).Select(team => (IReadOnlyList<int>)[.. Enumerable.Range(0, GameSeats.Count)
            .Where(p => SpadesRules.TeamOf(p) == team).Select(SeatOf)])];

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        var players = Enumerable.Range(0, game.Players).ToArray();
        return new SpadesState(
            game.Rules.Nil,
            game.Rules.BlindNil,
            SpadesRules.Target,
            game.Rules.LosingScore,
            game.HandNumber,
            game.Phase,
            SeatOf(game.Dealer),
            SeatOf(game.Bidder),
            SeatOf(game.Turn),
            game.SpadesBroken,
            CurrentTrick(),
            LastTrick(),
            [.. players.Select(p => new SpadesPlayerState(SeatOf(p), SpadesRules.TeamOf(p), game.Hand(p).Count,
                game.BidOf(p)?.Tricks, game.BidOf(p)?.Blind ?? false, game.TricksWon[p], game.ToGive(p)))],
            [.. Enumerable.Range(0, 2).Select(team => new SpadesTeamState(team,
                [.. players.Where(p => SpadesRules.TeamOf(p) == team).Select(SeatOf)], game.Scores[team], game.Bags[team]))],
            game.Actions,
            game.LastResult is { } result
                ? new SpadesResultState(
                    [.. result.Teams.Select(t => new SpadesTeamResultState(t.Team, t.Bid, t.Tricks, t.Made, t.Points, t.NewBags, t.BagPenalty, t.Score, t.Bags))],
                    [.. result.Nils.Select(n => new SpadesNilResultState(SeatOf(n.Player), n.Blind, n.Made))])
                : null,
            game.Winner,
            game.Shuffles);
    }

    /// <inheritdoc />
    protected override object? GetPrivateGameState(IReadOnlyList<int> seats)
    {
        var game = Game;
        return new SpadesPrivateState([.. seats.Select(PlayerOf).Select(player => new SpadesHand(
            SeatOf(player),
            game.HasLooked(player) ? Text(game.Hand(player)) : [],
            Text(game.Playable(player)),
            game.HasLooked(player),
            Text(game.DrawnCards(player))))]);
    }
}
