using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.Library.Data.Migrations
{
    /// <inheritdoc />
    public partial class MemberCollections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "games_MemberCollection",
                columns: table => new
                {
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BggUsername = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    State = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    DueAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                    LastSyncedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                    Problem = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_games_MemberCollection", x => x.PersonId);
                });

            migrationBuilder.CreateTable(
                name: "games_CollectionEntry",
                columns: table => new
                {
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    BggId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    Owned = table.Column<bool>(type: "INTEGER", nullable: false),
                    WantToPlay = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_games_CollectionEntry", x => new { x.PersonId, x.BggId });
                    table.ForeignKey(
                        name: "FK_games_CollectionEntry_games_MemberCollection_PersonId",
                        column: x => x.PersonId,
                        principalTable: "games_MemberCollection",
                        principalColumn: "PersonId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_games_CollectionEntry_BggId",
                table: "games_CollectionEntry",
                column: "BggId");

            migrationBuilder.CreateIndex(
                name: "IX_games_MemberCollection_DueAt",
                table: "games_MemberCollection",
                column: "DueAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "games_CollectionEntry");

            migrationBuilder.DropTable(
                name: "games_MemberCollection");
        }
    }
}
