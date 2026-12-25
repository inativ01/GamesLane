using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <summary>
    /// Adds the cards a user chose in single games. Users with GamesLane cards, which every user had until they chose
    /// others, now have each game's default cards; those who saved Tile Rummy's options with playing cards keep GamesLane
    /// cards in Tile Rummy.
    /// </summary>
    public partial class AddPreferredCards : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GameCards",
                table: "Users",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Users" SET "GameCards" = 'TileRummy=New' WHERE "CardStyle" = 'New' AND "Id" IN
                    (SELECT "UserId" FROM "UserGameOptions" WHERE "GameType" = 'TileRummy' AND "Options" LIKE '%"look":"Cards"%');
                UPDATE "Users" SET "CardStyle" = 'Default' WHERE "CardStyle" = 'New';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE "Users" SET "CardStyle" = 'New' WHERE "CardStyle" <> 'Classic';
                """);

            migrationBuilder.DropColumn(
                name: "GameCards",
                table: "Users");
        }
    }
}
