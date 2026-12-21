using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <summary>
    /// Ingresos y egresos manuales de caja, sus totales en el arqueo y el permiso RegistrarMovimientoCaja.
    /// No modifica cajas existentes: las ya cerradas quedan con los totales nuevos en null (= 0).
    /// </summary>
    public partial class MovimientosDeCaja : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CAJ_EgresosEfectivo",
                table: "Cajas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CAJ_IngresosEfectivo",
                table: "Cajas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MovimientosCaja",
                columns: table => new
                {
                    MCJ_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CAJ_ID = table.Column<int>(type: "int", nullable: false),
                    MCJ_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MCJ_Tipo = table.Column<int>(type: "int", nullable: false),
                    MCJ_Concepto = table.Column<int>(type: "int", nullable: false),
                    MCJ_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MCJ_Detalle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    MCJ_Usuario = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    MCJ_Anulado = table.Column<bool>(type: "bit", nullable: false),
                    MCJ_FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MCJ_MotivoAnulacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    MCJ_UsuarioAnulacion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimientosCaja", x => x.MCJ_ID);
                    table.CheckConstraint("CK_MovimientosCaja_Importe", "[MCJ_Importe] > 0");
                    table.ForeignKey(
                        name: "FK_MovimientosCaja_Cajas_CAJ_ID",
                        column: x => x.CAJ_ID,
                        principalTable: "Cajas",
                        principalColumn: "CAJ_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimientosCaja_CAJ_ID",
                table: "MovimientosCaja",
                column: "CAJ_ID");

            // Lo recibe Administrador y todo grupo que ya cierre la caja: son quienes responden por el efectivo.
            migrationBuilder.Sql(@"
DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RegistrarMovimientoCaja')
    INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'RegistrarMovimientoCaja', @form);
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
WHERE a.ACC_Nombre = N'RegistrarMovimientoCaja'
  AND (g.GRU_Nombre = N'Administrador' OR EXISTS (
        SELECT 1 FROM AccionGrupo cierre JOIN Acciones c ON c.ACC_ID = cierre.AccionesACC_ID
        WHERE cierre.GruposGRU_ID = g.GRU_ID AND c.ACC_Nombre = N'CerrarCaja'))
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM AccionGrupo WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre = N'RegistrarMovimientoCaja');
DELETE FROM AccionUsuario WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre = N'RegistrarMovimientoCaja');
DELETE FROM Acciones WHERE ACC_Nombre = N'RegistrarMovimientoCaja';");

            migrationBuilder.DropTable(
                name: "MovimientosCaja");

            migrationBuilder.DropColumn(
                name: "CAJ_EgresosEfectivo",
                table: "Cajas");

            migrationBuilder.DropColumn(
                name: "CAJ_IngresosEfectivo",
                table: "Cajas");
        }
    }
}
