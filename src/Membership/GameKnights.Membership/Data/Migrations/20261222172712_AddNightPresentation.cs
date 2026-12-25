using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNightPresentation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NightPresentation",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "whole-night"); // #113: an existing club starts on the whole night

            migrationBuilder.AddColumn<bool>(
                name: "OfferNightPresentationChoice",
                table: "membership_ClubSettings",
                type: "INTEGER",
                nullable: false,
                defaultValue: true); // #113: and offers the switch
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NightPresentation",
                table: "membership_ClubSettings");

            migrationBuilder.DropColumn(
                name: "OfferNightPresentationChoice",
                table: "membership_ClubSettings");
        }
    }
}
