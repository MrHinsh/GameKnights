using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.People.Data.Migrations
{
    /// <inheritdoc />
    public partial class FeedbackGivenAtTicks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<long>(
                name: "GivenAt",
                table: "people_Feedback",
                type: "INTEGER",
                nullable: false,
                oldClrType: typeof(DateTimeOffset),
                oldType: "TEXT");

            // Rows kept as text ("2026-12-21 12:00:00.1234567+00:00") become UTC ticks; datetime() reads the offset and
            // gives UTC. Only the fraction of a second is dropped; every row is kept.
            migrationBuilder.Sql(
                "UPDATE \"people_Feedback\" SET \"GivenAt\" = CAST(strftime('%s', datetime(\"GivenAt\")) AS INTEGER) * 10000000 + 621355968000000000 " +
                "WHERE typeof(\"GivenAt\") = 'text';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Ticks back to the text form EF Core keeps for DateTimeOffset on SQLite, in UTC.
            migrationBuilder.Sql(
                "UPDATE \"people_Feedback\" SET \"GivenAt\" = strftime('%Y-%m-%d %H:%M:%S', (\"GivenAt\" - 621355968000000000) / 10000000, 'unixepoch') || '+00:00' " +
                "WHERE typeof(\"GivenAt\") = 'integer';");

            migrationBuilder.AlterColumn<DateTimeOffset>(
                name: "GivenAt",
                table: "people_Feedback",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "INTEGER");
        }
    }
}
