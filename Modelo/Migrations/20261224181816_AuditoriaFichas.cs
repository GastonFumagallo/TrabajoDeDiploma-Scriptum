using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class AuditoriaFichas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditoriaFichas",
                columns: table => new
                {
                    AUF_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CLI_ID = table.Column<int>(type: "int", nullable: true),
                    PROV_ID = table.Column<int>(type: "int", nullable: true),
                    AUF_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AUF_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AUF_Operacion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AUF_Campo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AUF_ValorAnterior = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AUF_ValorNuevo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AUF_Lote = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditoriaFichas", x => x.AUF_ID);
                    table.CheckConstraint("CK_AuditoriaFichas_Ficha", "([CLI_ID] IS NOT NULL AND [PROV_ID] IS NULL) OR ([CLI_ID] IS NULL AND [PROV_ID] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_AuditoriaFichas_Clientes_CLI_ID",
                        column: x => x.CLI_ID,
                        principalTable: "Clientes",
                        principalColumn: "CLI_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AuditoriaFichas_Proveedores_PROV_ID",
                        column: x => x.PROV_ID,
                        principalTable: "Proveedores",
                        principalColumn: "PROV_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaFichas_AUF_Fecha",
                table: "AuditoriaFichas",
                column: "AUF_Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaFichas_CLI_ID_AUF_Fecha",
                table: "AuditoriaFichas",
                columns: new[] { "CLI_ID", "AUF_Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaFichas_PROV_ID_AUF_Fecha",
                table: "AuditoriaFichas",
                columns: new[] { "PROV_ID", "AUF_Fecha" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditoriaFichas");
        }
    }
}
