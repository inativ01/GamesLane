namespace GamesLane.Server.Data;

/// <summary>
/// A word that finds a game in the search of the list of games, besides the game's name (see
/// <see cref="Users.GameCatalog"/>). Rows are added and removed directly in the database, e.g.
/// <c>INSERT INTO "GameKeywords" ("GameType", "Keyword") VALUES ('RichManPoorMan', 'president');</c>.
/// </summary>
public class GameKeyword
{
    /// <summary>
    /// The game, e.g. <c>Spades</c> (a <see cref="Sessions.GameType"/> name; other names are ignored).
    /// </summary>
    public required string GameType { get; set; }

    /// <summary>
    /// The keyword, in any language, of one word or more (each is found by its beginning).
    /// </summary>
    public required string Keyword { get; set; }
}
