using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <inheritdoc />
    public partial class SeriesStrategiesAndTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SelectionMode",
                table: "gamenights_Series",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TableBuilding",
                table: "gamenights_Series",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Tables",
                table: "gamenights_Series",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SelectionMode",
                table: "gamenights_Series");

            migrationBuilder.DropColumn(
                name: "TableBuilding",
                table: "gamenights_Series");

            migrationBuilder.DropColumn(
                name: "Tables",
                table: "gamenights_Series");
        }
    }
}
