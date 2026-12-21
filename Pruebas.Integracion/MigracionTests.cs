using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Actualiza una base con datos previos, en una base propia que se crea y se borra en la prueba.</summary>
    [Collection("Base")]
    public class MigracionTests
    {
        private const string MigracionAnterior = "20261119180000_CompletarPermisos";

        [Fact(DisplayName = "La migración conserva los ajustes que cobraba cada medio de pago")]
        public async Task ConservaLosAjustesActuales()
        {
            var cadena = new SqlConnectionStringBuilder(ConfigurationHelper.GetConnectionString("DefaultConnection"))
            {
                InitialCatalog = "Libreria_Migracion_Pruebas",
            }.ConnectionString;
            BaseDePruebas.ExigirBaseDePruebas(cadena);

            await using var db = new Libreria();
            db.Database.SetConnectionString(cadena);
            await db.Database.EnsureDeletedAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync(MigracionAnterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO MetodosPago (MP_Nombre, MP_Estado) VALUES
                        (N'Efectivo', 1), (N' tarjeta de debito ', 1), (N'Tarjeta de crédito', 1),
                        (N'TRANSFERENCIA', 0), (N'Mercado Pago', 1);
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Cajeros');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Cajeros', N'', @estado);");

                await migrador.MigrateAsync();

                var medios = await db.MetodosPago.AsNoTracking().OrderBy(m => m.MP_ID)
                    .Select(m => new { Nombre = m.MP_Nombre, m.MP_Tipo, m.MP_PorcentajeAjuste, m.MP_Estado }).ToListAsync();
                Assert.Equal(new[]
                {
                    new { Nombre = "Efectivo", MP_Tipo = TipoMedioPago.Efectivo, MP_PorcentajeAjuste = 0m, MP_Estado = true },
                    new { Nombre = " tarjeta de debito ", MP_Tipo = TipoMedioPago.Debito, MP_PorcentajeAjuste = -5m, MP_Estado = true },
                    new { Nombre = "Tarjeta de crédito", MP_Tipo = TipoMedioPago.Credito, MP_PorcentajeAjuste = 10m, MP_Estado = true },
                    new { Nombre = "TRANSFERENCIA", MP_Tipo = TipoMedioPago.Transferencia, MP_PorcentajeAjuste = -2m, MP_Estado = false },
                    new { Nombre = "Mercado Pago", MP_Tipo = TipoMedioPago.Otro, MP_PorcentajeAjuste = 0m, MP_Estado = true },
                }, medios);

                var gruposConPermiso = await db.Grupos
                    .Where(g => g.Acciones.Any(a => a.ACC_Nombre == "GestionarMediosPago"))
                    .Select(g => g.GRU_Nombre).ToListAsync();
                Assert.Equal(new[] { "Administrador" }, gruposConPermiso);
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }
    }
}
