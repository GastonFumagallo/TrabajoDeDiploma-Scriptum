using Controladora;
using Controladora.Abm;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>"Orden activa" significa lo mismo en órdenes, inventario, proveedores y reportes.</summary>
    public class OrdenesConsultasTests(BaseDePruebas b) : PruebaConBase(b)
    {
        [Fact(DisplayName = "Sólo las órdenes pendientes y solicitadas cuentan como activas, en todos lados")]
        public async Task OrdenesActivas()
        {
            int libro = await Base.CrearLibroAsync(200m, 1);
            int proveedor = await Base.CrearProveedorAsync("Distribuidora Sur", (libro, 90m));
            await using (var db = new Libreria())
            {
                foreach (var (estado, cantidad) in new[]
                         { (EstadoOrden.Pendiente, 1), (EstadoOrden.Solicitada, 2), (EstadoOrden.Recibida, 4), (EstadoOrden.Cancelada, 8) })
                    db.OrdenesReposicion.Add(new OrdenReposicion
                    {
                        OR_PROV_ID = proveedor, OR_Estado = estado,
                        OR_Detalles = { new DetalleOrdenReposicion { LIB_ID = libro, DOR_CantidadPedida = cantidad, DOR_CostoUnitario = 90m } },
                    });
                await db.SaveChangesAsync();
            }

            var activas = await OrdenReposicionService.Instancia.ObtenerOrdenesAsync(new FiltroOrdenes());
            Assert.Equal(new[] { 1, 2 }, activas.Select(o => o.Unidades).Order());
            Assert.Equal(3, (await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario())).Single().EnPedido);
            // Óptimo 10, stock 1, en pedido 3.
            Assert.Equal(6, (await OrdenReposicionService.Instancia.SugerirItemsAsync(new[] { libro }, proveedor)).Single().CantidadPedida);
            Assert.Equal(2, (await ProveedorService.Instancia.ObtenerTodosAsync(new FiltroProveedores())).Single().OrdenesActivas);

            var reporte = await ReporteService.Instancia.GenerarAsync(new ParametrosReporte
            {
                Tipo = TipoReporte.ComprasPorProveedor, Desde = DateTime.Today, Hasta = DateTime.Today,
            });
            var fila = Assert.Single(reporte.Filas.Cast<ComprasProveedorDTO>());
            Assert.Equal((4, 2, 1, 1), (fila.Ordenes, fila.Activas, fila.Recibidas, fila.Canceladas));
        }
    }
}
