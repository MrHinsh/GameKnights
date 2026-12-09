using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Selection.Data.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "selection_Ballot",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GameNightId = table.Column<Guid>(type: "TEXT", nullable: false),
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Channel = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    IsProxy = table.Column<bool>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    No = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Ok = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false),
                    Ranks = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_selection_Ballot", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "selection_ChosenGame",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GameNightId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Host = table.Column<Guid>(type: "TEXT", nullable: false),
                    MinPlayers = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxPlayers = table.Column<int>(type: "INTEGER", nullable: false),
                    Order = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_selection_ChosenGame", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "selection_Inbox",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Handler = table.Column<string>(type: "TEXT", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_selection_Inbox", x => new { x.EventId, x.Handler });
                });

            migrationBuilder.CreateTable(
                name: "selection_Nomination",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GameNightId = table.Column<Guid>(type: "TEXT", nullable: false),
                    HostPersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    GameId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Preferred = table.Column<bool>(type: "INTEGER", nullable: false),
                    MinPlayers = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxPlayers = table.Column<int>(type: "INTEGER", nullable: false),
                    CopyOwnerPersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Withdrawn = table.Column<bool>(type: "INTEGER", nullable: false),
                    Expansions = table.Column<string>(type: "TEXT", maxLength: 4000, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_selection_Nomination", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "selection_Outbox",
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
                    table.PrimaryKey("PK_selection_Outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "selection_Phase",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GameNightId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    OpensAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    ClosesAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Announced = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    ClosingSoonAnnounced = table.Column<bool>(type: "INTEGER", nullable: false),
                    Locked = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_selection_Phase", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_selection_Ballot_GameNightId_PersonId",
                table: "selection_Ballot",
                columns: new[] { "GameNightId", "PersonId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_selection_ChosenGame_GameNightId",
                table: "selection_ChosenGame",
                column: "GameNightId");

            migrationBuilder.CreateIndex(
                name: "IX_selection_Nomination_GameNightId",
                table: "selection_Nomination",
                column: "GameNightId");

            migrationBuilder.CreateIndex(
                name: "IX_selection_Outbox_DispatchedAt",
                table: "selection_Outbox",
                column: "DispatchedAt");

            migrationBuilder.CreateIndex(
                name: "IX_selection_Phase_GameNightId_Kind",
                table: "selection_Phase",
                columns: new[] { "GameNightId", "Kind" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "selection_Ballot");

            migrationBuilder.DropTable(
                name: "selection_ChosenGame");

            migrationBuilder.DropTable(
                name: "selection_Inbox");

            migrationBuilder.DropTable(
                name: "selection_Nomination");

            migrationBuilder.DropTable(
                name: "selection_Outbox");

            migrationBuilder.DropTable(
                name: "selection_Phase");
        }
    }
}
