using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class NoClubWeekdayOrStartTime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MeetingDay",
                table: "membership_ClubSettings");

            migrationBuilder.DropColumn(
                name: "StartTime",
                table: "membership_ClubSettings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MeetingDay",
                table: "membership_ClubSettings",
                type: "TEXT",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "StartTime",
                table: "membership_ClubSettings",
                type: "TEXT",
                nullable: false,
                defaultValue: new TimeOnly(0, 0, 0));
        }
    }
}
