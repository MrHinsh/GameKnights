using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class BallotTeachAnswers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Teach",
                table: "selection_Ballot",
                type: "TEXT",
                maxLength: 4000,
                nullable: false,
                defaultValue: "{}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Teach",
                table: "selection_Ballot");
        }
    }
}
