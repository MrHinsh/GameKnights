using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClubTableBuildingDefault : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TableBuilding",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "ByHand");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TableBuilding",
                table: "membership_ClubSettings");
        }
    }
}
