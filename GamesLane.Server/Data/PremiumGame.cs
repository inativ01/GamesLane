namespace GamesLane.Server.Data;

/// <summary>
/// A game only Premium and Admin users can find and start (see <see cref="Users.PremiumGames"/>). Rows are added and
/// removed directly in the database, e.g. <c>INSERT INTO "PremiumGames" ("GameType") VALUES ('Rummy');</c>.
/// </summary>
public class PremiumGame
{
    /// <summary>
    /// The game, e.g. <c>Spades</c> (a <see cref="Sessions.GameType"/> name; other names are ignored).
    /// </summary>
    public required string GameType { get; set; }
}
