using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <summary>
    /// Adds Speed, until now a style of Spit, to the game catalog: right after Spit in the list of games, and not premium.
    /// </summary>
    public partial class AddSpeedGame : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "Games" ("GameType", "SortPriority", "IsPremium") VALUES ('Speed', 105, FALSE)
                ON CONFLICT ("GameType") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DELETE FROM "Games" WHERE "GameType" = 'Speed';""");
        }
    }
}
