using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <summary>
    /// Adds the keywords that find each game in the search of the list of games: its kinds (cards, tiles, boards, dice) and
    /// other names it is known by. The games' own names are not here, since the page searches them in every language.
    /// </summary>
    public partial class AddGameKeywords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GameKeywords",
                columns: table => new
                {
                    GameType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Keyword = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GameKeywords", x => new { x.GameType, x.Keyword });
                });

            migrationBuilder.Sql("""
                INSERT INTO "GameKeywords" ("GameType", "Keyword") VALUES
                    ('PokerHeist', 'cards'), ('RichManPoorMan', 'cards'), ('FinalCard', 'cards'), ('Yaniv', 'cards'),
                    ('Hearts', 'cards'), ('Spades', 'cards'), ('TileRummy', 'cards'), ('ClassicRummy', 'cards'),
                    ('Canasta', 'cards'), ('Spit', 'cards'), ('Speed', 'cards'),
                    ('RichManPoorMan', 'tiles'), ('Yaniv', 'tiles'), ('Hearts', 'tiles'), ('Spades', 'tiles'),
                    ('Dominoes', 'tiles'), ('TileRummy', 'tiles'), ('ClassicRummy', 'tiles'), ('Speed', 'tiles'),
                    ('TicTacToe', 'boards'), ('Backgammon', 'boards'), ('WolfAndSheep', 'boards'), ('Mancala', 'boards'),
                    ('NineMensMorris', 'boards'),
                    ('Backgammon', 'dice'), ('FiveDice', 'dice'),
                    ('TicTacToe', 'noughts and crosses'), ('TicTacToe', 'xo'), ('Backgammon', 'shesh besh'), ('Backgammon', 'tavla'),
                    ('RichManPoorMan', 'president'), ('FiveDice', 'five'), ('FiveDice', 'yacht'), ('FinalCard', 'crazy eights'),
                    ('Hearts', 'black lady'), ('Dominoes', 'bones'), ('WolfAndSheep', 'fox and hounds'), ('Mancala', 'kalah'),
                    ('NineMensMorris', 'merels'), ('NineMensMorris', 'mill');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GameKeywords");
        }
    }
}
