using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGameTaxonomy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ArchetypeId",
                table: "tournament_deck_snapshots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchetypeName",
                table: "tournament_deck_snapshots",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FormatId",
                table: "tournament_deck_snapshots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FormatName",
                table: "tournament_deck_snapshots",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ArchetypeId",
                table: "deck_revisions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ArchetypeName",
                table: "deck_revisions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FormatId",
                table: "deck_revisions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FormatName",
                table: "deck_revisions",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "game_formats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_game_formats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_game_formats_games_GameId",
                        column: x => x.GameId,
                        principalTable: "games",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "game_archetypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GameId = table.Column<Guid>(type: "uuid", nullable: false),
                    FormatId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    NormalizedName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_game_archetypes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_game_archetypes_game_formats_FormatId",
                        column: x => x.FormatId,
                        principalTable: "game_formats",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_game_archetypes_games_GameId",
                        column: x => x.GameId,
                        principalTable: "games",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_game_archetypes_FormatId",
                table: "game_archetypes",
                column: "FormatId");

            migrationBuilder.CreateIndex(
                name: "IX_game_archetypes_GameId_FormatId_NormalizedName",
                table: "game_archetypes",
                columns: new[] { "GameId", "FormatId", "NormalizedName" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.CreateIndex(
                name: "IX_game_formats_GameId_NormalizedName",
                table: "game_formats",
                columns: new[] { "GameId", "NormalizedName" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "game_archetypes");

            migrationBuilder.DropTable(
                name: "game_formats");

            migrationBuilder.DropColumn(
                name: "ArchetypeId",
                table: "tournament_deck_snapshots");

            migrationBuilder.DropColumn(
                name: "ArchetypeName",
                table: "tournament_deck_snapshots");

            migrationBuilder.DropColumn(
                name: "FormatId",
                table: "tournament_deck_snapshots");

            migrationBuilder.DropColumn(
                name: "FormatName",
                table: "tournament_deck_snapshots");

            migrationBuilder.DropColumn(
                name: "ArchetypeId",
                table: "deck_revisions");

            migrationBuilder.DropColumn(
                name: "ArchetypeName",
                table: "deck_revisions");

            migrationBuilder.DropColumn(
                name: "FormatId",
                table: "deck_revisions");

            migrationBuilder.DropColumn(
                name: "FormatName",
                table: "deck_revisions");
        }
    }
}
