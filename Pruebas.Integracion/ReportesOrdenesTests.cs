using Controladora;
using Modelo;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Reportes con entregas parciales del mismo proveedor: una orden abierta (6 de 10: 4 a $ 100 y 2 a $ 120)
    /// y otra cerrada con faltante (8 de 10 a $ 100).
    /// </summary>
    public class ReportesOrdenesTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private int parcial;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            parcial = await CrearOrdenAsync();
            await RecibirAsync(parcial, 4, 100m);
            await RecibirAsync(parcial, 2, 120m);
            int cerrada = await CrearOrdenAsync();
            await RecibirAsync(cerrada, 8, 100m);
            Assert.True((await Servicio.CerrarConFaltanteAsync(cerrada, (await LeerAsync(cerrada)).Version, "Agotado")).Exito);
        }

        private static Task<ResultadoReporte> ReporteAsync(TipoReporte tipo) => ReporteService.Instancia.GenerarAsync(
            new ParametrosReporte { Tipo = tipo, Desde = DateTime.Today.AddDays(-1), Hasta = DateTime.Today });

        [Fact(DisplayName = "Compras por proveedor: cada entrega a su costo, y el cumplimiento sólo mira órdenes cerradas")]
        public async Task ComprasPorProveedor()
        {
            var f = Assert.Single((await ReporteAsync(TipoReporte.ComprasPorProveedor)).Filas.Cast<ComprasProveedorDTO>());
            Assert.Equal((2, 1, 1), (f.Ordenes, f.Activas, f.Recibidas));
            Assert.Equal((20, 14, 2_000m, 1_440m, 0.8m), (f.UnidadesPedidas, f.UnidadesRecibidas, f.MontoEstimado, f.MontoRecibido, f.Cumplimiento));
        }

        [Fact(DisplayName = "Una entrega anulada no cuenta en ningún reporte")]
        public async Task NoCuentaLasAnuladas()
        {
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden"]);
            int segunda = (await Servicio.ObtenerRecepcionesAsync(parcial))[1].RecepcionId;
            Assert.True((await Servicio.AnularRecepcionAsync(parcial, segunda, (await LeerAsync(parcial)).Version, "Mal cargada")).Exito);

            var f = Assert.Single((await ReporteAsync(TipoReporte.ComprasPorProveedor)).Filas.Cast<ComprasProveedorDTO>());
            Assert.Equal((12, 1_200m, 0.8m), (f.UnidadesRecibidas, f.MontoRecibido, f.Cumplimiento));
            var orden = (await ReporteAsync(TipoReporte.OrdenesReposicion)).Filas.Cast<OrdenReporteDTO>().Single(x => x.OrdenId == parcial);
            Assert.Equal((4, 400m), (orden.UnidadesRecibidas, orden.MontoRecibido));
        }

        [Fact(DisplayName = "Órdenes: la parcial muestra lo recibido hasta ahora")]
        public async Task Ordenes()
        {
            var filas = (await ReporteAsync(TipoReporte.OrdenesReposicion)).Filas.Cast<OrdenReporteDTO>().ToList();
            Assert.Equal(2, filas.Count);
            var f = filas.Single(x => x.OrdenId == parcial);
            Assert.Equal(("Recibida parcialmente", 6, 640m), (f.Estado, f.UnidadesRecibidas, f.MontoRecibido));
        }
    }
}
