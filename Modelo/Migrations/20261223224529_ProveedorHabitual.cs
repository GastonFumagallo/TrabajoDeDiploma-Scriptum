using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class ProveedorHabitual : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PL_Habitual",
                table: "ProveedoresLibros",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "UX_ProveedoresLibros_UnHabitual",
                table: "ProveedoresLibros",
                column: "LIB_ID",
                unique: true,
                filter: "[PL_Habitual] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_ProveedoresLibros_UnHabitual",
                table: "ProveedoresLibros");

            migrationBuilder.DropColumn(
                name: "PL_Habitual",
                table: "ProveedoresLibros");
        }
    }
}
