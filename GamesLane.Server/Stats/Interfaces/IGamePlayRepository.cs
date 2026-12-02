using GamesLane.Server.Data;
using GamesLane.Server.Sessions;

namespace GamesLane.Server.Stats;

/// <summary>
/// Where the number of games started per day and game, and per saved user and game, is kept (the database).
/// </summary>
public interface IGamePlayRepository
{
    /// <summary>
    /// Adds <paramref name="count"/> games of <paramref name="type"/> started at <paramref name="at"/> to each of
    /// <paramref name="userIds"/> (saved users; other IDs are ignored).
    /// </summary>
    Task AddUserPlaysAsync(GameType type, IReadOnlyCollection<Guid> userIds, int count, DateTimeOffset at);

    /// <summary>
    /// How often and when the user last played each game they played.
    /// </summary>
    Task<IReadOnlyList<UserGamePlay>> GetUserPlaysAsync(Guid userId);

    /// <summary>
    /// Adds <paramref name="count"/> games of <paramref name="type"/> started on <paramref name="day"/> (UTC).
    /// </summary>
    Task AddAsync(GameType type, DateOnly day, int count);

    /// <summary>
    /// The counts of the days from <paramref name="from"/> to <paramref name="to"/>, both included. Days and games with
    /// no game started are left out.
    /// </summary>
    Task<IReadOnlyList<GamePlay>> GetAsync(DateOnly from, DateOnly to);
}
