using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Membership.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "membership_AuditEntry",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Actor = table.Column<Guid>(type: "TEXT", nullable: true),
                    Channel = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Action = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    Subject = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                    Before = table.Column<string>(type: "TEXT", nullable: true),
                    After = table.Column<string>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_membership_AuditEntry", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "membership_ClubSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Venue = table.Column<string>(type: "TEXT", maxLength: 400, nullable: false),
                    StartTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    ClosingTime = table.Column<TimeOnly>(type: "TEXT", nullable: false),
                    MeetingDay = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    TimeZone = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    AverageTableSize = table.Column<int>(type: "INTEGER", nullable: false),
                    Tables = table.Column<int>(type: "INTEGER", nullable: false),
                    TeachAllowanceMinutes = table.Column<int>(type: "INTEGER", nullable: false),
                    ScoringMethod = table.Column<string>(type: "TEXT", maxLength: 8, nullable: false),
                    BordaFirst = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    BordaSecond = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    BordaThird = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    BordaOk = table.Column<decimal>(type: "TEXT", precision: 5, scale: 2, nullable: false),
                    MaxNominationsPerHost = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxRanks = table.Column<int>(type: "INTEGER", nullable: false),
                    Theme = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false, defaultValue: "Neutral"),
                    SetUpComplete = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_membership_ClubSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "membership_Inbox",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Handler = table.Column<string>(type: "TEXT", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_membership_Inbox", x => new { x.EventId, x.Handler });
                });

            migrationBuilder.CreateTable(
                name: "membership_Membership",
                columns: table => new
                {
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Role = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_membership_Membership", x => x.PersonId);
                });

            migrationBuilder.CreateTable(
                name: "membership_Outbox",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Type = table.Column<string>(type: "TEXT", nullable: false),
                    Payload = table.Column<string>(type: "TEXT", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    DispatchedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_membership_Outbox", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_membership_AuditEntry_EventId",
                table: "membership_AuditEntry",
                column: "EventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_membership_Outbox_DispatchedAt",
                table: "membership_Outbox",
                column: "DispatchedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "membership_AuditEntry");

            migrationBuilder.DropTable(
                name: "membership_ClubSettings");

            migrationBuilder.DropTable(
                name: "membership_Inbox");

            migrationBuilder.DropTable(
                name: "membership_Membership");

            migrationBuilder.DropTable(
                name: "membership_Outbox");
        }
    }
}
