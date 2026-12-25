using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <summary>
    /// Splits Rummy into Tile Rummy and Classic Rummy: Rummy's catalog row, play counts, activity counts and saved option
    /// choices become Tile Rummy's (saved option choices of the Classic style become Classic Rummy's), and Classic Rummy is
    /// added right after it, with Rummy's premium setting. Users who liked Rummy like Tile Rummy. Saved Rummy sessions, which
    /// no longer load, and the saved games that point to them are deleted. An earlier game was also called TileRummy: its
    /// counts are added to Rummy's, and its saved option choices are deleted where the user has Rummy's.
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
                UPDATE "GamePlays" r SET "Count" = r."Count" + t."Count" FROM "GamePlays" t
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."Day" = r."Day";
                DELETE FROM "GamePlays" t USING "GamePlays" r
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."Day" = r."Day";
                UPDATE "GamePlays" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "UserGamePlays" r SET "PlayCount" = r."PlayCount" + t."PlayCount",
                    "LastPlayedAt" = GREATEST(r."LastPlayedAt", t."LastPlayedAt") FROM "UserGamePlays" t
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."UserId" = r."UserId";
                DELETE FROM "UserGamePlays" t USING "UserGamePlays" r
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."UserId" = r."UserId";
                UPDATE "UserGamePlays" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "ActivityCounts" r SET "Count" = r."Count" + t."Count" FROM "ActivityCounts" t
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."Day" = r."Day" AND t."Event" = r."Event"
                    AND t."Detail" = r."Detail";
                DELETE FROM "ActivityCounts" t USING "ActivityCounts" r
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."Day" = r."Day" AND t."Event" = r."Event"
                    AND t."Detail" = r."Detail";
                UPDATE "ActivityCounts" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "UserGameOptions" SET "GameType" = 'ClassicRummy' WHERE "GameType" = 'Rummy' AND "Options" LIKE '%"style":"Classic"%';
                DELETE FROM "UserGameOptions" t USING "UserGameOptions" r
                    WHERE r."GameType" = 'Rummy' AND t."GameType" = 'TileRummy' AND t."UserId" = r."UserId";
                UPDATE "UserGameOptions" SET "GameType" = 'TileRummy' WHERE "GameType" = 'Rummy';
                UPDATE "Users" SET "LikedGames" = regexp_replace("LikedGames", '(^|,)Rummy(,|$)', '\1TileRummy\2')
                    WHERE "LikedGames" ~ '(^|,)Rummy(,|$)';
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
                UPDATE "Users" SET "LikedGames" = regexp_replace("LikedGames", '(^|,)TileRummy(,|$)', '\1Rummy\2')
                    WHERE "LikedGames" ~ '(^|,)TileRummy(,|$)';
                """);
        }
    }
}
