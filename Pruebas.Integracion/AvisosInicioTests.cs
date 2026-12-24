using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Qué cuentan los avisos del inicio. El libro de la base arranca sin stock, con mínimo 2, punto de reposición 5 y óptimo 10.
    /// </summary>
    public class AvisosInicioTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private static Task<PendientesReposicion> PendientesAsync() => AvisosInicioService.Instancia.ObtenerPendientesAsync();

        private static async Task<List<int>> FaltaPedirAsync() =>
            (await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario { Estado = FiltroEstadoStock.FaltaPedir })).Select(p => p.LibroId).ToList();

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Entrar(conInventario: true);
            await FijarAsync(stock: 0);
        }

        private static void Entrar(bool conInventario) => PermisoService.Instancia.CargarPermisos(
            [.. BaseDePruebas.PermisosOrden, "DevolverProveedor"], conInventario ? [InventarioService.Formulario] : []);

        private async Task FijarAsync(int stock, bool activo = true, int optimo = 10)
        {
            await using var db = new Libreria();
            await db.Libros.Where(l => l.LIB_ID == Libro).ExecuteUpdateAsync(s => s
                .SetProperty(l => l.LIB_Stock, stock).SetProperty(l => l.LIB_Activo, activo)
                .SetProperty(l => l.LIB_StockMinimo, 2).SetProperty(l => l.LIB_PuntoReposicion, 5).SetProperty(l => l.LIB_StockOptimo, optimo));
        }

        private static async Task PrometerAsync(int orden, int diasAtras)
        {
            await using var db = new Libreria();
            var fecha = DateTime.Today.AddDays(-diasAtras);
            await db.OrdenesReposicion.Where(o => o.OR_ID == orden).ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaPrometida, fecha));
        }

        [Theory(DisplayName = "Para pedir: desde el punto de reposición para abajo, y aparte los que no tienen stock")]
        [InlineData(0, 1, 1)]
        [InlineData(1, 1, 0)]
        [InlineData(5, 1, 0)]
        [InlineData(6, 0, 0)]
        public async Task ParaPedir(int stock, int libros, int sinStock)
        {
            await FijarAsync(stock);
            var p = await PendientesAsync();
            Assert.Equal((libros, sinStock), (p.ParaPedir, p.SinStock));
            Assert.Equal(libros, (await FaltaPedirAsync()).Count);
        }

        [Fact(DisplayName = "Un libro dado de baja, o que ya llega al óptimo, no se avisa")]
        public async Task NoSeAvisa()
        {
            await FijarAsync(0, activo: false);
            Assert.Equal(0, (await PendientesAsync()).ParaPedir);
            await FijarAsync(5, optimo: 5);
            Assert.Equal(0, (await PendientesAsync()).ParaPedir);
        }

        [Theory(DisplayName = "Lo que ya está pedido no se vuelve a avisar; si se pidió de menos, sí")]
        [InlineData(10, 0)]
        [InlineData(9, 1)]
        public async Task YaPedido(int cantidad, int esperado)
        {
            await CrearOrdenAsync(cantidad);
            Assert.Equal(esperado, (await PendientesAsync()).ParaPedir);
            Assert.Equal(esperado, (await FaltaPedirAsync()).Count);
        }

        [Fact(DisplayName = "Al cancelar la orden, el libro vuelve a faltar")]
        public async Task Cancelada()
        {
            int orden = await CrearOrdenAsync();
            Assert.True((await Servicio.CancelarAsync(orden, (await LeerAsync(orden)).Version, Motivo)).Exito);
            var p = await PendientesAsync();
            Assert.Equal((1, 0), (p.ParaPedir, p.Borradores));
        }

        [Fact(DisplayName = "Un borrador se avisa hasta que se emite")]
        public async Task Borrador()
        {
            int orden = await CrearOrdenAsync();
            Assert.Equal(1, (await PendientesAsync()).Borradores);
            await EmitirAsync(orden);
            Assert.Equal(0, (await PendientesAsync()).Borradores);
        }

        [Fact(DisplayName = "Atrasadas: cuenta las vencidas y dice los días de la más vieja; hoy todavía no es atraso")]
        public async Task Atrasadas()
        {
            int hoy = await CrearOrdenAsync(), dos = await CrearOrdenAsync(), nueve = await CrearOrdenAsync();
            foreach (var (orden, dias) in new[] { (hoy, 0), (dos, 2), (nueve, 9) })
            {
                await EmitirAsync(orden);
                await PrometerAsync(orden, dias);
            }
            var p = await PendientesAsync();
            Assert.Equal((2, 9), (p.Atrasadas, p.DiasDeAtraso));
        }

        [Fact(DisplayName = "Una devolución se avisa hasta que el proveedor responde")]
        public async Task Devolucion()
        {
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            Assert.True((await RecibirAsync(orden, 10)).Exito);
            var servicio = DevolucionProveedorService.Instancia;
            var renglon = (await servicio.ObtenerRecibidosAsync(Proveedor)).Single().RenglonId;
            var r = await servicio.RegistrarAsync(new DevolucionProveedorSolicitud
            {
                ProveedorId = Proveedor, Motivo = MotivoDevolucionProveedor.Fallado, Lineas = [(renglon, 2)],
            });
            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal(1, (await PendientesAsync()).Devoluciones);
            Assert.True((await servicio.ReponerAsync(r.Id)).Exito);
            Assert.Equal(0, (await PendientesAsync()).Devoluciones);
        }

        [Fact(DisplayName = "Quien no puede entrar a Inventario no recibe avisos")]
        public async Task SinPermiso()
        {
            await CrearOrdenAsync(1);
            Assert.NotEmpty((await PendientesAsync()).Avisos());
            Entrar(conInventario: false);
            Assert.Empty((await PendientesAsync()).Avisos());
        }
    }
}
