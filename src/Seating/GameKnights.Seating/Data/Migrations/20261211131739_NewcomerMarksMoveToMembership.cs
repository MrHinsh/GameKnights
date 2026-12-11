using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Seating.Data.Migrations
{
    /// <summary>
    /// The newcomer marks move to Membership (FR-022b): each person Seating kept as marked new or not new gets
    /// the mark on their membership (Membership's NewcomerMarkInMembership migration adds the column, and
    /// Membership migrates before Seating). Seating's rows are kept as they were, so nothing is lost; nothing
    /// reads them any more.
    /// </summary>
    public partial class NewcomerMarksMoveToMembership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE membership_Membership SET NewcomerMark = 1
                WHERE NewcomerMark IS NULL AND upper(PersonId) IN (
                    SELECT upper(j.value) FROM (SELECT Value FROM seating_PlacementSetting WHERE Key = 'newcomers') s, json_each(s.Value) j);
                """);
            migrationBuilder.Sql("""
                UPDATE membership_Membership SET NewcomerMark = 0
                WHERE NewcomerMark IS NULL AND upper(PersonId) IN (
                    SELECT upper(j.value) FROM (SELECT Value FROM seating_PlacementSetting WHERE Key = 'not-newcomers') s, json_each(s.Value) j);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Seating's rows were never removed, so there is nothing to put back.
        }
    }
}
