using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Stats.Data.Migrations
{
    /// <inheritdoc />
    public partial class MyCollectionAndWeight : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_stats_StatsSheet_Period_PersonId",
                table: "stats_StatsSheet");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "stats_StatsSheet",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "stats_StatsSource",
                columns: table => new
                {
                    Name = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    Version = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stats_StatsSource", x => x.Name);
                });

            migrationBuilder.CreateIndex(
                name: "IX_stats_StatsSheet_Period_PersonId_Kind",
                table: "stats_StatsSheet",
                columns: new[] { "Period", "PersonId", "Kind" },
                unique: true);

            // Every stored period lacks "Your weight": mark them all out of date so the worker recomputes them.
            migrationBuilder.Sql("DELETE FROM \"stats_StaleStats\" WHERE \"Period\" = '*';");
            migrationBuilder.InsertData(
                table: "stats_StaleStats",
                columns: new[] { "Period", "MarkedAt" },
                values: new object[] { "*", new System.DateTimeOffset(2026, 12, 11, 0, 0, 0, System.TimeSpan.Zero) });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "stats_StatsSource");

            migrationBuilder.DropIndex(
                name: "IX_stats_StatsSheet_Period_PersonId_Kind",
                table: "stats_StatsSheet");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "stats_StatsSheet");

            migrationBuilder.CreateIndex(
                name: "IX_stats_StatsSheet_Period_PersonId",
                table: "stats_StatsSheet",
                columns: new[] { "Period", "PersonId" },
                unique: true);
        }
    }
}
