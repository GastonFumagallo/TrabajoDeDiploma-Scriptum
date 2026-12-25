using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class AuditoriaSellos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SellosAuditoria",
                columns: table => new
                {
                    SEL_ID = table.Column<int>(type: "int", nullable: false),
                    SEL_Tabla = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    SEL_RegistroId = table.Column<int>(type: "int", nullable: false),
                    SEL_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    SEL_Huella = table.Column<byte[]>(type: "binary(32)", maxLength: 32, nullable: false),
                    SEL_Codigo = table.Column<byte[]>(type: "binary(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SellosAuditoria", x => x.SEL_ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SellosAuditoria_SEL_Tabla_SEL_RegistroId",
                table: "SellosAuditoria",
                columns: new[] { "SEL_Tabla", "SEL_RegistroId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SellosAuditoria");
        }
    }
}
