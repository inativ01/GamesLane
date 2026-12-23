using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <summary>
    /// Splits Rummy into Tile Rummy and Classic Rummy: Rummy's catalog row, play counts, activity counts and saved option
    /// choices become Tile Rummy's (saved option choices of the Classic style become Classic Rummy's), and Classic Rummy is
    /// added right after it, with Rummy's premium setting. Saved Rummy sessions, which no longer load, and the saved games
    /// that point to them are deleted.
    /// </summary>
    public partial class SplitRummy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                INSERT INTO "Games" ("GameType", "SortPriority", "IsPremium")
                SELECT 'ClassicRummy', "SortPriority" + 5, "IsPremium" FROM "Games" WHERE "GameType" = 'Rummy'
                ON CONFLICT ("GameType") DO NOTHING;
                UPDATE "Games" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "GamePlays" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "UserGamePlays" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "ActivityCounts" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "UserGameOptions" SET "GameType" = 'ClassicRummy' WHERE "GameType" = 'Rummy' AND "Options" LIKE '%"style":"Classic"%';
                UPDATE "UserGameOptions" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                DELETE FROM "SavedGames" WHERE "SessionId" IN (SELECT "Id" FROM "Sessions" WHERE "GameType" = 'Rummy');
                DELETE FROM "Sessions" WHERE "GameType" = 'Rummy';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM "Games" WHERE "GameType" = 'ClassicRummy';
                DELETE FROM "GamePlays" WHERE "GameType" = 'ClassicRummy';
                DELETE FROM "UserGamePlays" WHERE "GameType" = 'ClassicRummy';
                DELETE FROM "ActivityCounts" WHERE "GameType" = 'ClassicRummy';
                DELETE FROM "UserGameOptions" WHERE "GameType" = 'ClassicRummy';
                DELETE FROM "SavedGames" WHERE "SessionId" IN (SELECT "Id" FROM "Sessions" WHERE "GameType" IN ('TileRummy', 'ClassicRummy'));
                DELETE FROM "Sessions" WHERE "GameType" IN ('TileRummy', 'ClassicRummy');
                UPDATE "Games" SET "GameType" = 'Rummy' WHERE "GameType" = 'TileRummy';
                UPDATE "GamePlays" SET "GameType" = 'Rummy' WHERE "GameType" = 'TileRummy';
                UPDATE "UserGamePlays" SET "GameType" = 'Rummy' WHERE "GameType" = 'TileRummy';
                UPDATE "ActivityCounts" SET "GameType" = 'Rummy' WHERE "GameType" = 'TileRummy';
                UPDATE "UserGameOptions" SET "GameType" = 'Rummy' WHERE "GameType" = 'TileRummy';
                """);
        }
    }
}
