using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GamesLane.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class LinkModerationKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<string>>(
                name: "RemovedIcons",
                table: "UserSanctions",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<List<string>>(
                name: "RemovedNames",
                table: "UserSanctions",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<List<string>>(
                name: "OtherReportedKeys",
                table: "UserReports",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<List<string>>(
                name: "OtherReporterKeys",
                table: "UserReports",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<Guid>(
                name: "GroupId",
                table: "UserBlocks",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.Sql("""
                UPDATE "UserSanctions" SET
                    "RemovedNames" = array_remove(ARRAY["RemovedName"]::text[], NULL),
                    "RemovedIcons" = array_remove(ARRAY["RemovedIcon"]::text[], NULL);
                UPDATE "UserBlocks" SET "GroupId" = "Id";
                """);

            migrationBuilder.DropColumn(
                name: "RemovedIcon",
                table: "UserSanctions");

            migrationBuilder.DropColumn(
                name: "RemovedName",
                table: "UserSanctions");

            migrationBuilder.CreateIndex(
                name: "IX_UserBlocks_GroupId",
                table: "UserBlocks",
                column: "GroupId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserBlocks_GroupId",
                table: "UserBlocks");

            migrationBuilder.DropColumn(
                name: "RemovedIcons",
                table: "UserSanctions");

            migrationBuilder.DropColumn(
                name: "RemovedNames",
                table: "UserSanctions");

            migrationBuilder.DropColumn(
                name: "OtherReportedKeys",
                table: "UserReports");

            migrationBuilder.DropColumn(
                name: "OtherReporterKeys",
                table: "UserReports");

            migrationBuilder.DropColumn(
                name: "GroupId",
                table: "UserBlocks");

            migrationBuilder.AddColumn<string>(
                name: "RemovedIcon",
                table: "UserSanctions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RemovedName",
                table: "UserSanctions",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }
    }
}
