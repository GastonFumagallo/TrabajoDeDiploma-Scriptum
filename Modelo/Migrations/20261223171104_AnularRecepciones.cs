using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Modelo.Migrations
{
    /// <inheritdoc />
    public partial class AnularRecepciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "REC_Anulada",
                table: "RecepcionesOrden",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "REC_FechaAnulacion",
                table: "RecepcionesOrden",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REC_MotivoAnulacion",
                table: "RecepcionesOrden",
                type: "nvarchar(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REC_UsuarioAnulacion",
                table: "RecepcionesOrden",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            // Anular mueve stock y puede reabrir una orden: se asigna sólo a Administrador.
            migrationBuilder.Sql(@"
DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
INSERT INTO Acciones (ACC_Nombre, FORM_ID)
SELECT N'AnularRecepcionOrden', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'AnularRecepcionOrden');
INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
WHERE a.ACC_Nombre = N'AnularRecepcionOrden' AND g.GRU_Nombre = N'Administrador'
  AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // La versión anterior no distingue las anuladas: las contaría como recibidas. Su stock ya se descontó. El permiso queda.
            migrationBuilder.Sql("EXEC(N'DELETE FROM RecepcionesOrden WHERE REC_Anulada = 1');");

            migrationBuilder.DropColumn(
                name: "REC_Anulada",
                table: "RecepcionesOrden");

            migrationBuilder.DropColumn(
                name: "REC_FechaAnulacion",
                table: "RecepcionesOrden");

            migrationBuilder.DropColumn(
                name: "REC_MotivoAnulacion",
                table: "RecepcionesOrden");

            migrationBuilder.DropColumn(
                name: "REC_UsuarioAnulacion",
                table: "RecepcionesOrden");
        }
    }
}
