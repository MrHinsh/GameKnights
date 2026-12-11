using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Library.Data.Migrations
{
    /// <inheritdoc />
    public partial class GameTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GameTypes",
                table: "games_Game",
                type: "TEXT",
                maxLength: 300,
                nullable: false,
                defaultValue: "[]");

            // One-off backfill (T248): every cached BGG game is made due, so the refresh worker reads its types from BGG
            // on its next runs; until then it shows as Unclassified. Games not on BGG are never refreshed and keep none.
            migrationBuilder.Sql("UPDATE games_Game SET FetchedAt = '2000-01-01 00:00:00+00:00' WHERE BggId IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GameTypes",
                table: "games_Game");
        }
    }
}
