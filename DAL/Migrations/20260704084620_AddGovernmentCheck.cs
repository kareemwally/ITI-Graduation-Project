using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddGovernmentCheck : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GovCheckStatus",
                table: "VerificationCases",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "GovCheckedAt",
                table: "VerificationCases",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "GovCheckedByAdminId",
                table: "VerificationCases",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GovNotes",
                table: "VerificationCases",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GovPayload",
                table: "VerificationCases",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GovReference",
                table: "VerificationCases",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GovCheckStatus",
                table: "VerificationCases");

            migrationBuilder.DropColumn(
                name: "GovCheckedAt",
                table: "VerificationCases");

            migrationBuilder.DropColumn(
                name: "GovCheckedByAdminId",
                table: "VerificationCases");

            migrationBuilder.DropColumn(
                name: "GovNotes",
                table: "VerificationCases");

            migrationBuilder.DropColumn(
                name: "GovPayload",
                table: "VerificationCases");

            migrationBuilder.DropColumn(
                name: "GovReference",
                table: "VerificationCases");
        }
    }
}
