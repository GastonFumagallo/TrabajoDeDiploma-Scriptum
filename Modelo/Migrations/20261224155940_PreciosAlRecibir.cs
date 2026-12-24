using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class PreciosAlRecibir : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DRE_CostoAnterior",
                table: "DetallesRecepcion",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DRE_PrecioAnterior",
                table: "DetallesRecepcion",
                type: "decimal(18,2)",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_DetallesRecepcion_Anteriores",
                table: "DetallesRecepcion",
                sql: "([DRE_CostoAnterior] IS NULL AND [DRE_PrecioAnterior] IS NULL) OR ([DRE_CostoAnterior] IS NOT NULL AND [DRE_PrecioAnterior] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_DetallesRecepcion_Anteriores",
                table: "DetallesRecepcion");

            migrationBuilder.DropColumn(
                name: "DRE_CostoAnterior",
                table: "DetallesRecepcion");

            migrationBuilder.DropColumn(
                name: "DRE_PrecioAnterior",
                table: "DetallesRecepcion");
        }
    }
}
