using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HasaLab.Data.Migrations
{
    /// <inheritdoc />
    public partial class SessionControls : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsRemoved",
                table: "SessionStudent",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ExtraMinutes",
                table: "LabSession",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PausedAt",
                table: "LabSession",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PausedSeconds",
                table: "LabSession",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "TimeUpAt",
                table: "LabSession",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsRemoved",
                table: "SessionStudent");

            migrationBuilder.DropColumn(
                name: "ExtraMinutes",
                table: "LabSession");

            migrationBuilder.DropColumn(
                name: "PausedAt",
                table: "LabSession");

            migrationBuilder.DropColumn(
                name: "PausedSeconds",
                table: "LabSession");

            migrationBuilder.DropColumn(
                name: "TimeUpAt",
                table: "LabSession");
        }
    }
}
