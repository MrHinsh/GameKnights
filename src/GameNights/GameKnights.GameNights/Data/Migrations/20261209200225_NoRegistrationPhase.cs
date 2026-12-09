using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <inheritdoc />
    public partial class NoRegistrationPhase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RegistrationClosedAt",
                table: "gamenights_GameNight");

            migrationBuilder.DropColumn(
                name: "RegistrationClosesAt",
                table: "gamenights_GameNight");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RegistrationClosedAt",
                table: "gamenights_GameNight",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RegistrationClosesAt",
                table: "gamenights_GameNight",
                type: "TEXT",
                nullable: true);
        }
    }
}
