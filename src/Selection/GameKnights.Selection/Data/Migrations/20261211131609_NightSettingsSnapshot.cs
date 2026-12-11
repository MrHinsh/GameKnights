using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class NightSettingsSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "selection_NightSettings",
                columns: table => new
                {
                    GameNightId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Mode = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    MaxNominationsPerHost = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxRanks = table.Column<int>(type: "INTEGER", nullable: false),
                    PointsFirst = table.Column<decimal>(type: "TEXT", nullable: false),
                    PointsSecond = table.Column<decimal>(type: "TEXT", nullable: false),
                    PointsThird = table.Column<decimal>(type: "TEXT", nullable: false),
                    PointsOk = table.Column<decimal>(type: "TEXT", nullable: false),
                    TakenAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_selection_NightSettings", x => x.GameNightId);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "selection_NightSettings");
        }
    }
}
