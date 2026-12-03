using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <summary>
    /// Renames the game type in sessions, saved options, play and activity stats, the game catalog, user game plays,
    /// and users' liked games.
    /// </summary>
    public partial class RenameFiveDiceType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Rename(migrationBuilder, "Wazoo", "FiveDice");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Rename(migrationBuilder, "FiveDice", "Wazoo");

        private static void Rename(MigrationBuilder migrationBuilder, string from, string to)
        {
            foreach (var table in new[] { "Sessions", "UserGameOptions", "GamePlays", "ActivityCounts", "Games", "UserGamePlays" })
            {
                migrationBuilder.Sql($"""UPDATE "{table}" SET "GameType" = '{to}' WHERE "GameType" = '{from}';""");
            }

            migrationBuilder.Sql($"""
                UPDATE "Users" SET "LikedGames" = regexp_replace("LikedGames", '(^|,){from}(,|$)', '\1{to}\2')
                WHERE "LikedGames" ~ '(^|,){from}(,|$)';
                """);
        }
    }
}
