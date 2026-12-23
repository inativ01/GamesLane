namespace GamesLane.Server.Data;

/// <summary>
/// A game's settings (see <see cref="Users.GameCatalog"/>). Rows are changed directly in the database, e.g.
/// <c>UPDATE "Games" SET "SortPriority" = 15, "IsPremium" = TRUE WHERE "GameType" = 'TileRummy';</c>.
/// </summary>
public class Game
{
    /// <summary>
    /// The game, e.g. <c>Spades</c> (a <see cref="Sessions.GameType"/> name; other names are ignored).
    /// </summary>
    public required string GameType { get; set; }

    /// <summary>
    /// The game's place in the list of games, lower first: for guests, and between games with the same score (see
    /// <see cref="Users.GameRanking"/>).
    /// </summary>
    public int SortPriority { get; set; }

    /// <summary>
    /// Whether only Premium and Admin users can find and start the game.
    /// </summary>
    public bool IsPremium { get; set; }
}
