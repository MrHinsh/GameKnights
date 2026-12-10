using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.People.Data.Migrations
{
    /// <inheritdoc />
    public partial class TestAccountLinks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "people_TestAccountLink",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Email = table.Column<string>(type: "TEXT", maxLength: 320, nullable: true),
                    Roles = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Provider = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                    Subject = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_people_TestAccountLink", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_people_TestAccountLink_Email",
                table: "people_TestAccountLink",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_people_TestAccountLink_PersonId",
                table: "people_TestAccountLink",
                column: "PersonId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "people_TestAccountLink");
        }
    }
}
