using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserBlocks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BlockerKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BlockedKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BlockedName = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserBlocks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserReports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Details = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReporterKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReporterName = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReportedKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ReportedName = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ReportedIcon = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SessionId = table.Column<string>(type: "character varying(6)", maxLength: 6, nullable: false),
                    MessageNumber = table.Column<int>(type: "integer", nullable: true),
                    MessageText = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    RecentMessages = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Resolution = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UserSanctions",
                columns: table => new
                {
                    UserKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    BannedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RemovedName = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    RemovedIcon = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSanctions", x => x.UserKey);
                });

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_BlockedKey",
                table: "UserBlocks",
                column: "BlockedKey");

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_BlockerKey_BlockedKey",
                table: "UserBlocks",
                columns: new[] { "BlockerKey", "BlockedKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserReports_ReporterKey_CreatedAt",
                table: "UserReports",
                columns: new[] { "ReporterKey", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UserReports_ResolvedAt",
                table: "UserReports",
                column: "ResolvedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserBlocks");

            migrationBuilder.DropTable(
                name: "UserReports");

            migrationBuilder.DropTable(
                name: "UserSanctions");
        }
    }
}
