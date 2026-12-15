using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class AuditOriginAndVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Origin",
                table: "membership_AuditEntry",
                type: "TEXT",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Visibility",
                table: "membership_AuditEntry",
                type: "TEXT",
                maxLength: 16,
                nullable: false,
                defaultValue: "Standard");

            // Entries already kept stay as they are; Keep-apart ones become restricted, so the list never names a pair.
            // Their origin was not recorded and is left empty, never guessed from the channel.
            migrationBuilder.Sql("UPDATE \"membership_AuditEntry\" SET \"Visibility\" = 'Restricted' WHERE \"Subject\" LIKE '%KeepApart%' OR \"Action\" LIKE '%KeepApart%';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Origin",
                table: "membership_AuditEntry");

            migrationBuilder.DropColumn(
                name: "Visibility",
                table: "membership_AuditEntry");
        }
    }
}
