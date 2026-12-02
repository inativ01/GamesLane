using GamesLane.Server.Data;
using GamesLane.Server.Sessions;
using GamesLane.Server.Stats;

namespace GamesLane.Server.Users;

/// <summary>
/// The order of the games in the list of games: the games a saved user likes first, then the others; in each group,
/// the highest <see cref="Score"/> first, then by the games' sort priority (lower first; games without one last, in
/// their usual order). Guests have no likes or scores, so their games are in sort priority order.
/// </summary>
public static class GameRanking
{
    /// <summary>The days after which a game's score is halved, when it is not played.</summary>
    public const double HalfLifeDays = 30;

    /// <summary>
    /// How much a user plays a game: ln(1 + plays), halved every <see cref="HalfLifeDays"/> days since they last played
    /// it. 0 for a game never played.
    /// </summary>
    public static double Score(int playCount, DateTimeOffset lastPlayedAt, DateTimeOffset now) =>
        playCount <= 0 ? 0 : Math.Log(1 + playCount) * Math.Pow(0.5, Math.Max(0, (now - lastPlayedAt).TotalDays) / HalfLifeDays);

    /// <summary>
    /// The scores of the games in <paramref name="plays"/> (a user's), at <paramref name="now"/>; names that are not a
    /// <see cref="GameType"/> are left out.
    /// </summary>
    public static IReadOnlyDictionary<GameType, double> Scores(IEnumerable<UserGamePlay> plays, DateTimeOffset now) =>
        plays.Where(play => Enum.TryParse<GameType>(play.GameType, out var type) && Enum.IsDefined(type) && type.ToString() == play.GameType)
            .ToDictionary(play => Enum.Parse<GameType>(play.GameType), play => Score(play.PlayCount, play.LastPlayedAt, now));

    /// <summary>
    /// Every game, in the order of the list of games.
    /// </summary>
    public static IReadOnlyList<GameType> Order(
        IReadOnlyDictionary<GameType, int> sortPriorities, IReadOnlySet<GameType> liked, IReadOnlyDictionary<GameType, double> scores) =>
        [.. GamePlayStats.UsualOrder
            .OrderByDescending(liked.Contains)
            .ThenByDescending(type => scores.GetValueOrDefault(type))
            .ThenBy(type => sortPriorities.TryGetValue(type, out var priority) ? priority : int.MaxValue)];
}
