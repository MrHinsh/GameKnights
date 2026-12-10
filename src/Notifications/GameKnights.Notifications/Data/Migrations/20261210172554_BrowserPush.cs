using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Notifications.Data.Migrations
{
    /// <inheritdoc />
    public partial class BrowserPush : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_notifications_Message_EventId_PersonId",
                table: "notifications_Message");

            migrationBuilder.AddColumn<string>(
                name: "Channel",
                table: "notifications_Message",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                defaultValue: "Email");

            migrationBuilder.AddColumn<string>(
                name: "BrowserOn",
                table: "notifications_ChannelPreference",
                type: "TEXT",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "notifications_PushSubscription",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Endpoint = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: false),
                    P256dh = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Auth = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications_PushSubscription", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notifications_Message_EventId_PersonId_Channel_Address",
                table: "notifications_Message",
                columns: new[] { "EventId", "PersonId", "Channel", "Address" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notifications_PushSubscription_PersonId",
                table: "notifications_PushSubscription",
                column: "PersonId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notifications_PushSubscription");

            migrationBuilder.DropIndex(
                name: "IX_notifications_Message_EventId_PersonId_Channel_Address",
                table: "notifications_Message");

            migrationBuilder.DropColumn(
                name: "Channel",
                table: "notifications_Message");

            migrationBuilder.DropColumn(
                name: "BrowserOn",
                table: "notifications_ChannelPreference");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_Message_EventId_PersonId",
                table: "notifications_Message",
                columns: new[] { "EventId", "PersonId" },
                unique: true);
        }
    }
}
