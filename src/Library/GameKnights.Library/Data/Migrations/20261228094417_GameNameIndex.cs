using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Library.Data.Migrations
{
    /// <inheritdoc />
    public partial class GameNameIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_games_Game_BggId_Name",
                table: "games_Game",
                columns: new[] { "BggId", "Name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_games_Game_BggId_Name",
                table: "games_Game");
        }
    }
}
