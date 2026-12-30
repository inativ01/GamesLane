using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class KeepBannedNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BanId",
                table: "UserSanctions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BannedIcon",
                table: "UserSanctions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BannedName",
                table: "UserSanctions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            // Bans made before are named after the latest report they were made from.
            migrationBuilder.Sql("""
                UPDATE "UserSanctions" SET "BanId" = gen_random_uuid() WHERE "BannedAt" IS NOT NULL;
                UPDATE "UserSanctions" s SET "BanId" = r."Id", "BannedName" = r."ReportedName", "BannedIcon" = r."ReportedIcon"
                FROM "UserReports" r
                WHERE s."BannedAt" IS NOT NULL AND r."Id" = (
                    SELECT o."Id" FROM "UserReports" o
                    WHERE o."Resolution" = 'Banned' AND s."UserKey" = ANY(o."ReportedKey"::text || o."OtherReportedKeys")
                    ORDER BY o."ResolvedAt" DESC, o."Id" LIMIT 1);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BanId",
                table: "UserSanctions");

            migrationBuilder.DropColumn(
                name: "BannedIcon",
                table: "UserSanctions");

            migrationBuilder.DropColumn(
                name: "BannedName",
                table: "UserSanctions");
        }
    }
}
