using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Seating.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProposalsGamesToRunAndPoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GamesToRun",
                table: "seating_SeatingPlan",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Points",
                table: "seating_SeatingPlan",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Proposals",
                table: "seating_SeatingPlan",
                type: "TEXT",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GamesToRun",
                table: "seating_SeatingPlan");

            migrationBuilder.DropColumn(
                name: "Points",
                table: "seating_SeatingPlan");

            migrationBuilder.DropColumn(
                name: "Proposals",
                table: "seating_SeatingPlan");
        }
    }
}
