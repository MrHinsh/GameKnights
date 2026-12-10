using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.People.Data.Migrations
{
    /// <inheritdoc />
    public partial class BggUsername : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BggUsername",
                table: "people_Person",
                type: "TEXT",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BggUsername",
                table: "people_Person");
        }
    }
}
