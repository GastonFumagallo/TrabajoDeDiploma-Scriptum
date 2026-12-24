using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class PagosProveedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotasCreditoProveedor",
                columns: table => new
                {
                    NCP_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PROV_ID = table.Column<int>(type: "int", nullable: false),
                    DPR_ID = table.Column<int>(type: "int", nullable: true),
                    NCP_Numero = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    NCP_Fecha = table.Column<DateTime>(type: "date", nullable: false),
                    NCP_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NCP_Motivo = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    NCP_FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NCP_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NCP_Anulada = table.Column<bool>(type: "bit", nullable: false),
                    NCP_FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NCP_UsuarioAnulacion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    NCP_MotivoAnulacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotasCreditoProveedor", x => x.NCP_ID);
                    table.CheckConstraint("CK_NotasCreditoProveedor_Importe", "[NCP_Importe] > 0");
                    table.ForeignKey(
                        name: "FK_NotasCreditoProveedor_DevolucionesProveedor_DPR_ID",
                        column: x => x.DPR_ID,
                        principalTable: "DevolucionesProveedor",
                        principalColumn: "DPR_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotasCreditoProveedor_Proveedores_PROV_ID",
                        column: x => x.PROV_ID,
                        principalTable: "Proveedores",
                        principalColumn: "PROV_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PagosProveedor",
                columns: table => new
                {
                    PAP_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PROV_ID = table.Column<int>(type: "int", nullable: false),
                    PAP_Fecha = table.Column<DateTime>(type: "date", nullable: false),
                    PAP_Medio = table.Column<int>(type: "int", nullable: true),
                    PAP_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PAP_Referencia = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    MCJ_ID = table.Column<int>(type: "int", nullable: true),
                    PAP_FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false),
                    PAP_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PAP_Anulado = table.Column<bool>(type: "bit", nullable: false),
                    PAP_FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    PAP_UsuarioAnulacion = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PAP_MotivoAnulacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagosProveedor", x => x.PAP_ID);
                    table.CheckConstraint("CK_PagosProveedor_Caja", "([PAP_Medio] = 1 AND [MCJ_ID] IS NOT NULL) OR (ISNULL([PAP_Medio], 0) <> 1 AND [MCJ_ID] IS NULL)");
                    table.CheckConstraint("CK_PagosProveedor_Medio", "([PAP_Importe] = 0 AND [PAP_Medio] IS NULL) OR ([PAP_Importe] > 0 AND [PAP_Medio] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_PagosProveedor_MovimientosCaja_MCJ_ID",
                        column: x => x.MCJ_ID,
                        principalTable: "MovimientosCaja",
                        principalColumn: "MCJ_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PagosProveedor_Proveedores_PROV_ID",
                        column: x => x.PROV_ID,
                        principalTable: "Proveedores",
                        principalColumn: "PROV_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CreditosPago",
                columns: table => new
                {
                    CRP_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PAP_ID = table.Column<int>(type: "int", nullable: false),
                    NCP_ID = table.Column<int>(type: "int", nullable: false),
                    CRP_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CreditosPago", x => x.CRP_ID);
                    table.CheckConstraint("CK_CreditosPago_Importe", "[CRP_Importe] > 0");
                    table.ForeignKey(
                        name: "FK_CreditosPago_NotasCreditoProveedor_NCP_ID",
                        column: x => x.NCP_ID,
                        principalTable: "NotasCreditoProveedor",
                        principalColumn: "NCP_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CreditosPago_PagosProveedor_PAP_ID",
                        column: x => x.PAP_ID,
                        principalTable: "PagosProveedor",
                        principalColumn: "PAP_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PagosFactura",
                columns: table => new
                {
                    PFA_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PAP_ID = table.Column<int>(type: "int", nullable: false),
                    FAP_ID = table.Column<int>(type: "int", nullable: false),
                    PFA_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagosFactura", x => x.PFA_ID);
                    table.CheckConstraint("CK_PagosFactura_Importe", "[PFA_Importe] > 0");
                    table.ForeignKey(
                        name: "FK_PagosFactura_FacturasProveedor_FAP_ID",
                        column: x => x.FAP_ID,
                        principalTable: "FacturasProveedor",
                        principalColumn: "FAP_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PagosFactura_PagosProveedor_PAP_ID",
                        column: x => x.PAP_ID,
                        principalTable: "PagosProveedor",
                        principalColumn: "PAP_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CreditosPago_NCP_ID",
                table: "CreditosPago",
                column: "NCP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CreditosPago_PAP_ID_NCP_ID",
                table: "CreditosPago",
                columns: new[] { "PAP_ID", "NCP_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotasCreditoProveedor_DPR_ID",
                table: "NotasCreditoProveedor",
                column: "DPR_ID",
                unique: true,
                filter: "[DPR_ID] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotasCreditoProveedor_PROV_ID_NCP_Numero",
                table: "NotasCreditoProveedor",
                columns: new[] { "PROV_ID", "NCP_Numero" },
                unique: true,
                filter: "[NCP_Anulada] = 0 AND [DPR_ID] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PagosFactura_FAP_ID",
                table: "PagosFactura",
                column: "FAP_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PagosFactura_PAP_ID_FAP_ID",
                table: "PagosFactura",
                columns: new[] { "PAP_ID", "FAP_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PagosProveedor_MCJ_ID",
                table: "PagosProveedor",
                column: "MCJ_ID",
                unique: true,
                filter: "[MCJ_ID] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PagosProveedor_PROV_ID",
                table: "PagosProveedor",
                column: "PROV_ID");

            // Las devoluciones ya acreditadas arrancan con su nota para usar. La que ya se había descontado se anula desde la cuenta.
            migrationBuilder.Sql(@"
INSERT INTO NotasCreditoProveedor (PROV_ID, DPR_ID, NCP_Numero, NCP_Fecha, NCP_Importe, NCP_FechaRegistro, NCP_Usuario, NCP_Anulada)
SELECT PROV_ID, DPR_ID, DPR_NotaCredito, COALESCE(DPR_FechaCierre, DPR_Fecha), DPR_ImporteAcreditado, COALESCE(DPR_FechaCierre, DPR_Fecha), COALESCE(DPR_UsuarioCierre, DPR_Usuario), 0
FROM DevolucionesProveedor WHERE DPR_Estado = N'ACREDITADA' AND DPR_NotaCredito IS NOT NULL AND DPR_ImporteAcreditado > 0;");

            // Pagar saca plata: de entrada el permiso es sólo del grupo Administrador.
            migrationBuilder.Sql(@"
DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
INSERT INTO Acciones (ACC_Nombre, FORM_ID)
SELECT N'PagarProveedor', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'PagarProveedor');
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
WHERE a.ACC_Nombre = N'PagarProveedor' AND g.GRU_Nombre = N'Administrador'
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Volver atrás borraría pagos y notas: sólo se puede si no hay ninguno, salvo las notas que se copian de las devoluciones. El permiso queda.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM PagosProveedor) OR EXISTS (SELECT 1 FROM NotasCreditoProveedor WHERE DPR_ID IS NULL OR NCP_Anulada = 1) THROW 50000, N'No se puede volver atrás: hay pagos o notas de crédito de proveedores cargados.', 1;");

            migrationBuilder.DropTable(
                name: "CreditosPago");

            migrationBuilder.DropTable(
                name: "PagosFactura");

            migrationBuilder.DropTable(
                name: "NotasCreditoProveedor");

            migrationBuilder.DropTable(
                name: "PagosProveedor");
        }
    }
}
