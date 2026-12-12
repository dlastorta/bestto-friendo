using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentBudgets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tournament_budget_revisions",
                columns: table => new
                {
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    FormulaVersion = table.Column<int>(type: "integer", nullable: false),
                    EstimatedPaidEntries = table.Column<int>(type: "integer", nullable: false),
                    ReservePercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    PreviousEntryFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    AppliedEntryFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_budget_revisions", x => new { x.TournamentId, x.Revision });
                    table.ForeignKey(
                        name: "FK_tournament_budget_revisions_players_ActorPlayerId",
                        column: x => x.ActorPlayerId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tournament_budget_revisions_tournament_ledgers_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "tournament_ledgers",
                        principalColumn: "TournamentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tournament_budget_lines",
                columns: table => new
                {
                    Category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_budget_lines", x => new { x.TournamentId, x.Revision, x.Category });
                    table.ForeignKey(
                        name: "FK_tournament_budget_lines_tournament_budget_revisions_Tournam~",
                        columns: x => new { x.TournamentId, x.Revision },
                        principalTable: "tournament_budget_revisions",
                        principalColumns: new[] { "TournamentId", "Revision" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_tournament_budget_revisions_ActorPlayerId",
                table: "tournament_budget_revisions",
                column: "ActorPlayerId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "tournament_budget_lines");

            migrationBuilder.DropTable(
                name: "tournament_budget_revisions");
        }
    }
}
