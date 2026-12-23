using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class HistorialEnviosOrden : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EnviosOrden",
                columns: table => new
                {
                    ENV_ID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OR_ID = table.Column<int>(type: "int", nullable: false),
                    ENV_Fecha = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ENV_Tipo = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ENV_Usuario = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ENV_Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: true),
                    ENV_Nota = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnviosOrden", x => x.ENV_ID);
                    table.CheckConstraint("CK_EnviosOrden_Tipo", "[ENV_Tipo] IN (N'PEDIDO', N'RECLAMO')");
                    table.ForeignKey(
                        name: "FK_EnviosOrden_OrdenesReposicion_OR_ID",
                        column: x => x.OR_ID,
                        principalTable: "OrdenesReposicion",
                        principalColumn: "OR_ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EnviosOrden_OR_ID",
                table: "EnviosOrden",
                column: "OR_ID");

            // Las fechas ya guardadas pasan al historial; quién y a qué dirección no se registraba. Va con EXEC porque el script
            // de creación se puede repetir, y la segunda vez la columna ya no existe.
            migrationBuilder.Sql(@"EXEC(N'INSERT INTO [EnviosOrden] ([OR_ID], [ENV_Fecha], [ENV_Tipo])
SELECT [OR_ID], [OR_FechaEnvioCorreo], N''PEDIDO'' FROM [OrdenesReposicion] WHERE [OR_FechaEnvioCorreo] IS NOT NULL ORDER BY [OR_FechaEnvioCorreo], [OR_ID]');");

            migrationBuilder.DropColumn(
                name: "OR_FechaEnvioCorreo",
                table: "OrdenesReposicion");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "OR_FechaEnvioCorreo",
                table: "OrdenesReposicion",
                type: "datetime2",
                nullable: true);

            migrationBuilder.Sql(@"EXEC(N'UPDATE o SET [OR_FechaEnvioCorreo] = e.Fecha FROM [OrdenesReposicion] o
JOIN (SELECT [OR_ID], MAX([ENV_Fecha]) Fecha FROM [EnviosOrden] WHERE [ENV_Tipo] = N''PEDIDO'' GROUP BY [OR_ID]) e ON e.[OR_ID] = o.[OR_ID]');");

            migrationBuilder.DropTable(
                name: "EnviosOrden");
        }
    }
}
