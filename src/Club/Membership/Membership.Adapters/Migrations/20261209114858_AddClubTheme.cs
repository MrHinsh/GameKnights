using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BoardGameClub.Membership.Adapters.Migrations
{
    /// <inheritdoc />
    public partial class AddClubTheme : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Theme",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Neutral");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Theme",
                table: "membership_ClubSettings");
        }
    }
}
