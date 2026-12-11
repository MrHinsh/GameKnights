using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.People.Data.Migrations
{
    /// <inheritdoc />
    public partial class NotificationsEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NotificationsEmail",
                table: "people_Person",
                type: "TEXT",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotificationsEmailConfirmed",
                table: "people_Person",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);

            // FR-027b (T251): everyone keeps getting emails where they did. An account's verified sign-in email
            // becomes its notifications email, confirmed; nothing else changes.
            migrationBuilder.Sql(
                "UPDATE people_Person SET NotificationsEmail = Email, NotificationsEmailConfirmed = 1 " +
                "WHERE Email IS NOT NULL AND TRIM(Email) <> '' AND NotificationsEmail IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NotificationsEmail",
                table: "people_Person");

            migrationBuilder.DropColumn(
                name: "NotificationsEmailConfirmed",
                table: "people_Person");
        }
    }
}
