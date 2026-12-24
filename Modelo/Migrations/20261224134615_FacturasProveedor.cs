using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class FacturasProveedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "REC_PreviaAFacturas",
                table: "RecepcionesOrden",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "FacturasProveedor",
                columns: table => new
                {
                    FAP_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PROV_ID = table.Column<int>(type: "int", nullable: false),
                    FAP_Numero = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    FAP_Fecha = table.Column<DateTime>(type: "date", nullable: false),
                    FAP_Vencimiento = table.Column<DateTime>(type: "date", nullable: true),
                    FAP_Total = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    FAP_OtrosImportes = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    FAP_Observaciones = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    FAP_FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false),
                    FAP_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FAP_Anulada = table.Column<bool>(type: "bit", nullable: false),
                    FAP_FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FAP_UsuarioAnulacion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    FAP_MotivoAnulacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacturasProveedor", x => x.FAP_ID);
                    table.CheckConstraint("CK_FacturasProveedor_Total", "[FAP_Total] > 0");
                    table.CheckConstraint("CK_FacturasProveedor_Vencimiento", "[FAP_Vencimiento] IS NULL OR [FAP_Vencimiento] >= [FAP_Fecha]");
                    table.ForeignKey(
                        name: "FK_FacturasProveedor_Proveedores_PROV_ID",
                        column: x => x.PROV_ID,
                        principalTable: "Proveedores",
                        principalColumn: "PROV_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "EntregasFacturadas",
                columns: table => new
                {
                    EFA_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FAP_ID = table.Column<int>(type: "int", nullable: false),
                    REC_ID = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EntregasFacturadas", x => x.EFA_ID);
                    table.ForeignKey(
                        name: "FK_EntregasFacturadas_FacturasProveedor_FAP_ID",
                        column: x => x.FAP_ID,
                        principalTable: "FacturasProveedor",
                        principalColumn: "FAP_ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntregasFacturadas_RecepcionesOrden_REC_ID",
                        column: x => x.REC_ID,
                        principalTable: "RecepcionesOrden",
                        principalColumn: "REC_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntregasFacturadas_FAP_ID_REC_ID",
                table: "EntregasFacturadas",
                columns: new[] { "FAP_ID", "REC_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntregasFacturadas_REC_ID",
                table: "EntregasFacturadas",
                column: "REC_ID");

            migrationBuilder.CreateIndex(
                name: "IX_FacturasProveedor_PROV_ID_FAP_Numero",
                table: "FacturasProveedor",
                columns: new[] { "PROV_ID", "FAP_Numero" },
                unique: true,
                filter: "[FAP_Anulada] = 0");

            // Lo ya recibido se puede facturar, pero no se reclama. Va en EXEC porque el script crea la columna en el mismo lote.
            migrationBuilder.Sql("EXEC(N'UPDATE RecepcionesOrden SET REC_PreviaAFacturas = 1');");

            // De entrada, el permiso lo tienen los grupos que ya pueden registrar entregas.
            migrationBuilder.Sql(@"
DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
INSERT INTO Acciones (ACC_Nombre, FORM_ID)
SELECT N'RegistrarFacturaProveedor', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RegistrarFacturaProveedor');
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT nueva.ACC_ID, ag.GruposGRU_ID
FROM Acciones nueva CROSS JOIN Acciones recibir INNER JOIN AccionGrupo ag ON ag.AccionesACC_ID = recibir.ACC_ID
WHERE nueva.ACC_Nombre = N'RegistrarFacturaProveedor' AND recibir.ACC_Nombre = N'RegistrarRecepcionOrden'
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ya WHERE ya.AccionesACC_ID = nueva.ACC_ID AND ya.GruposGRU_ID = ag.GruposGRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Volver atrás borraría facturas cargadas: sólo se puede si no hay ninguna. El permiso queda.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM FacturasProveedor) THROW 50000, N'No se puede volver atrás: hay facturas de proveedores cargadas.', 1;");

            migrationBuilder.DropTable(
                name: "EntregasFacturadas");

            migrationBuilder.DropTable(
                name: "FacturasProveedor");

            migrationBuilder.DropColumn(
                name: "REC_PreviaAFacturas",
                table: "RecepcionesOrden");
        }
    }
}
