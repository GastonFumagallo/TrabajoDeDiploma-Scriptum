using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class OrdenesControles : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "OR_FechaEnvioCorreo",
                table: "OrdenesReposicion",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OR_Version",
                table: "OrdenesReposicion",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // La carga inicial los trae, pero ninguna migración los creaba: en una base nueva faltaban. Quien ya los tenía, los conserva.
            migrationBuilder.Sql(@"
DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
INSERT INTO Acciones (ACC_Nombre, FORM_ID)
SELECT n.Nombre, @inv FROM (VALUES (N'GenerarOrdenReposicion'), (N'RegistrarRecepcionOrden'), (N'CancelarOrden')) AS n(Nombre)
WHERE NOT EXISTS (SELECT 1 FROM Acciones a WHERE a.ACC_Nombre = n.Nombre);
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
WHERE a.ACC_Nombre IN (N'GenerarOrdenReposicion', N'RegistrarRecepcionOrden', N'CancelarOrden') AND g.GRU_Nombre = N'Administrador'
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Los permisos quedan: pueden venir de la carga inicial y estar asignados.
            migrationBuilder.DropColumn(
                name: "OR_FechaEnvioCorreo",
                table: "OrdenesReposicion");

            migrationBuilder.DropColumn(
                name: "OR_Version",
                table: "OrdenesReposicion");
        }
    }
}
