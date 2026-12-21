using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PlanSwissRounds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EstimatedPlayers",
                table: "tournaments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SwissRounds",
                table: "tournaments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TopEight",
                table: "tournaments",
                type: "boolean",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EstimatedPlayers",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "SwissRounds",
                table: "tournaments");

            migrationBuilder.DropColumn(
                name: "TopEight",
                table: "tournaments");
        }
    }
}
