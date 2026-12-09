using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <inheritdoc />
    public partial class OneClubLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // One club link replaces each night's open link (Membership owns it), so the per-night
            // link version and closed flag go; links made from them stop working.
            migrationBuilder.DropColumn(
                name: "OpenLinkClosed",
                table: "gamenights_GameNight");

            migrationBuilder.DropColumn(
                name: "OpenLinkVersion",
                table: "gamenights_GameNight");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OpenLinkClosed",
                table: "gamenights_GameNight",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "OpenLinkVersion",
                table: "gamenights_GameNight",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);
        }
    }
}
