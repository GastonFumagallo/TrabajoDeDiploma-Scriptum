using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <summary>
    /// Medios de pago con tipo y porcentaje de ajuste configurables, caja que paga el reintegro de una venta
    /// anulada y permiso GestionarMediosPago. No modifica ventas ni arqueos existentes.
    /// </summary>
    public partial class VentasControlYMediosPago : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CAJ_ReintegroID",
                table: "Ventas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "MP_PorcentajeAjuste",
                table: "MetodosPago",
                type: "decimal(5,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "MP_Tipo",
                table: "MetodosPago",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "CAJ_ReintegrosEfectivo",
                table: "Cajas",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Ventas_CAJ_ReintegroID",
                table: "Ventas",
                column: "CAJ_ReintegroID");

            migrationBuilder.AddCheckConstraint(
                name: "CK_MetodosPago_Ajuste",
                table: "MetodosPago",
                sql: "[MP_PorcentajeAjuste] BETWEEN -50 AND 50");

            migrationBuilder.AddForeignKey(
                name: "FK_Ventas_Cajas_CAJ_ReintegroID",
                table: "Ventas",
                column: "CAJ_ReintegroID",
                principalTable: "Cajas",
                principalColumn: "CAJ_ID",
                onDelete: ReferentialAction.Restrict);


            // Conserva lo que cobraba cada medio cuando el ajuste dependía del nombre; el resto queda Otro, 0 %.
            // EXEC: en el script de EF estas columnas se crean en el mismo lote.
            migrationBuilder.Sql(@"
EXEC(N'UPDATE m SET MP_Tipo = v.Tipo, MP_PorcentajeAjuste = v.Ajuste
FROM MetodosPago m
JOIN (VALUES (N''EFECTIVO'', 1, 0), (N''TARJETA DE DEBITO'', 2, -5), (N''TARJETA DE DÉBITO'', 2, -5),
             (N''TARJETA DE CREDITO'', 3, 10), (N''TARJETA DE CRÉDITO'', 3, 10), (N''TRANSFERENCIA'', 4, -2)) v(Nombre, Tipo, Ajuste)
  ON UPPER(LTRIM(RTRIM(m.MP_Nombre))) = v.Nombre;');");

            // Administrar medios de pago requiere permiso propio. Sólo lo recibe el grupo Administrador.
            migrationBuilder.Sql(@"
DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'GestionarMediosPago')
    INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'GestionarMediosPago', @form);
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
WHERE a.ACC_Nombre = N'GestionarMediosPago' AND g.GRU_Nombre = N'Administrador'
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DELETE FROM AccionGrupo WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre = N'GestionarMediosPago');
DELETE FROM AccionUsuario WHERE AccionesACC_ID IN (SELECT ACC_ID FROM Acciones WHERE ACC_Nombre = N'GestionarMediosPago');
DELETE FROM Acciones WHERE ACC_Nombre = N'GestionarMediosPago';");

            migrationBuilder.DropForeignKey(
                name: "FK_Ventas_Cajas_CAJ_ReintegroID",
                table: "Ventas");

            migrationBuilder.DropIndex(
                name: "IX_Ventas_CAJ_ReintegroID",
                table: "Ventas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MetodosPago_Ajuste",
                table: "MetodosPago");

            migrationBuilder.DropColumn(
                name: "CAJ_ReintegroID",
                table: "Ventas");

            migrationBuilder.DropColumn(
                name: "MP_PorcentajeAjuste",
                table: "MetodosPago");

            migrationBuilder.DropColumn(
                name: "MP_Tipo",
                table: "MetodosPago");

            migrationBuilder.DropColumn(
                name: "CAJ_ReintegrosEfectivo",
                table: "Cajas");
        }
    }
}
