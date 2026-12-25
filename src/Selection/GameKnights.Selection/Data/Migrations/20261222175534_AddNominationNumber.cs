using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddNominationNumber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Number",
                table: "selection_Nomination",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            // Each host's nominations on a night, in the order they were made (rowid), from 1; withdrawn ones are numbered
            // apart, so they hold no number a later game can't use.
            migrationBuilder.Sql("""
                UPDATE "selection_Nomination" SET "Number" = (
                    SELECT numbered."N" FROM (
                        SELECT "Id", ROW_NUMBER() OVER (PARTITION BY "GameNightId", "HostPersonId", "Withdrawn" ORDER BY rowid) AS "N"
                        FROM "selection_Nomination") AS numbered
                    WHERE numbered."Id" = "selection_Nomination"."Id");
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Number",
                table: "selection_Nomination");
        }
    }
}
