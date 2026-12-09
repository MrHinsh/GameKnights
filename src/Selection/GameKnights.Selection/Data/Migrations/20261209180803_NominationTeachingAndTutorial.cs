using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class NominationTeachingAndTutorial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Teaching",
                table: "selection_Nomination",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "WatchVideo");

            migrationBuilder.AddColumn<string>(
                name: "TutorialLink",
                table: "selection_Nomination",
                type: "TEXT",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Teaching",
                table: "selection_Nomination");

            migrationBuilder.DropColumn(
                name: "TutorialLink",
                table: "selection_Nomination");
        }
    }
}
