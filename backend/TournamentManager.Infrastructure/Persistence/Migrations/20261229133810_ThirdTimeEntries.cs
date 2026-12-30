using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ThirdTimeEntries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "third_time_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    GuestId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    Detail = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Participants = table.Column<Guid[]>(type: "uuid[]", nullable: true),
                    Voids = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_third_time_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_third_time_entries_players_ActorPlayerId",
                        column: x => x.ActorPlayerId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_third_time_entries_third_time_events_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "third_time_events",
                        principalColumn: "TournamentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_third_time_entries_ActorPlayerId",
                table: "third_time_entries",
                column: "ActorPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_third_time_entries_TournamentId_Number",
                table: "third_time_entries",
                columns: new[] { "TournamentId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DO $$ BEGIN IF EXISTS (SELECT 1 FROM third_time_entries) THEN RAISE EXCEPTION 'Hay movimientos de tercer tiempo'; END IF; END $$;");
            migrationBuilder.DropTable(
                name: "third_time_entries");
        }
    }
}
