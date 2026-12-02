namespace GamesLane.Server.Data;

/// <summary>
/// How many games of one kind were started on one day (UTC): on Start, on each Play again, and when the last seat of a
/// game fills. Nothing about the players or the session is kept.
/// </summary>
public class GamePlay
{
    /// <summary>
    /// The day, in UTC.
    /// </summary>
    public DateOnly Day { get; set; }

    /// <summary>
    /// The game, e.g. "Backgammon".
    /// </summary>
    public required string GameType { get; set; }

    /// <summary>
    /// The games started that day.
    /// </summary>
    public int Count { get; set; }
}

/// <summary>
/// How often and when a saved user last played a game: each game started while they hold a seat in it.
/// </summary>
public class UserGamePlay
{
    /// <summary>
    /// The user.
    /// </summary>
    public Guid UserId { get; set; }

    /// <summary>
    /// The game, e.g. "Backgammon".
    /// </summary>
    public required string GameType { get; set; }

    /// <summary>
    /// The games the user played.
    /// </summary>
    public int PlayCount { get; set; }

    /// <summary>
    /// When the user last started the game.
    /// </summary>
    public DateTimeOffset LastPlayedAt { get; set; }
}
