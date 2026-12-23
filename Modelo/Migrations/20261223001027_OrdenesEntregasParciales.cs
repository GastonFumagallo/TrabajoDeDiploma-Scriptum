using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class OrdenesEntregasParciales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OR_MotivoCierre",
                table: "OrdenesReposicion",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RecepcionesOrden",
                columns: table => new
                {
                    REC_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OR_ID = table.Column<int>(type: "int", nullable: false),
                    REC_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    REC_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    REC_Remito = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecepcionesOrden", x => x.REC_ID);
                    table.ForeignKey(
                        name: "FK_RecepcionesOrden_OrdenesReposicion_OR_ID",
                        column: x => x.OR_ID,
                        principalTable: "OrdenesReposicion",
                        principalColumn: "OR_ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DetallesRecepcion",
                columns: table => new
                {
                    DRE_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    REC_ID = table.Column<int>(type: "int", nullable: false),
                    DOR_ID = table.Column<int>(type: "int", nullable: false),
                    DRE_Cantidad = table.Column<int>(type: "int", nullable: false),
                    DRE_Costo = table.Column<decimal>(type: "decimal(18,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DetallesRecepcion", x => x.DRE_ID);
                    table.CheckConstraint("CK_DetallesRecepcion_Cantidad", "[DRE_Cantidad] > 0");
                    table.CheckConstraint("CK_DetallesRecepcion_Costo", "[DRE_Costo] >= 0");
                    table.ForeignKey(
                        name: "FK_DetallesRecepcion_DetallesOrdenReposicion_DOR_ID",
                        column: x => x.DOR_ID,
                        principalTable: "DetallesOrdenReposicion",
                        principalColumn: "DOR_ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DetallesRecepcion_RecepcionesOrden_REC_ID",
                        column: x => x.REC_ID,
                        principalTable: "RecepcionesOrden",
                        principalColumn: "REC_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DetallesRecepcion_DOR_ID",
                table: "DetallesRecepcion",
                column: "DOR_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DetallesRecepcion_REC_ID",
                table: "DetallesRecepcion",
                column: "REC_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionesOrden_OR_ID",
                table: "RecepcionesOrden",
                column: "OR_ID");

            // Lo recibido pasa a ser la primera entrega de cada orden. Copia, compara y recién entonces quita las columnas, todo en
            // el mismo bloque: si algo no coincide, THROW lo corta y los datos originales siguen ahí.
            migrationBuilder.Sql(@"EXEC(N'
UPDATE OrdenesReposicion SET OR_MotivoCierre = N''Cerrada con faltante (versión anterior)''
WHERE OR_Estado = N''RECIBIDA'' AND EXISTS (SELECT 1 FROM DetallesOrdenReposicion d
    WHERE d.OR_ID = OrdenesReposicion.OR_ID AND ISNULL(d.DOR_CantidadRecibida, 0) < d.DOR_CantidadPedida);

INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha, REC_Usuario)
SELECT o.OR_ID, ISNULL(o.OR_FechaRecepcion, o.OR_Fecha), o.OR_UsuarioRecepcion FROM OrdenesReposicion o
WHERE EXISTS (SELECT 1 FROM DetallesOrdenReposicion d WHERE d.OR_ID = o.OR_ID AND d.DOR_CantidadRecibida > 0)
ORDER BY ISNULL(o.OR_FechaRecepcion, o.OR_Fecha), o.OR_ID;

INSERT INTO DetallesRecepcion (REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo)
SELECT r.REC_ID, d.DOR_ID, d.DOR_CantidadRecibida, ISNULL(d.DOR_CostoRecibido, d.DOR_CostoUnitario)
FROM DetallesOrdenReposicion d JOIN RecepcionesOrden r ON r.OR_ID = d.OR_ID
WHERE d.DOR_CantidadRecibida > 0;

-- Una entrega parcial que quedó como solicitada al volver a la versión anterior.
UPDATE OrdenesReposicion SET OR_Estado = N''RECIBIDA_PARCIAL''
WHERE OR_Estado = N''SOLICITADA'' AND EXISTS (SELECT 1 FROM RecepcionesOrden r WHERE r.OR_ID = OrdenesReposicion.OR_ID);

IF (SELECT ISNULL(SUM(DOR_CantidadRecibida), 0) FROM DetallesOrdenReposicion) <> (SELECT ISNULL(SUM(DRE_Cantidad), 0) FROM DetallesRecepcion)
   OR (SELECT ISNULL(SUM(DOR_CantidadRecibida * ISNULL(DOR_CostoRecibido, DOR_CostoUnitario)), 0) FROM DetallesOrdenReposicion)
      <> (SELECT ISNULL(SUM(DRE_Cantidad * DRE_Costo), 0) FROM DetallesRecepcion)
    THROW 50000, N''Las recepciones copiadas no coinciden con las unidades o los montos originales: no se modificó nada.'', 1;

ALTER TABLE DetallesOrdenReposicion DROP COLUMN DOR_CantidadRecibida, DOR_CostoRecibido;');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DOR_CantidadRecibida",
                table: "DetallesOrdenReposicion",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DOR_CostoRecibido",
                table: "DetallesOrdenReposicion",
                type: "decimal(18,2)",
                nullable: true);

            // Se pierde el detalle por entrega: queda el total, al costo promedio. La versión anterior no conoce el estado parcial.
            migrationBuilder.Sql(@"EXEC(N'
UPDATE d SET DOR_CantidadRecibida = t.Unidades, DOR_CostoRecibido = ROUND(t.Monto / t.Unidades, 2)
FROM DetallesOrdenReposicion d
JOIN (SELECT DOR_ID, SUM(DRE_Cantidad) AS Unidades, SUM(DRE_Cantidad * DRE_Costo) AS Monto FROM DetallesRecepcion GROUP BY DOR_ID) t
  ON t.DOR_ID = d.DOR_ID;
UPDATE OrdenesReposicion SET OR_Estado = N''SOLICITADA'' WHERE OR_Estado = N''RECIBIDA_PARCIAL'';');");

            migrationBuilder.DropTable(
                name: "DetallesRecepcion");

            migrationBuilder.DropTable(
                name: "RecepcionesOrden");

            migrationBuilder.DropColumn(
                name: "OR_MotivoCierre",
                table: "OrdenesReposicion");
        }
    }
}
