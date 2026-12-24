using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class DevolucionesProveedor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DevolucionesProveedor",
                columns: table => new
                {
                    DPR_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PROV_ID = table.Column<int>(type: "int", nullable: false),
                    DPR_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DPR_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DPR_Motivo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DPR_Observaciones = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    DPR_Estado = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DPR_FechaCierre = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DPR_UsuarioCierre = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    DPR_MotivoCierre = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    DPR_NotaCredito = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    DPR_ImporteAcreditado = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    DPR_Reingreso = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DevolucionesProveedor", x => x.DPR_ID);
                    table.CheckConstraint("CK_DevolucionesProveedor_Credito", "([DPR_Estado] = N'ACREDITADA' AND [DPR_NotaCredito] IS NOT NULL AND [DPR_ImporteAcreditado] IS NOT NULL AND [DPR_ImporteAcreditado] > 0) OR ([DPR_Estado] <> N'ACREDITADA' AND [DPR_NotaCredito] IS NULL AND [DPR_ImporteAcreditado] IS NULL)");
                    table.CheckConstraint("CK_DevolucionesProveedor_Estado", "[DPR_Estado] IN (N'PENDIENTE', N'REPUESTA', N'ACREDITADA', N'RECHAZADA', N'ANULADA')");
                    table.CheckConstraint("CK_DevolucionesProveedor_Motivo", "[DPR_Motivo] IN (N'FALLADO', N'EQUIVOCADO', N'SIN_VENDER')");
                    table.ForeignKey(
                        name: "FK_DevolucionesProveedor_Proveedores_PROV_ID",
                        column: x => x.PROV_ID,
                        principalTable: "Proveedores",
                        principalColumn: "PROV_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DetallesDevolucionProveedor",
                columns: table => new
                {
                    DDP_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    DPR_ID = table.Column<int>(type: "int", nullable: false),
                    DRE_ID = table.Column<int>(type: "int", nullable: false),
                    DDP_Cantidad = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetallesDevolucionProveedor", x => x.DDP_ID);
                    table.CheckConstraint("CK_DetallesDevolucionProveedor_Cantidad", "[DDP_Cantidad] > 0");
                    table.ForeignKey(
                        name: "FK_DetallesDevolucionProveedor_DetallesRecepcion_DRE_ID",
                        column: x => x.DRE_ID,
                        principalTable: "DetallesRecepcion",
                        principalColumn: "DRE_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DetallesDevolucionProveedor_DevolucionesProveedor_DPR_ID",
                        column: x => x.DPR_ID,
                        principalTable: "DevolucionesProveedor",
                        principalColumn: "DPR_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DetallesDevolucionProveedor_DPR_ID_DRE_ID",
                table: "DetallesDevolucionProveedor",
                columns: new[] { "DPR_ID", "DRE_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DetallesDevolucionProveedor_DRE_ID",
                table: "DetallesDevolucionProveedor",
                column: "DRE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DevolucionesProveedor_DPR_Estado",
                table: "DevolucionesProveedor",
                column: "DPR_Estado");

            migrationBuilder.CreateIndex(
                name: "IX_DevolucionesProveedor_PROV_ID",
                table: "DevolucionesProveedor",
                column: "PROV_ID");

            // De entrada, el permiso lo tienen los grupos que ya pueden registrar entregas.
            migrationBuilder.Sql(@"
DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
INSERT INTO Acciones (ACC_Nombre, FORM_ID)
SELECT N'DevolverProveedor', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'DevolverProveedor');
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT nueva.ACC_ID, ag.GruposGRU_ID
FROM Acciones nueva CROSS JOIN Acciones recibir INNER JOIN AccionGrupo ag ON ag.AccionesACC_ID = recibir.ACC_ID
WHERE nueva.ACC_Nombre = N'DevolverProveedor' AND recibir.ACC_Nombre = N'RegistrarRecepcionOrden'
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ya WHERE ya.AccionesACC_ID = nueva.ACC_ID AND ya.GruposGRU_ID = ag.GruposGRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Los movimientos de stock y el permiso quedan.
            migrationBuilder.DropTable(
                name: "DetallesDevolucionProveedor");

            migrationBuilder.DropTable(
                name: "DevolucionesProveedor");
        }
    }
}
