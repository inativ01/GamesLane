using System.Diagnostics.CodeAnalysis;
using GamesLane.Server.Games.FiveDice;

namespace GamesLane.Server.Sessions;

/// <summary>
/// A player's scorecard: their seat, the points of each box in <see cref="FiveDiceCategory"/> order (null while open),
/// the section totals and bonuses, and the grand total.
/// </summary>
public record FiveDicePlayerState(
    int Seat,
    IReadOnlyList<int?> Scores,
    int UpperTotal,
    int UpperBonus,
    int LowerTotal,
    int FiveDiceBonus,
    int Total);

/// <summary>
/// The last turn scored: the seat, the box, the points scored there, whether it earned a FiveDice bonus, and the dice.
/// </summary>
public record FiveDiceTurnState(int Seat, FiveDiceCategory Category, int Points, bool Bonus, IReadOnlyList<int> Dice);

/// <summary>
/// Public FiveDice state. <see cref="Players"/> are in turn order (seat order); <see cref="Turn"/> is the seat to play.
/// <see cref="Dice"/> are all 0 before the turn's first roll. <see cref="PossibleScores"/> are, for the seat to play,
/// what the dice would score in each box (in <see cref="FiveDiceCategory"/> order), or null where it cannot score.
/// <see cref="Rolls"/> counts the rolls in the game, so a page can tell a new roll. <see cref="Winners"/> are the seats
/// with the highest total once the game is over.
/// </summary>
public record FiveDiceState(
    int Round,
    int Turn,
    IReadOnlyList<int> Dice,
    IReadOnlyList<bool> Held,
    int RollsLeft,
    int Rolls,
    IReadOnlyList<int?> PossibleScores,
    IReadOnlyList<FiveDicePlayerState> Players,
    FiveDiceTurnState? LastTurn,
    bool IsOver,
    IReadOnlyList<int> Winners);

/// <summary>
/// A FiveDice game for 1 to 8 seats, who play in seat order. A game that waits for an absent player waits until they come
/// back, a newcomer takes their seat, or a player ends the game.
/// </summary>
public class FiveDiceSession(string id, Func<int>? rollDie = null) : GameSession(id), IFiveDiceSession
{
    private FiveDiceGame? _game;

    /// <inheritdoc />
    public override GameType Type => GameType.FiveDice;

    /// <inheritdoc />
    protected override int MinSeats => 1;

    /// <inheritdoc />
    protected override int MaxSeats => 8;

    /// <inheritdoc />
    protected override bool IsGameOver => _game?.IsOver ?? false;

    private FiveDiceGame Game => _game ?? throw new InvalidOperationException("No game has started.");

    /// <inheritdoc />
    public bool TryRoll(string userKey, int seat, [NotNullWhen(false)] out string? error) =>
        WithSeat(userKey, seat, (game, player) => (game.TryRoll(player, out var e), e), out error);

    /// <inheritdoc />
    public bool TryHold(string userKey, int seat, int die, bool held, [NotNullWhen(false)] out string? error) =>
        WithSeat(userKey, seat, (game, player) => (game.TryHold(player, die, held, out var e), e), out error);

    /// <inheritdoc />
    public bool TryScore(string userKey, int seat, FiveDiceCategory category, [NotNullWhen(false)] out string? error) =>
        WithSeat(userKey, seat, (game, player) => (game.TryScore(player, category, out var e), e), out error);

    /// <inheritdoc />
    protected override void StartNewGame(IReadOnlyList<int> seats) => _game = new FiveDiceGame(seats.Count, rollDie);

    /// <inheritdoc />
    protected override void OnRestored() => _game?.Reattach(rollDie);

    /// <inheritdoc />
    protected override IEnumerable<int> AwaitedSeats => _game is { IsOver: false } game ? [GameSeats[game.Turn]] : [];

    /// <inheritdoc />
    protected override IReadOnlyList<GameMoment> GetMoments() => _game is not { } game ? []
        : [.. game.Scorecards.SelectMany((card, player) => FiveDiceMoments(card, GameSeats[player]))];

    /// <inheritdoc />
    protected override GameResult? GetResult() => _game is { IsOver: true } game
        ? Celebrations.Ranked(Celebrations.Alone(GameSeats), [.. game.Scorecards.Select(card => card.GrandTotal)])
        : null;

    /// <summary>
    /// The highlights of <paramref name="seat"/>'s scorecard: a 5 Dice scored for 50, and each 5 Dice bonus.
    /// </summary>
    private static IEnumerable<GameMoment> FiveDiceMoments(FiveDiceScorecard card, int seat)
    {
        if (card.Scores[(int)FiveDiceCategory.FiveDice] == FiveDiceScoring.FiveDicePoints)
        {
            yield return Celebrations.Cheer($"five-dice-{seat}", seat, "🎲 5 Dice! {name} scores 50", "🎲 5 Dice! You score 50");
        }

        for (var bonus = 1; bonus <= card.FiveDiceBonuses; bonus++)
        {
            yield return Celebrations.Cheer($"bonus-{seat}-{bonus}", seat, "🎲 5 Dice bonus! {name} gains 100", "🎲 5 Dice bonus! You gain 100");
        }
    }

    /// <inheritdoc />
    protected override object GetGameState()
    {
        var game = Game;
        var seats = GameSeats;
        return new FiveDiceState(
            game.Round,
            seats[game.Turn],
            [.. game.Dice],
            [.. game.Held],
            FiveDiceGame.RollsPerTurn - game.RollsUsed,
            game.Rolls,
            [.. game.PossibleScores],
            [.. game.Scorecards.Select((card, player) => new FiveDicePlayerState(
                seats[player], [.. card.Scores], card.UpperTotal, card.UpperBonus, card.LowerTotal, card.FiveDiceBonus, card.GrandTotal))],
            game.LastTurn is { } last
                ? new FiveDiceTurnState(seats[last.Player], last.Category, last.Points, last.Bonus, [.. last.Dice])
                : null,
            game.IsOver,
            [.. game.Winners.Select(p => seats[p])]);
    }

    /// <summary>
    /// Runs an action of <paramref name="seat"/>'s player, after checking that <paramref name="userKey"/> holds it in
    /// the game being played. Players are numbered in seat order.
    /// </summary>
    private bool WithSeat(string userKey, int seat, Func<FiveDiceGame, int, (bool, string?)> action, out string? error)
    {
        lock (Sync)
        {
            if (!TryGetPlayingSeat(userKey, seat, out error))
            {
                return false;
            }

            var player = Enumerable.Range(0, GameSeats.Count).First(p => GameSeats[p] == seat);
            (var done, error) = action(Game, player);
            return done;
        }
    }
}
