using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.People.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNightPresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NightPresentation",
                table: "people_Person",
                type: "TEXT",
                maxLength: 16,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NightPresentation",
                table: "people_Person");
        }
    }
}
