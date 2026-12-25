using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <inheritdoc />
    public partial class OneWaitingListEntryPerPerson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Requests that arrived together could put someone on a list twice: they keep their first place there.
            migrationBuilder.Sql("""
                DELETE FROM "gamenights_WaitingListEntry" WHERE "Id" IN (
                    SELECT entry."Id" FROM (
                        SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "NightId", "PersonId" ORDER BY "Sequence", "AskedAt", "Id") AS "N"
                        FROM "gamenights_WaitingListEntry") AS entry
                    WHERE entry."N" > 1);

                -- On a night where two people share a place in the order, the order it had is written out, one place each.
                CREATE TEMP TABLE "placed" AS
                SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "NightId" ORDER BY "Sequence", "AskedAt", "Id") AS "Sequence"
                FROM "gamenights_WaitingListEntry" WHERE "NightId" IN (
                    SELECT "NightId" FROM "gamenights_WaitingListEntry" GROUP BY "NightId", "Sequence" HAVING COUNT(*) > 1);

                UPDATE "gamenights_WaitingListEntry" SET "Sequence" = (SELECT p."Sequence" FROM "placed" AS p WHERE p."Id" = "gamenights_WaitingListEntry"."Id")
                WHERE "Id" IN (SELECT "Id" FROM "placed");

                DROP TABLE "placed";
                """);

            migrationBuilder.DropIndex(
                name: "IX_gamenights_WaitingListEntry_NightId",
                table: "gamenights_WaitingListEntry");

            migrationBuilder.CreateIndex(
                name: "IX_gamenights_WaitingListEntry_NightId_PersonId",
                table: "gamenights_WaitingListEntry",
                columns: new[] { "NightId", "PersonId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_gamenights_WaitingListEntry_NightId_PersonId",
                table: "gamenights_WaitingListEntry");

            migrationBuilder.CreateIndex(
                name: "IX_gamenights_WaitingListEntry_NightId",
                table: "gamenights_WaitingListEntry",
                column: "NightId");
        }
    }
}
