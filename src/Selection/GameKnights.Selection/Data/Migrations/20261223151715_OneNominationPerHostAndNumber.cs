using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class OneNominationPerHostAndNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Requests that arrived together could give a host two games of one number. The first keeps it; each other takes the
            // lowest number that host has free, in the order they were made (rowid). Worked out whole before any number changes.
            migrationBuilder.Sql("""
                CREATE TEMP TABLE "renumbered" AS
                WITH RECURSIVE
                live AS (
                    SELECT "Id", "GameNightId" AS night, "HostPersonId" AS host, "Number" AS number, rowid AS made,
                        ROW_NUMBER() OVER (PARTITION BY "GameNightId", "HostPersonId", "Number" ORDER BY rowid) AS copy
                    FROM "selection_Nomination" WHERE "Withdrawn" = 0),
                hosts AS (SELECT night, host, COUNT(*) AS games FROM live GROUP BY night, host HAVING MAX(copy) > 1),
                numbers AS (
                    SELECT night, host, games, 1 AS n FROM hosts
                    UNION ALL
                    SELECT night, host, games, n + 1 FROM numbers WHERE n < games),
                free AS (
                    SELECT night, host, n, ROW_NUMBER() OVER (PARTITION BY night, host ORDER BY n) AS turn FROM numbers
                    WHERE NOT EXISTS (SELECT 1 FROM live WHERE live.night = numbers.night AND live.host = numbers.host AND live.number = numbers.n)),
                extra AS (
                    SELECT "Id", night, host, ROW_NUMBER() OVER (PARTITION BY night, host ORDER BY number, made) AS turn FROM live WHERE copy > 1)
                SELECT extra."Id" AS "Id", free.n AS "Number"
                FROM extra JOIN free ON free.night = extra.night AND free.host = extra.host AND free.turn = extra.turn;

                UPDATE "selection_Nomination" SET "Number" = (SELECT r."Number" FROM "renumbered" AS r WHERE r."Id" = "selection_Nomination"."Id")
                WHERE "Id" IN (SELECT "Id" FROM "renumbered");

                DROP TABLE "renumbered";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_selection_Nomination_GameNightId_HostPersonId_Number",
                table: "selection_Nomination",
                columns: new[] { "GameNightId", "HostPersonId", "Number" },
                unique: true,
                filter: "\"Withdrawn\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_selection_Nomination_GameNightId_HostPersonId_Number",
                table: "selection_Nomination");
        }
    }
}
