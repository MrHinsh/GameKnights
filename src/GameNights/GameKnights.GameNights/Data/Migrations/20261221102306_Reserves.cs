using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameKnights.GameNights.Data.Migrations
{
    /// <inheritdoc />
    public partial class Reserves : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gamenights_Reserve",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    PersonId = table.Column<Guid>(type: "TEXT", nullable: false),
                    JoinedAt = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    Channel = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                    Place = table.Column<int>(type: "INTEGER", nullable: false),
                    NightId = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gamenights_Reserve", x => x.Id);
                    table.ForeignKey(
                        name: "FK_gamenights_Reserve_gamenights_GameNight_NightId",
                        column: x => x.NightId,
                        principalTable: "gamenights_GameNight",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_gamenights_Reserve_NightId",
                table: "gamenights_Reserve",
                column: "NightId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gamenights_Reserve");
        }
    }
}
