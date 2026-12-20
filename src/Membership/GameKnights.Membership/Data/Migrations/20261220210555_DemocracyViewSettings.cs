using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class DemocracyViewSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DemocracyDefaultView",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "SheetView"); // #113: an existing club starts on Sheet view

            migrationBuilder.AddColumn<bool>(
                name: "ShowViewSwitch",
                table: "membership_ClubSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true); // #113: and shows the view switch
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DemocracyDefaultView",
                table: "membership_ClubSettings");

            migrationBuilder.DropColumn(
                name: "ShowViewSwitch",
                table: "membership_ClubSettings");
        }
    }
}
