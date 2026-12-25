using Controladora;
using Controladora.Seguridad;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Exportar o imprimir un listado queda en "Eventos de seguridad", con quién y qué.</summary>
    public class AuditoriaSalidasTests(BaseDePruebas b) : PruebaConBase(b)
    {
        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            File.Delete(EventosPendientes.Ruta);
            await using var db = new Libreria();
            await db.AuditoriaSeguridad.ExecuteDeleteAsync();
            Base.IniciarSesion(AuditoriaService.PermisoVer);
        }

        public override async Task DisposeAsync()
        {
            File.Delete(EventosPendientes.Ruta);
            await base.DisposeAsync();
        }

        private static async Task<List<EventoSeguridadDTO>> EventosAsync(string? evento = null) =>
            await AuditoriaService.Instancia.ObtenerEventosAsync(new FiltroAuditoria { Desde = DateTime.Today.AddDays(-1), Hasta = DateTime.Today.AddDays(1), Operacion = evento });

        [Fact(DisplayName = "Exportar e imprimir quedan a nombre del usuario de la sesión y se pueden filtrar")]
        public async Task Registra()
        {
            await RegistroSalidas.ExportadoAsync("Clientes", 124, @"C:\x\Clientes.csv", "Solo activos");
            RegistroSalidas.Impreso("Auditoría — Eventos de seguridad", 32, "Período");

            var exportado = Assert.Single(await EventosAsync(BitacoraSeguridad.DatosExportados));
            Assert.Equal("Clientes · 124 filas · CSV · Clientes.csv · Solo activos", exportado.Detalle);
            Assert.Equal(Sesion.Instancia.Usuario!.USU_Nombre, exportado.Usuario);
            Assert.Equal(Environment.MachineName, exportado.Equipo);
            Assert.Equal("Auditoría — Eventos de seguridad · 32 filas · Período", Assert.Single(await EventosAsync(BitacoraSeguridad.DatosImpresos)).Detalle);
            Assert.Equal([BitacoraSeguridad.DatosExportados, BitacoraSeguridad.DatosImpresos], await AuditoriaService.Instancia.ObtenerTiposEventoAsync());
        }

        [Fact(DisplayName = "Unos filtros muy largos se recortan, sin perder el evento")]
        public async Task FiltrosLargos()
        {
            await RegistroSalidas.ExportadoAsync("Libros", 3, @"C:\x\Libros.csv", new string('a', 900));
            var e = Assert.Single(await EventosAsync());
            Assert.Equal(400, e.Detalle!.Length);
            Assert.StartsWith("Libros · 3 filas · CSV · Libros.csv · aaa", e.Detalle);
        }

        [Fact(DisplayName = "Si la base no acepta el evento, no se frena nada y el evento espera en la PC")]
        public async Task Espera()
        {
            await using var db = new Libreria();
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER TR_Falla_Prueba ON AuditoriaSeguridad INSTEAD OF INSERT AS THROW 51000, N'Falla de prueba', 1");
            try
            {
                await RegistroSalidas.ExportadoAsync("Ventas", 310, @"C:\x\Ventas.csv", null);
                RegistroSalidas.Impreso("Clientes", 5, null);
            }
            finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER TR_Falla_Prueba"); }

            Assert.Empty(await EventosAsync());
            Assert.Equal(["Ventas · 310 filas · CSV · Ventas.csv", "Clientes · 5 filas"], EventosPendientes.Leer().Select(p => p.Detalle));
            Assert.Equal(0, BitacoraSeguridad.CargarPendientes());
            Assert.Equal(2, (await EventosAsync()).Count);
        }
    }
}
