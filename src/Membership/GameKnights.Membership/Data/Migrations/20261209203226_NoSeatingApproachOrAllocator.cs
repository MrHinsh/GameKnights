using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class NoSeatingApproachOrAllocator : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Allocator",
                table: "membership_ClubSettings");

            migrationBuilder.DropColumn(
                name: "SeatingApproach",
                table: "membership_ClubSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Allocator",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "Manual");

            migrationBuilder.AddColumn<string>(
                name: "SeatingApproach",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "AllocatorWithReview");
        }
    }
}
