using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class AuditoriaPermisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditoriaPermisos",
                columns: table => new
                {
                    AUP_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AUP_Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    AUP_RegistroId = table.Column<int>(type: "int", nullable: false),
                    AUP_Nombre = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AUP_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AUP_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AUP_Operacion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AUP_Campo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    AUP_ElementoId = table.Column<int>(type: "int", nullable: true),
                    AUP_ValorAnterior = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AUP_ValorNuevo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    AUP_Lote = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditoriaPermisos", x => x.AUP_ID);
                    table.CheckConstraint("CK_AuditoriaPermisos_Tipo", "[AUP_Tipo] IN (N'Usuario', N'Grupo')");
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaPermisos_AUP_Fecha",
                table: "AuditoriaPermisos",
                column: "AUP_Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaPermisos_AUP_Tipo_AUP_RegistroId_AUP_Fecha",
                table: "AuditoriaPermisos",
                columns: new[] { "AUP_Tipo", "AUP_RegistroId", "AUP_Fecha" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditoriaPermisos");
        }
    }
}
