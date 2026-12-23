using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Mínimo, punto y óptimo sugeridos con las ventas reales. Escenario habitual: libro con 200 en stock desde siempre, y un
    /// proveedor que tarda 7 días. Con 45 vendidas en 90 días corresponde 4 / 7 / 22.
    /// </summary>
    public class SugerenciaParametrosTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static readonly InventarioService Servicio = InventarioService.Instancia;
        private static readonly ParametrosStock Inicial = new(2, 5, 10), Rayuela = new(4, 7, 22);
        private int libro, proveedor;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. PermisosVenta, "AjustarStock"]);
            libro = await Base.CrearLibroAsync(1_000m, 200);
            proveedor = await CrearProveedorAsync("Distribuidora Sur", 7, 100m);
            await CajaService.Instancia.AbrirCajaAsync(0m);
        }

        private async Task<int> CrearProveedorAsync(string empresa, int? plazo, decimal precio, bool activo = true)
        {
            int id = await Base.CrearProveedorAsync(empresa, (libro, precio));
            await using var db = new Libreria();
            await db.Proveedores.Where(p => p.PROV_ID == id).ExecuteUpdateAsync(s => s
                .SetProperty(p => p.PROV_PlazoEntregaDias, plazo).SetProperty(p => p.PROV_Activo, activo));
            return id;
        }

        /// <summary>Vende ahora y corre la venta, con su movimiento de stock, a hace esos días.</summary>
        private async Task<int> VenderAsync(int cantidad, int haceDias)
        {
            int venta = await Base.VenderAsync(libro, cantidad, await Base.MedioAsync("Efectivo"));
            DateTime fecha = DateTime.Today.AddDays(-haceDias);
            await using var db = new Libreria();
            await db.Ventas.Where(v => v.VEN_ID == venta).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, fecha));
            int movimiento = await db.MovimientosStock.Where(m => m.LIB_ID == libro).MaxAsync(m => m.MOV_ID);
            await db.MovimientosStock.Where(m => m.MOV_ID == movimiento).ExecuteUpdateAsync(s => s.SetProperty(m => m.MOV_Fecha, fecha));
            return venta;
        }

        private static async Task<int> DevolverAsync(int venta, int cantidad)
        {
            var datos = await DevolucionesService.Instancia.PrepararAsync(venta);
            var items = new[] { new ItemDevolucion(datos.Lineas.Single().DetalleId, cantidad, 0) };
            var r = await DevolucionesService.Instancia.RegistrarAsync(
                new(venta, datos.CajaId ?? 0, items, "Ya lo tenía", DevolucionesService.Instancia.Calcular(datos, items).Total));
            return r.DevolucionId;
        }

        private async Task MovimientoAsync(int haceDias, int anterior, int resultante, string tipo)
        {
            await using var db = new Libreria();
            db.MovimientosStock.Add(new MovimientoStock
            {
                LIB_ID = libro, MOV_Fecha = DateTime.Today.AddDays(-haceDias), MOV_Tipo = tipo,
                MOV_Cantidad = resultante - anterior, MOV_StockAnterior = anterior, MOV_StockResultante = resultante,
            });
            await db.SaveChangesAsync();
        }

        private static async Task<SugerenciaParametrosDTO> LeerAsync(CriterioReposicion? criterio = null) =>
            Assert.Single(await Servicio.SugerirParametrosAsync(criterio ?? new()));

        private static async Task<ParametrosStock> ParametrosAsync(int id)
        {
            await using var db = new Libreria();
            return await db.Libros.Where(l => l.LIB_ID == id)
                .Select(l => new ParametrosStock(l.LIB_StockMinimo, l.LIB_PuntoReposicion, l.LIB_StockOptimo)).SingleAsync();
        }

        [Fact(DisplayName = "Sugiere con lo vendido en el período y el plazo del proveedor, sin cambiar nada")]
        public async Task Sugiere()
        {
            await VenderAsync(45, 10);
            var s = await LeerAsync();
            Assert.Equal((45, 7, "Distribuidora Sur", null), (s.Vendidas, s.PlazoEntregaDias, s.Proveedor, s.Aviso));
            Assert.Equal((Inicial, Rayuela, true), (s.Actual, s.Sugerido, s.HayCambios));
            Assert.Equal(("2 → 4", "5 → 7", "10 → 22"), (s.Minimo, s.Punto, s.Optimo));
            Assert.Equal(Inicial, await ParametrosAsync(libro));
        }

        [Fact(DisplayName = "Cuenta los días completos del período: ni hoy ni antes")]
        public async Task Periodo()
        {
            await VenderAsync(1, 0);
            await VenderAsync(2, 1);
            await VenderAsync(4, 90);
            await VenderAsync(8, 91);
            Assert.Equal(6, (await LeerAsync()).Vendidas);
            Assert.Equal(2, (await LeerAsync(new(30))).Vendidas);
        }

        [Fact(DisplayName = "No cuenta las ventas anuladas y resta lo devuelto, salvo que la devolución se anule")]
        public async Task AnuladasYDevoluciones()
        {
            int anulada = await VenderAsync(20, 0), devuelta = await VenderAsync(10, 0), vieja = await VenderAsync(10, 0);
            Assert.True((await FacadeVentas.Instancia.AnularVentaAsync(anulada, "Error de carga")).Exito);
            int devolucion = await DevolverAsync(devuelta, 4);
            await DevolverAsync(vieja, 5);
            await using (var db = new Libreria())
            {
                await db.Ventas.Where(v => v.VEN_ID != vieja).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, DateTime.Today.AddDays(-5)));
                await db.Ventas.Where(v => v.VEN_ID == vieja).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, DateTime.Today.AddDays(-200)));
            }
            Assert.Equal(6, (await LeerAsync()).Vendidas);   // la devolución de la venta vieja no resta

            await DevolucionesService.Instancia.AnularAsync(devolucion, "Error de carga");
            Assert.Equal(10, (await LeerAsync()).Vendidas);
        }

        [Fact(DisplayName = "Un libro nuevo se calcula con los días que lleva, y con menos de 30 no se sugiere")]
        public async Task LibroNuevo()
        {
            await MovimientoAsync(45, 0, 200, TipoMovimientoStock.AltaInicial);
            await VenderAsync(45, 10);
            var s = await LeerAsync();
            Assert.Equal((new ParametrosStock(7, 14, 44), null), (s.Sugerido, s.Aviso));

            await using (var db = new Libreria())
                await db.MovimientosStock.Where(m => m.MOV_Tipo == TipoMovimientoStock.AltaInicial)
                    .ExecuteUpdateAsync(u => u.SetProperty(m => m.MOV_Fecha, DateTime.Today.AddDays(-29)));
            Assert.Equal((null, CalculadoraReposicion.LibroNuevo), ((await LeerAsync()).Sugerido, (await LeerAsync()).Aviso));
        }

        [Fact(DisplayName = "Un libro anterior al historial de stock no se toma por nuevo")]
        public async Task LibroAnteriorAlHistorial()
        {
            await VenderAsync(45, 10);   // su primer movimiento es esta venta, y ya tenía stock
            Assert.Equal(Rayuela, (await LeerAsync()).Sugerido);

            // Aunque estuviera en cero al empezar el historial: si vendió antes, ya existía.
            await using var db = new Libreria();
            await db.MovimientosStock.ExecuteUpdateAsync(s => s.SetProperty(m => m.MOV_StockAnterior, 0).SetProperty(m => m.MOV_Fecha, DateTime.Today.AddDays(-5)));
            await db.Ventas.ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, DateTime.Today.AddDays(-90)));
            Assert.Equal(Rayuela, (await LeerAsync()).Sugerido);
        }

        [Fact(DisplayName = "Avisa si estuvo sin stock en el período, y sugiere igual")]
        public async Task EstuvoSinStock()
        {
            await MovimientoAsync(200, 5, 0, TipoMovimientoStock.AjusteEgreso);
            await MovimientoAsync(150, 0, 200, TipoMovimientoStock.AjusteIngreso);
            await VenderAsync(45, 10);
            Assert.Null((await LeerAsync()).Aviso);   // fue antes del período

            await MovimientoAsync(20, 0, 200, TipoMovimientoStock.AjusteIngreso);   // recién volvió a tener dentro del período
            var s = await LeerAsync();
            Assert.Equal((Rayuela, InventarioService.AvisoSinStock), (s.Sugerido, s.Aviso));
        }

        [Fact(DisplayName = "Usa el proveedor activo más barato; sin proveedor o sin plazo, lo dice")]
        public async Task ProveedorHabitual()
        {
            await VenderAsync(45, 10);
            await CrearProveedorAsync("Inactivo y barato", 30, 10m, activo: false);
            Assert.Equal("Distribuidora Sur", (await LeerAsync()).Proveedor);

            await CrearProveedorAsync("Más barato", null, 50m);
            var s = await LeerAsync();
            Assert.Equal(("Más barato", null, CalculadoraReposicion.SinPlazo), (s.Proveedor, s.PlazoEntregaDias, s.Aviso));

            await using var db = new Libreria();
            await db.Proveedores.ExecuteUpdateAsync(u => u.SetProperty(p => p.PROV_Activo, false));
            Assert.Equal((null, CalculadoraReposicion.SinProveedor), ((await LeerAsync()).Proveedor, (await LeerAsync()).Aviso));
        }

        [Fact(DisplayName = "Los libros dados de baja no se muestran, y un número fuera de los límites se rechaza")]
        public async Task InactivosYLimites()
        {
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.SugerirParametrosAsync(new(29)));
            await using var db = new Libreria();
            await db.Libros.ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Activo, false));
            Assert.Empty(await Servicio.SugerirParametrosAsync(new()));
        }

        [Fact(DisplayName = "Aplicar cambia los libros elegidos, los audita y saltea los que cambiaron o se dieron de baja")]
        public async Task Aplicar()
        {
            int otro = await Base.CrearLibroAsync(100m, 5), cambiado = await Base.CrearLibroAsync(100m, 5),
                baja = await Base.CrearLibroAsync(100m, 5);
            await using var db = new Libreria();
            await db.Libros.Where(l => l.LIB_ID == cambiado).ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_StockOptimo, 11));
            await db.Libros.Where(l => l.LIB_ID == baja).ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Activo, false));

            var r = await Servicio.AplicarParametrosAsync(
            [
                new(libro, "Rayuela", Inicial, Rayuela), new(otro, "Dune", Inicial, new(2, 5, 12)),
                new(cambiado, "Ficciones", Inicial, Rayuela), new(baja, "El túnel", Inicial, Rayuela),
            ]);

            Assert.True(r.Exito, r.Mensaje);
            Assert.StartsWith("Se actualizaron 2 libros.", r.Mensaje);
            Assert.Contains("Ficciones", r.Mensaje);
            Assert.Contains("El túnel", r.Mensaje);
            Assert.Equal((Rayuela, new(2, 5, 12), new(2, 5, 11), Inicial),
                (await ParametrosAsync(libro), await ParametrosAsync(otro), await ParametrosAsync(cambiado), await ParametrosAsync(baja)));

            var filas = await db.AuditoriaLibros.AsNoTracking().OrderBy(a => a.AUL_ID).ToListAsync();
            Assert.All(filas, f => Assert.Equal((OperacionAuditoriaLibro.ParametrosStock, BaseDePruebas.NombreUsuario), (f.AUL_Operacion, f.AUL_Usuario)));
            Assert.Equal(
                [(libro, "Stock mínimo", "2", "4"), (libro, "Punto de reposición", "5", "7"), (libro, "Stock óptimo", "10", "22"), (otro, "Stock óptimo", "10", "12")],
                filas.Select(f => (f.LIB_ID, f.AUL_Campo, f.AUL_ValorAnterior, f.AUL_ValorNuevo)));
        }

        [Fact(DisplayName = "Con un valor incoherente no se cambia ningún libro")]
        public async Task AplicarIncoherente()
        {
            int otro = await Base.CrearLibroAsync(100m, 5);
            var r = await Servicio.AplicarParametrosAsync([new(libro, "Rayuela", Inicial, Rayuela), new(otro, "Dune", Inicial, new(9, 5, 12))]);
            Assert.False(r.Exito);
            Assert.Equal(Inicial, await ParametrosAsync(libro));
        }

        [Fact(DisplayName = "Si todos cambiaron mientras tanto, no es un éxito")]
        public async Task AplicarNinguno()
        {
            var r = await Servicio.AplicarParametrosAsync([new(libro, "Rayuela", new(1, 1, 1), Rayuela)]);
            Assert.Equal((false, true, Inicial), (r.Exito, r.Desactualizada, await ParametrosAsync(libro)));
        }

        [Fact(DisplayName = "Editar un solo libro sigue guardando y auditando")]
        public async Task EditarUno()
        {
            var r = await Servicio.ActualizarParametrosAsync(new() { LibroId = libro, StockMinimo = 4, PuntoReposicion = 7, StockOptimo = 22 });
            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal(Rayuela, await ParametrosAsync(libro));
            await using var db = new Libreria();
            Assert.Equal(3, await db.AuditoriaLibros.CountAsync());
        }

        [Fact(DisplayName = "Sin el permiso para ajustar stock, el servicio no sugiere, ni cambia parámetros, ni ajusta")]
        public async Task SinPermiso()
        {
            Base.IniciarSesion(PermisosVenta);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.SugerirParametrosAsync(new()));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.AplicarParametrosAsync([new(libro, "Rayuela", Inicial, Rayuela)]));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.ActualizarParametrosAsync(new() { LibroId = libro, StockOptimo = 1 }));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.AjustarStockAsync(new() { LibroId = libro, Cantidad = 1, Motivo = "Prueba" }));
            Assert.Equal((200, Inicial), (await StockAsync(libro), await ParametrosAsync(libro)));
        }
    }
}
