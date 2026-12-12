using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClientsAndTournamentFinance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "platform_clients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Origin = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Host = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    ConnectionKey = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    DatabaseName = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                    FinanceEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_clients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tournament_ledgers",
                columns: table => new
                {
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    EntryFee = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tournament_ledgers", x => x.TournamentId);
                    table.ForeignKey(
                        name: "FK_tournament_ledgers_tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "platform_module_changes",
                columns: table => new
                {
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Enabled = table.Column<bool>(type: "boolean", nullable: false),
                    ActorAccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_platform_module_changes", x => new { x.ClientId, x.Version });
                    table.ForeignKey(
                        name: "FK_platform_module_changes_platform_clients_ClientId",
                        column: x => x.ClientId,
                        principalTable: "platform_clients",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ledger_entries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PlayerId = table.Column<Guid>(type: "uuid", nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    VoidedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    VoidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    VoidReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ledger_entries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ledger_entries_players_ActorPlayerId",
                        column: x => x.ActorPlayerId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ledger_entries_players_PlayerId",
                        column: x => x.PlayerId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ledger_entries_players_VoidedBy",
                        column: x => x.VoidedBy,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ledger_entries_tournament_ledgers_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "tournament_ledgers",
                        principalColumn: "TournamentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "platform_clients",
                columns: new[] { "Id", "ConnectionKey", "DatabaseName", "FinanceEnabled", "Host", "Name", "Origin", "Version" },
                values: new object[] { new Guid("c77f81d4-a54a-49cd-8cd3-cbe1b8c59901"), "TournamentDb", "__initial__", false, "localhost", "Cliente inicial", "http://localhost:5173", 0 });

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entries_ActorPlayerId",
                table: "ledger_entries",
                column: "ActorPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entries_PlayerId",
                table: "ledger_entries",
                column: "PlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entries_TournamentId",
                table: "ledger_entries",
                column: "TournamentId");

            migrationBuilder.CreateIndex(
                name: "IX_ledger_entries_VoidedBy",
                table: "ledger_entries",
                column: "VoidedBy");

            migrationBuilder.CreateIndex(
                name: "IX_platform_clients_ConnectionKey",
                table: "platform_clients",
                column: "ConnectionKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_platform_clients_DatabaseName",
                table: "platform_clients",
                column: "DatabaseName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_platform_clients_Host",
                table: "platform_clients",
                column: "Host",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ledger_entries");

            migrationBuilder.DropTable(
                name: "platform_module_changes");

            migrationBuilder.DropTable(
                name: "tournament_ledgers");

            migrationBuilder.DropTable(
                name: "platform_clients");
        }
    }
}
