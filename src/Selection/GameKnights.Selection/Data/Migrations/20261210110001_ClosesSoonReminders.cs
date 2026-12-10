using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClosesSoonReminders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosingSoonAnnounced",
                table: "selection_Phase");

            migrationBuilder.AddColumn<string>(
                name: "Reminders",
                table: "selection_Phase",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RemindersSent",
                table: "selection_Phase",
                type: "TEXT",
                maxLength: 64,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Reminders",
                table: "selection_Phase");

            migrationBuilder.DropColumn(
                name: "RemindersSent",
                table: "selection_Phase");

            migrationBuilder.AddColumn<bool>(
                name: "ClosingSoonAnnounced",
                table: "selection_Phase",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }
    }
}
