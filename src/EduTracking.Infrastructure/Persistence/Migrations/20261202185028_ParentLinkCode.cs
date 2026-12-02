using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduTracking.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ParentLinkCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ParentLinkCode",
                table: "Students",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ParentLinkCodeExpiresAtUtc",
                table: "Students",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ParentLinkCode",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "ParentLinkCodeExpiresAtUtc",
                table: "Students");
        }
    }
}
