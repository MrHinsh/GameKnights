using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <summary>
    /// A night's own selection mode and default table building strategy (T070, T100). Nights already
    /// stored keep none, which reads as the club's.
    /// </summary>
    public partial class NightSelectionModeAndTableBuilding : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SelectionMode",
                table: "gamenights_GameNight",
                type: "TEXT",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TableBuilding",
                table: "gamenights_GameNight",
                type: "TEXT",
                maxLength: 64,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "SelectionMode", table: "gamenights_GameNight");
            migrationBuilder.DropColumn(name: "TableBuilding", table: "gamenights_GameNight");
        }
    }
}
