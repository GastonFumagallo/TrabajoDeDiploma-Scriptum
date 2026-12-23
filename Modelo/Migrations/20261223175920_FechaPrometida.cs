using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class FechaPrometida : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PROV_PlazoEntregaDias",
                table: "Proveedores",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OR_FechaPrometida",
                table: "OrdenesReposicion",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "OR_FechaPrometidaOriginal",
                table: "OrdenesReposicion",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OR_MotivoCambioFecha",
                table: "OrdenesReposicion",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OR_UsuarioCambioFecha",
                table: "OrdenesReposicion",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Proveedores_PlazoEntrega",
                table: "Proveedores",
                sql: "[PROV_PlazoEntregaDias] BETWEEN 1 AND 365");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Proveedores_PlazoEntrega",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "PROV_PlazoEntregaDias",
                table: "Proveedores");

            migrationBuilder.DropColumn(
                name: "OR_FechaPrometida",
                table: "OrdenesReposicion");

            migrationBuilder.DropColumn(
                name: "OR_FechaPrometidaOriginal",
                table: "OrdenesReposicion");

            migrationBuilder.DropColumn(
                name: "OR_MotivoCambioFecha",
                table: "OrdenesReposicion");

            migrationBuilder.DropColumn(
                name: "OR_UsuarioCambioFecha",
                table: "OrdenesReposicion");
        }
    }
}
