using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class DevolucionesParciales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CAJ_DevolucionesEfectivo",
                table: "Cajas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Devoluciones",
                columns: table => new
                {
                    DEV_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    VEN_ID = table.Column<int>(type: "int", nullable: false),
                    CAJ_ID = table.Column<int>(type: "int", nullable: false),
                    DEV_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DEV_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DEV_Motivo = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    DEV_Subtotal = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DEV_Total = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DEV_IVA = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DEV_Anulada = table.Column<bool>(type: "bit", nullable: false),
                    DEV_FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DEV_MotivoAnulacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    DEV_UsuarioAnulacion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Devoluciones", x => x.DEV_ID);
                    table.CheckConstraint("CK_Devoluciones_Total", "[DEV_Total] >= 0");
                    table.ForeignKey(
                        name: "FK_Devoluciones_Cajas_CAJ_ID",
                        column: x => x.CAJ_ID,
                        principalTable: "Cajas",
                        principalColumn: "CAJ_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Devoluciones_Ventas_VEN_ID",
                        column: x => x.VEN_ID,
                        principalTable: "Ventas",
                        principalColumn: "VEN_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DetallesDevolucion",
                columns: table => new
                {
                    DDV_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DEV_ID = table.Column<int>(type: "int", nullable: false),
                    DV_ID = table.Column<int>(type: "int", nullable: false),
                    DDV_Cantidad = table.Column<int>(type: "int", nullable: false),
                    DDV_Danados = table.Column<int>(type: "int", nullable: false),
                    DDV_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetallesDevolucion", x => x.DDV_ID);
                    table.CheckConstraint("CK_DetallesDevolucion_Cantidad", "[DDV_Cantidad] > 0 AND [DDV_Danados] BETWEEN 0 AND [DDV_Cantidad]");
                    table.ForeignKey(
                        name: "FK_DetallesDevolucion_DetallesVenta_DV_ID",
                        column: x => x.DV_ID,
                        principalTable: "DetallesVenta",
                        principalColumn: "DV_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DetallesDevolucion_Devoluciones_DEV_ID",
                        column: x => x.DEV_ID,
                        principalTable: "Devoluciones",
                        principalColumn: "DEV_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ReintegrosDevolucion",
                columns: table => new
                {
                    RDV_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DEV_ID = table.Column<int>(type: "int", nullable: false),
                    PAG_ID = table.Column<int>(type: "int", nullable: false),
                    RDV_Monto = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReintegrosDevolucion", x => x.RDV_ID);
                    table.CheckConstraint("CK_ReintegrosDevolucion_Monto", "[RDV_Monto] > 0");
                    table.ForeignKey(
                        name: "FK_ReintegrosDevolucion_Devoluciones_DEV_ID",
                        column: x => x.DEV_ID,
                        principalTable: "Devoluciones",
                        principalColumn: "DEV_ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReintegrosDevolucion_PagosVenta_PAG_ID",
                        column: x => x.PAG_ID,
                        principalTable: "PagosVenta",
                        principalColumn: "PAG_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DetallesDevolucion_DEV_ID",
                table: "DetallesDevolucion",
                column: "DEV_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DetallesDevolucion_DV_ID",
                table: "DetallesDevolucion",
                column: "DV_ID");

            migrationBuilder.CreateIndex(
                name: "IX_Devoluciones_CAJ_ID",
                table: "Devoluciones",
                column: "CAJ_ID");

            migrationBuilder.CreateIndex(
                name: "IX_Devoluciones_DEV_Fecha",
                table: "Devoluciones",
                column: "DEV_Fecha");

            migrationBuilder.CreateIndex(
                name: "IX_Devoluciones_VEN_ID",
                table: "Devoluciones",
                column: "VEN_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosDevolucion_DEV_ID",
                table: "ReintegrosDevolucion",
                column: "DEV_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ReintegrosDevolucion_PAG_ID",
                table: "ReintegrosDevolucion",
                column: "PAG_ID");

            // Lo recibe Administrador y todo grupo que ya anule ventas: devolver una parte es menos que anular todo.
            migrationBuilder.Sql(@"
DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RegistrarDevolucion')
    INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'RegistrarDevolucion', @form);
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
WHERE a.ACC_Nombre = N'RegistrarDevolucion'
  AND (g.GRU_Nombre = N'Administrador' OR EXISTS (
        SELECT 1 FROM AccionGrupo anular JOIN Acciones v ON v.ACC_ID = anular.AccionesACC_ID
        WHERE anular.GruposGRU_ID = g.GRU_ID AND v.ACC_Nombre = N'AnularVenta'))
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM AccionGrupo WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre = N'RegistrarDevolucion');
DELETE FROM AccionUsuario WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre = N'RegistrarDevolucion');
DELETE FROM Acciones WHERE ACC_Nombre = N'RegistrarDevolucion';");

            migrationBuilder.DropTable(
                name: "DetallesDevolucion");

            migrationBuilder.DropTable(
                name: "ReintegrosDevolucion");

            migrationBuilder.DropTable(
                name: "Devoluciones");

            migrationBuilder.DropColumn(
                name: "CAJ_DevolucionesEfectivo",
                table: "Cajas");
        }
    }
}
