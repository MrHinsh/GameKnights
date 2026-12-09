using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeriesAndOptionalCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "Capacity",
                table: "gamenights_GameNight",
                type: "INTEGER",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "INTEGER");

            migrationBuilder.AddColumn<string>(
                name: "Name",
                table: "gamenights_GameNight",
                type: "TEXT",
                maxLength: 200,
                nullable: true);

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

            migrationBuilder.CreateTable(
                name: "gamenights_Series",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Weekday = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    EveryWeeks = table.Column<int>(type: "INTEGER", nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    ClosingTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    Venue = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    Capacity = table.Column<int>(type: "INTEGER", nullable: true),
                    FirstNight = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    LastNight = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Skipped = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    PhaseSchedule = table.Column<string>(type: "TEXT", maxLength: 400, nullable: true),
                    Ended = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gamenights_Series", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_gamenights_GameNight_SeriesId",
                table: "gamenights_GameNight",
                column: "SeriesId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gamenights_Series");

            migrationBuilder.DropIndex(
                name: "IX_gamenights_GameNight_SeriesId",
                table: "gamenights_GameNight");

            migrationBuilder.DropColumn(
                name: "Name",
                table: "gamenights_GameNight");

            migrationBuilder.DropColumn(
                name: "RegistrationClosedAt",
                table: "gamenights_GameNight");

            migrationBuilder.DropColumn(
                name: "RegistrationClosesAt",
                table: "gamenights_GameNight");

            migrationBuilder.AlterColumn<int>(
                name: "Capacity",
                table: "gamenights_GameNight",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "INTEGER",
                oldNullable: true);
        }
    }
}
