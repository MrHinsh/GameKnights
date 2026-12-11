using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.People.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClaimName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "ClaimNoticeDismissed",
                table: "people_Person",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClaimStepDoneAt",
                table: "people_Person",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimedPersonId",
                table: "people_Person",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClaimNoticeDismissed",
                table: "people_Person");

            migrationBuilder.DropColumn(
                name: "ClaimStepDoneAt",
                table: "people_Person");

            migrationBuilder.DropColumn(
                name: "ClaimedPersonId",
                table: "people_Person");
        }
    }
}
