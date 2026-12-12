using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddThirdTimeEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Module",
                table: "platform_module_changes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Finance");

            migrationBuilder.AddColumn<bool>(
                name: "ThirdTimeEnabled",
                table: "platform_clients",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "third_time_events",
                columns: table => new
                {
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_third_time_events", x => x.TournamentId);
                    table.ForeignKey(
                        name: "FK_third_time_events_tournaments_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "tournaments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "third_time_revisions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TournamentId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    GuestId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Place = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ScheduledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Response = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Attended = table.Column<bool>(type: "boolean", nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ActorPlayerId = table.Column<Guid>(type: "uuid", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_third_time_revisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_third_time_revisions_players_ActorPlayerId",
                        column: x => x.ActorPlayerId,
                        principalTable: "players",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_third_time_revisions_third_time_events_TournamentId",
                        column: x => x.TournamentId,
                        principalTable: "third_time_events",
                        principalColumn: "TournamentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                table: "platform_clients",
                keyColumn: "Id",
                keyValue: new Guid("c77f81d4-a54a-49cd-8cd3-cbe1b8c59901"),
                column: "ThirdTimeEnabled",
                value: false);

            migrationBuilder.CreateIndex(
                name: "IX_third_time_revisions_ActorPlayerId",
                table: "third_time_revisions",
                column: "ActorPlayerId");

            migrationBuilder.CreateIndex(
                name: "IX_third_time_revisions_TournamentId_Number",
                table: "third_time_revisions",
                columns: new[] { "TournamentId", "Number" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM third_time_events)
                       OR EXISTS (SELECT 1 FROM platform_module_changes WHERE "Module" = 'ThirdTime')
                       OR EXISTS (SELECT 1 FROM platform_clients WHERE "ThirdTimeEnabled") THEN
                        RAISE EXCEPTION 'No se puede eliminar historial de tercer tiempo.';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropTable(
                name: "third_time_revisions");

            migrationBuilder.DropTable(
                name: "third_time_events");

            migrationBuilder.DropColumn(
                name: "Module",
                table: "platform_module_changes");

            migrationBuilder.DropColumn(
                name: "ThirdTimeEnabled",
                table: "platform_clients");
        }
    }
}
