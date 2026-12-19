using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EditGameFactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "version",
                table: "games",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "disabled",
                table: "game_factions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string[]>(
                name: "faction_names",
                table: "deck_revisions",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.Sql("""
                UPDATE deck_revisions AS r SET faction_names = ARRAY(
                    SELECT f.name FROM unnest(r.faction_ids) WITH ORDINALITY AS item(id, position)
                    JOIN game_factions AS f ON f.id = item.id ORDER BY item.position
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "version",
                table: "games");

            migrationBuilder.DropColumn(
                name: "disabled",
                table: "game_factions");

            migrationBuilder.DropColumn(
                name: "faction_names",
                table: "deck_revisions");
        }
    }
}
