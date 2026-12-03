using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddGamesAndUserGamePlays : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GameOrder",
                table: "Users");

            migrationBuilder.AddColumn<string>(
                name: "LikedGames",
                table: "Users",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Games",
                columns: table => new
                {
                    GameType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SortPriority = table.Column<int>(type: "integer", nullable: false),
                    IsPremium = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Games", x => x.GameType);
                });

            migrationBuilder.Sql("""
                INSERT INTO "Games" ("GameType", "SortPriority", "IsPremium")
                SELECT g."GameType", g."SortPriority", EXISTS (SELECT 1 FROM "PremiumGames" p WHERE p."GameType" = g."GameType")
                FROM (VALUES ('PokerHeist', 10), ('Backgammon', 20), ('RichManPoorMan', 30), ('FinalCard', 40), ('Yaniv', 50),
                    ('Hearts', 60), ('Spades', 70), ('Dominoes', 80), ('Rummy', 90), ('Spit', 100), ('Wazoo', 110),
                    ('TicTacToe', 120)) AS g ("GameType", "SortPriority");
                """);

            migrationBuilder.DropTable(
                name: "PremiumGames");

            migrationBuilder.CreateTable(
                name: "UserGamePlays",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    GameType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    PlayCount = table.Column<int>(type: "integer", nullable: false),
                    LastPlayedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserGamePlays", x => new { x.UserId, x.GameType });
                    table.ForeignKey(
                        name: "FK_UserGamePlays_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PremiumGames",
                columns: table => new
                {
                    GameType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PremiumGames", x => x.GameType);
                });

            migrationBuilder.Sql("""
                INSERT INTO "PremiumGames" ("GameType") SELECT "GameType" FROM "Games" WHERE "IsPremium";
                """);

            migrationBuilder.DropTable(
                name: "Games");

            migrationBuilder.DropTable(
                name: "UserGamePlays");

            migrationBuilder.DropColumn(
                name: "LikedGames",
                table: "Users");

            migrationBuilder.AddColumn<string>(
                name: "GameOrder",
                table: "Users",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);
        }
    }
}
