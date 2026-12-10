using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class FirstRunPersonIsSystemAdmin : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A club set up before the role existed is never left without a system admin (FR-050; T212):
            // the role goes to the person who ran first run, the club's earliest-joined organiser (only first run makes the first one).
            migrationBuilder.Sql("""
                UPDATE "membership_Membership" SET "IsSystemAdmin" = 1
                WHERE "PersonId" = (
                    SELECT "PersonId" FROM "membership_Membership"
                    WHERE "Role" = 'Organiser'
                    ORDER BY "JoinedAt" LIMIT 1);
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
