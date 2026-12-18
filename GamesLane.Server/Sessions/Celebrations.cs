namespace GamesLane.Server.Sessions;

/// <summary>
/// The two short sounds of a celebration: a cheerful fanfare and a sad oh-oh.
/// </summary>
public enum CelebrationSound
{
    Fanfare,
    OhOh,
}

/// <summary>
/// A moment of a game in progress worth a quick banner (see "Celebrations and results" in the developer guide): a round
/// won, a player finishing, a highlight. <see cref="Key"/> tells it apart from the game's other moments. <see cref="Text"/>
/// is English (the key of its translations): <c>{name}</c> stands for the names of <see cref="Seats"/>, and the other
/// placeholders for <see cref="Values"/>. <see cref="YouText"/>, if given, is shown instead to a user who holds the only
/// seat in <see cref="Seats"/>. <see cref="Cheered"/> hear the fanfare and <see cref="Disappointed"/> the oh-oh; when
/// <see cref="Everyone"/> is set, everyone hears that sound instead, watchers and TVs too.
/// </summary>
public record GameMoment(
    string Key,
    string Text,
    string? YouText,
    IReadOnlyList<int> Seats,
    IReadOnlyDictionary<string, int> Values,
    IReadOnlyList<int> Cheered,
    IReadOnlyList<int> Disappointed,
    CelebrationSound? Everyone = null);

/// <summary>
/// A place in a game's result: its rank (from 1; tied sides share it), the seats of its side (one, or a team's), and its
/// final score, or null in a game without one.
/// </summary>
public record ResultPlace(int Place, IReadOnlyList<int> Seats, int? Score);

/// <summary>
/// A finished game's result: its places, best first. In a cooperative game, <see cref="Places"/> is empty and
/// <see cref="CrewWon"/> tells whether everyone won or lost together.
/// </summary>
public record GameResult(IReadOnlyList<ResultPlace> Places, bool? CrewWon = null);

/// <summary>
/// Builds the moments and results of the games, so that every game follows the same rules: the winners of a round hear
/// the fanfare; when the round had exactly two sides (two players or two teams), the other side hears the oh-oh; a round
/// without a winner is announced without a sound.
/// </summary>
public static class Celebrations
{
    private static readonly IReadOnlyDictionary<string, int> NoValues = new Dictionary<string, int>();

    /// <summary>
    /// Every seat on its own side.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>> Alone(IEnumerable<int> seats) => [.. seats.Select(s => (IReadOnlyList<int>)[s])];

    /// <summary>
    /// A moment won by <paramref name="winners"/> (one or more of <paramref name="sides"/>, by index), naming their seats
    /// unless <paramref name="named"/> is given. With exactly two sides and one winner, the other side is disappointed.
    /// </summary>
    public static GameMoment Won(string key, IReadOnlyList<IReadOnlyList<int>> sides, IReadOnlyList<int> winners, string text,
        string? youText = null, IReadOnlyDictionary<string, int>? values = null, IReadOnlyList<int>? named = null)
    {
        var cheered = winners.SelectMany(w => sides[w]).ToArray();
        var disappointed = sides.Count == 2 && winners.Count == 1 ? sides[1 - winners[0]] : [];
        return new GameMoment(key, text, youText, named ?? cheered, values ?? NoValues, cheered, disappointed);
    }

    /// <summary>
    /// A moment won by the side of <paramref name="seat"/>, one seat to a side.
    /// </summary>
    public static GameMoment WonBy(string key, IReadOnlyList<int> seats, int seat, string text, string? youText = null,
        IReadOnlyDictionary<string, int>? values = null) =>
        Won(key, Alone(seats), [seats.ToList().IndexOf(seat)], text, youText, values);

    /// <summary>
    /// A moment that cheers only <paramref name="seat"/>.
    /// </summary>
    public static GameMoment Cheer(string key, int seat, string text, string? youText = null, IReadOnlyDictionary<string, int>? values = null) =>
        new(key, text, youText, [seat], values ?? NoValues, [seat], []);

    /// <summary>
    /// A setback for <paramref name="seat"/> alone, who hears the oh-oh.
    /// </summary>
    public static GameMoment Setback(string key, int seat, string text, string? youText = null, IReadOnlyDictionary<string, int>? values = null) =>
        new(key, text, youText, [seat], values ?? NoValues, [], [seat]);

    /// <summary>
    /// A moment without a sound, naming <paramref name="seats"/> if any.
    /// </summary>
    public static GameMoment Quiet(string key, string text, IReadOnlyList<int>? seats = null, IReadOnlyDictionary<string, int>? values = null) =>
        new(key, text, null, seats ?? [], values ?? NoValues, [], []);

    /// <summary>
    /// A moment of a cooperative game that everyone hears.
    /// </summary>
    public static GameMoment Shared(string key, string text, CelebrationSound sound) =>
        new(key, text, null, [], NoValues, [], [], sound);

    /// <summary>
    /// The result of a game decided by score: <paramref name="sides"/> ranked by <paramref name="scores"/> (one per side),
    /// the highest first, or the lowest with <paramref name="lowestWins"/>. Equal scores share a place.
    /// </summary>
    public static GameResult Ranked(IReadOnlyList<IReadOnlyList<int>> sides, IReadOnlyList<int> scores, bool lowestWins = false)
    {
        var order = Enumerable.Range(0, sides.Count).OrderBy(i => lowestWins ? scores[i] : -scores[i]).ToArray();
        return new GameResult([.. order.Select(i => new ResultPlace(
            1 + order.Count(j => lowestWins ? scores[j] < scores[i] : scores[j] > scores[i]), sides[i], scores[i]))]);
    }

    /// <summary>
    /// The result of a game won by side <paramref name="winner"/>, the other sides ranked after it by
    /// <paramref name="scores"/> as in <see cref="Ranked"/>.
    /// </summary>
    public static GameResult WinnerFirst(IReadOnlyList<IReadOnlyList<int>> sides, int winner, IReadOnlyList<int> scores, bool lowestWins = false)
    {
        var others = Enumerable.Range(0, sides.Count).Where(i => i != winner).ToArray();
        var rest = Ranked([.. others.Select(i => sides[i])], [.. others.Select(i => scores[i])], lowestWins);
        return new GameResult([new ResultPlace(1, sides[winner], scores[winner]), .. rest.Places.Select(p => p with { Place = p.Place + 1 })]);
    }

    /// <summary>
    /// The result of a game whose winners are known: <paramref name="winners"/> (by index into <paramref name="sides"/>)
    /// share first place and the others second, with <paramref name="scores"/> if given. With no winners, every side
    /// shares first place (a draw).
    /// </summary>
    public static GameResult Decided(IReadOnlyList<IReadOnlyList<int>> sides, IReadOnlyCollection<int> winners, IReadOnlyList<int>? scores = null) =>
        new([.. Enumerable.Range(0, sides.Count).OrderBy(i => winners.Count == 0 || winners.Contains(i) ? 0 : 1)
            .Select(i => new ResultPlace(winners.Count == 0 || winners.Contains(i) ? 1 : 1 + winners.Count, sides[i], scores?[i]))]);

    /// <summary>
    /// The result of a game that ranks its sides in order: <paramref name="order"/> (seats, best first), each on its own.
    /// </summary>
    public static GameResult InOrder(IReadOnlyList<int> order, IReadOnlyList<int?>? scores = null) =>
        new([.. order.Select((seat, i) => new ResultPlace(i + 1, [seat], scores?[i]))]);
}
