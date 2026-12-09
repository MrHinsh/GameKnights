using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Library.Data.Migrations
{
    /// <inheritdoc />
    public partial class GameMechanismsAndDescription : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "games_Game",
                type: "TEXT",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mechanisms",
                table: "games_Game",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "games_Game");

            migrationBuilder.DropColumn(
                name: "Mechanisms",
                table: "games_Game");
        }
    }
}
