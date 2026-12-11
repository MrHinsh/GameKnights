using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Library.Data.Migrations
{
    /// <inheritdoc />
    public partial class CollectionQueryableTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Board 21: a game's types and mechanisms become EF primitive collections, queried in SQL (json_each on SQLite,
            // OPENJSON on SQL Server) for the Collection's filters. They stay the same JSON arrays in the same columns,
            // so every stored value is kept and nothing is rewritten.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
