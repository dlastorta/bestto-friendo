using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TournamentManager.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTournamentGuests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RegisteredByOrganizerId",
                table: "tournament_registrations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "account_id",
                table: "players",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.CreateIndex(
                name: "IX_tournament_registrations_RegisteredByOrganizerId",
                table: "tournament_registrations",
                column: "RegisteredByOrganizerId");

            migrationBuilder.AddForeignKey(
                name: "FK_tournament_registrations_players_RegisteredByOrganizerId",
                table: "tournament_registrations",
                column: "RegisteredByOrganizerId",
                principalTable: "players",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_tournament_registrations_players_RegisteredByOrganizerId",
                table: "tournament_registrations");

            migrationBuilder.DropIndex(
                name: "IX_tournament_registrations_RegisteredByOrganizerId",
                table: "tournament_registrations");

            migrationBuilder.DropColumn(
                name: "RegisteredByOrganizerId",
                table: "tournament_registrations");

            migrationBuilder.AlterColumn<Guid>(
                name: "account_id",
                table: "players",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
