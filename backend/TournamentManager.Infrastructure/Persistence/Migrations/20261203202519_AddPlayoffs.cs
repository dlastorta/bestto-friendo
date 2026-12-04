using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlayoffs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PlayoffBracketId",
                table: "tournament_lifecycle_events",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid[]>(
                name: "playoff_match_ids",
                table: "tournament_lifecycle_events",
                type: "uuid[]",
                nullable: false,
                defaultValue: new Guid[0]);

            migrationBuilder.AddColumn<int[]>(
                name: "playoff_result_numbers",
                table: "tournament_lifecycle_events",
                type: "integer[]",
                nullable: false,
                defaultValue: new int[0]);

            migrationBuilder.CreateTable(
                name: "playoff_brackets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<int>(type: "integer", nullable: false),
                    AlgorithmVersion = table.Column<int>(type: "integer", nullable: false),
                    SourceMatchesVersion = table.Column<int>(type: "integer", nullable: false),
                    SourceResultsVersion = table.Column<int>(type: "integer", nullable: false),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    StartedByPlayerId = table.Column<Guid>(type: "uuid", nullable: true),
                    seed_order = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    source_positions = table.Column<int[]>(type: "integer[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_playoff_brackets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_playoff_brackets_players_ActorPlayerId",
                        column: x => x.ActorPlayerId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_playoff_brackets_tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "playoff_matches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BracketId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<int>(type: "integer", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    PlayerOneId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlayerTwoId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_playoff_matches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_playoff_matches_players_PlayerOneId",
                        column: x => x.PlayerOneId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_playoff_matches_players_PlayerTwoId",
                        column: x => x.PlayerTwoId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_playoff_matches_playoff_brackets_BracketId",
                        column: x => x.BracketId,
                        principalTable: "playoff_brackets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "playoff_results",
                columns: table => new
                {
                    MatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Outcome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    RecordedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_playoff_results", x => new { x.MatchId, x.Number });
                    table.ForeignKey(
                        name: "FK_playoff_results_playoff_matches_MatchId",
                        column: x => x.MatchId,
                        principalTable: "playoff_matches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_playoff_brackets_ActorPlayerId",
                table: "playoff_brackets",
                column: "ActorPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_playoff_brackets_TournamentId_Revision",
                table: "playoff_brackets",
                columns: new[] { "TournamentId", "Revision" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_playoff_matches_BracketId_Stage_Slot",
                table: "playoff_matches",
                columns: new[] { "BracketId", "Stage", "Slot" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_playoff_matches_PlayerOneId",
                table: "playoff_matches",
                column: "PlayerOneId");

            migrationBuilder.CreateIndex(
                name: "IX_playoff_matches_PlayerTwoId",
                table: "playoff_matches",
                column: "PlayerTwoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM playoff_brackets) THEN
                        RAISE EXCEPTION 'No se puede revertir AddPlayoffs: existe historial de playoffs.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "playoff_results");

            migrationBuilder.DropTable(
                name: "playoff_matches");

            migrationBuilder.DropTable(
                name: "playoff_brackets");

            migrationBuilder.DropColumn(
                name: "PlayoffBracketId",
                table: "tournament_lifecycle_events");

            migrationBuilder.DropColumn(
                name: "playoff_match_ids",
                table: "tournament_lifecycle_events");

            migrationBuilder.DropColumn(
                name: "playoff_result_numbers",
                table: "tournament_lifecycle_events");
        }
    }
}
