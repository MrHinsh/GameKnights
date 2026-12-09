using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClubLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The club's one link starts at version 1, whose token is the invite link already shared,
            // so the organiser's page shows a working link at once and nothing shared stops working.
            migrationBuilder.AddColumn<int>(
                name: "ClubLinkVersion",
                table: "membership_ClubSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 1);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClubLinkVersion",
                table: "membership_ClubSettings");
        }
    }
}
