using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class CuentaCorriente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CAJ_CobrosEfectivo",
                table: "Cajas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CAJ_CobrosOtrosMedios",
                table: "Cajas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CobrosCuenta",
                columns: table => new
                {
                    COB_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CLI_ID = table.Column<int>(type: "int", nullable: false),
                    CAJ_ID = table.Column<int>(type: "int", nullable: false),
                    MP_ID = table.Column<int>(type: "int", nullable: false),
                    COB_Importe = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    COB_SaldoPosterior = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    COB_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    COB_Usuario = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    COB_Observacion = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    COB_Anulado = table.Column<bool>(type: "bit", nullable: false),
                    COB_FechaAnulacion = table.Column<DateTime>(type: "datetime2", nullable: true),
                    COB_MotivoAnulacion = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    COB_UsuarioAnulacion = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CobrosCuenta", x => x.COB_ID);
                    table.CheckConstraint("CK_CobrosCuenta_Importe", "[COB_Importe] > 0");
                    table.ForeignKey(
                        name: "FK_CobrosCuenta_Cajas_CAJ_ID",
                        column: x => x.CAJ_ID,
                        principalTable: "Cajas",
                        principalColumn: "CAJ_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CobrosCuenta_Clientes_CLI_ID",
                        column: x => x.CLI_ID,
                        principalTable: "Clientes",
                        principalColumn: "CLI_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CobrosCuenta_MetodosPago_MP_ID",
                        column: x => x.MP_ID,
                        principalTable: "MetodosPago",
                        principalColumn: "MP_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CobrosCuenta_CAJ_ID",
                table: "CobrosCuenta",
                column: "CAJ_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CobrosCuenta_CLI_ID_COB_Fecha",
                table: "CobrosCuenta",
                columns: new[] { "CLI_ID", "COB_Fecha" });

            migrationBuilder.CreateIndex(
                name: "IX_CobrosCuenta_MP_ID",
                table: "CobrosCuenta",
                column: "MP_ID");

            // El medio nace desactivado: se empieza a fiar cuando alguien lo decide.
            migrationBuilder.Sql(@"
INSERT INTO MetodosPago (MP_Nombre, MP_Estado, MP_Tipo, MP_PorcentajeAjuste)
SELECT CASE WHEN EXISTS (SELECT 1 FROM MetodosPago WHERE LTRIM(RTRIM(MP_Nombre)) = N'Cuenta corriente')
            THEN N'Cuenta corriente (fiado)' ELSE N'Cuenta corriente' END, 0, 5, 0;");

            // Fiar lo puede hacer quien ya vende; cobrar, quien ya registra movimientos de caja. Y Administrador, todo.
            migrationBuilder.Sql(@"
DECLARE @ventas int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
DECLARE @clientes int = COALESCE((SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarClientes'), @ventas);
IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'VenderCuentaCorriente')
    INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'VenderCuentaCorriente', @ventas);
IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'CobrarCuentaCorriente')
    INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'CobrarCuentaCorriente', @clientes);
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID
FROM (VALUES (N'VenderCuentaCorriente', N'RealizarVenta'), (N'CobrarCuentaCorriente', N'RegistrarMovimientoCaja')) AS n(Nueva, Base)
JOIN Acciones a ON a.ACC_Nombre = n.Nueva
CROSS JOIN Grupos g
WHERE (g.GRU_Nombre = N'Administrador' OR EXISTS (
        SELECT 1 FROM AccionGrupo tiene JOIN Acciones v ON v.ACC_ID = tiene.AccionesACC_ID
        WHERE tiene.GruposGRU_ID = g.GRU_ID AND v.ACC_Nombre = n.Base))
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM CobrosCuenta)
   OR EXISTS (SELECT 1 FROM PagosVenta p JOIN MetodosPago m ON m.MP_ID = p.MP_ID WHERE m.MP_Tipo = 5)
    THROW 50000, N'Hay ventas o cobros de cuenta corriente: no se puede volver a la versión anterior.', 1;
DELETE FROM MetodosPago WHERE MP_Tipo = 5;
DELETE FROM AccionGrupo WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre IN (N'VenderCuentaCorriente', N'CobrarCuentaCorriente'));
DELETE FROM AccionUsuario WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre IN (N'VenderCuentaCorriente', N'CobrarCuentaCorriente'));
DELETE FROM Acciones WHERE ACC_Nombre IN (N'VenderCuentaCorriente', N'CobrarCuentaCorriente');");

            migrationBuilder.DropTable(
                name: "CobrosCuenta");

            migrationBuilder.DropColumn(
                name: "CAJ_CobrosEfectivo",
                table: "Cajas");

            migrationBuilder.DropColumn(
                name: "CAJ_CobrosOtrosMedios",
                table: "Cajas");
        }
    }
}
