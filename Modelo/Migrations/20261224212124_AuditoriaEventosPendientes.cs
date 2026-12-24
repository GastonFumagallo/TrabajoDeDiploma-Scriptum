using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class AuditoriaEventosPendientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AUD_Codigo",
                table: "AuditoriaSeguridad",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaSeguridad_AUD_Codigo",
                table: "AuditoriaSeguridad",
                column: "AUD_Codigo",
                unique: true,
                filter: "[AUD_Codigo] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AuditoriaSeguridad_AUD_Codigo",
                table: "AuditoriaSeguridad");

            migrationBuilder.DropColumn(
                name: "AUD_Codigo",
                table: "AuditoriaSeguridad");
        }
    }
}
