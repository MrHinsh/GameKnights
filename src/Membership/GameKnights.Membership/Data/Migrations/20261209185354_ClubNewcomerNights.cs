using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClubNewcomerNights : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "NewcomerNights",
                table: "membership_ClubSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 3);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NewcomerNights",
                table: "membership_ClubSettings");
        }
    }
}
