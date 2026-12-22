using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class PagosCombinados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "MP_ID",
                table: "Ventas",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<decimal>(
                name: "PAG_Ajuste",
                table: "PagosVenta",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            // Hasta ahora cada venta tenía un único pago: su ajuste es el de la venta. Con EXEC, porque en el script de
            // creación la columna nueva todavía no existe cuando SQL Server compila el lote.
            migrationBuilder.Sql(@"EXEC(N'
                UPDATE p SET PAG_Ajuste = v.VEN_AjusteMedioPago
                FROM PagosVenta p JOIN Ventas v ON v.VEN_ID = p.VEN_ID;');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Una venta combinada no tiene un único medio: volver atrás inventaría ese dato.
            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM Ventas WHERE MP_ID IS NULL)
                    THROW 50000, N'Hay ventas con pagos combinados: no se puede volver a la versión anterior.', 1;");

            migrationBuilder.DropColumn(
                name: "PAG_Ajuste",
                table: "PagosVenta");

            migrationBuilder.AlterColumn<int>(
                name: "MP_ID",
                table: "Ventas",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
