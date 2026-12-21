using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Las devoluciones restan en su propia fecha. Escenario: en noviembre se venden 2 libros de $ 10.000 (costo $ 5.000)
    /// y en diciembre vuelve uno.
    /// </summary>
    public class ReportesConDevolucionesTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Motivo = "Ya lo tenía";
        private static readonly DateTime Noviembre = new(2026, 11, 28, 11, 0, 0), Diciembre = new(2026, 12, 3, 17, 0, 0);
        private int libro;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(100_000m);
            libro = await Base.CrearLibroAsync(10_000m, 10);
        }

        private async Task<int> VenderAsync(int cantidad = 2, DateTime? fecha = null, string medio = "Efectivo")
        {
            int venta = await Base.VenderAsync(libro, cantidad, await Base.MedioAsync(medio));
            var cuando = fecha ?? Noviembre;
            await using var db = new Libreria();
            await db.Ventas.Where(v => v.VEN_ID == venta).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, cuando));
            return venta;
        }

        private static async Task<int> DevolverAsync(int venta, int danados = 0, DateTime? fecha = null)
        {
            // El plazo se prueba aparte: acá la venta se trae a hoy mientras se registra la devolución.
            await using var db = new Libreria();
            var original = await db.Ventas.Where(v => v.VEN_ID == venta).Select(v => v.VEN_Fecha).SingleAsync();
            await db.Ventas.Where(v => v.VEN_ID == venta).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, DateTime.Now));
            var servicio = DevolucionesService.Instancia;
            var datos = await servicio.PrepararAsync(venta);
            var items = new[] { new ItemDevolucion(datos.Lineas.Single().DetalleId, 1, danados) };
            int id = (await servicio.RegistrarAsync(new(venta, datos.CajaId!.Value, items, Motivo, servicio.Calcular(datos, items).Total))).DevolucionId;

            await db.Ventas.Where(v => v.VEN_ID == venta).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, original));
            var cuando = fecha ?? Diciembre;
            await db.Devoluciones.Where(d => d.DEV_ID == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.DEV_Fecha, cuando));
            return id;
        }

        private static ParametrosReporte Mes(DateTime mes, TipoReporte tipo = TipoReporte.VentasPorPeriodo, int? medio = null) => new()
        {
            Tipo = tipo,
            Desde = new DateTime(mes.Year, mes.Month, 1),
            Hasta = new DateTime(mes.Year, mes.Month, 1).AddMonths(1).AddDays(-1),
            Agrupacion = Agrupacion.Mensual,
            MetodoPagoId = medio,
            TopN = 10,
            ExcluirConsumidorFinal = false,   // las ventas de prueba son a Consumidor Final
        };

        private static Task<ResumenKpisDTO> KpisAsync(DateTime mes, int? medio = null) =>
            ReporteService.Instancia.ObtenerKpisVentasAsync(Mes(mes, medio: medio));

        private static async Task<List<T>> FilasAsync<T>(ParametrosReporte p) =>
            (await ReporteService.Instancia.GenerarAsync(p)).Filas.Cast<T>().ToList();

        private static Task<PaginaVentas> ListarAsync(DateTime? mes = null, EstadoVentaFiltro estado = EstadoVentaFiltro.Todas, int? medio = null) =>
            ControladoraVentas.Instancia.BuscarVentasAsync(new FiltroVentas
            {
                Desde = mes is DateTime m ? new DateTime(m.Year, m.Month, 1) : null,
                Hasta = mes is DateTime h ? new DateTime(h.Year, h.Month, 1).AddMonths(1).AddDays(-1) : null,
                Estado = estado,
                MetodoPagoId = medio,
            }, 1, null);

        [Fact(DisplayName = "La devolución resta en su propia fecha y no en la de la venta")]
        public async Task RestaEnSuPropiaFecha()
        {
            await DevolverAsync(await VenderAsync());

            var noviembre = await KpisAsync(Noviembre);
            Assert.Equal((20_000m, 0m, 20_000m, 2, 10_000m),
                (noviembre.Vendido, noviembre.Devuelto, noviembre.TotalFacturado, noviembre.Unidades, noviembre.CMV));
            var diciembre = await KpisAsync(Diciembre);
            Assert.Equal((0, 0m, 10_000m, -10_000m, -1),
                (diciembre.CantidadVentas, diciembre.Vendido, diciembre.Devuelto, diciembre.TotalFacturado, diciembre.Unidades));
            Assert.Equal((0m, 0m), (diciembre.Margen, diciembre.TicketPromedio));

            var fila = Assert.Single(await FilasAsync<ReporteVentasDTO>(Mes(Diciembre)));
            Assert.Equal((0m, 10_000m, -10_000m, -1, -5_000m), (fila.Vendido, fila.Devuelto, fila.Facturado, fila.Unidades, fila.CMV));
            var medio = Assert.Single(await FilasAsync<VentasMedioPagoDTO>(Mes(Diciembre, TipoReporte.VentasPorMedioPago)));
            Assert.Equal(("Efectivo", 0, 0m, 10_000m, -10_000m, 0m),
                (medio.MedioPago, medio.CantidadVentas, medio.Vendido, medio.Devuelto, medio.Facturado, medio.Participacion));
        }

        [Theory(DisplayName = "El costo descuenta sólo los libros sanos")]
        [InlineData(0, -5_000)]
        [InlineData(1, 0)]
        public async Task ElCostoDescuentaSoloLosSanos(int danados, int cmv)
        {
            await DevolverAsync(await VenderAsync(), danados);
            var kpis = await KpisAsync(Diciembre);
            Assert.Equal(((decimal)cmv, -1), (kpis.CMV, kpis.Unidades));
        }

        [Fact(DisplayName = "El filtro por medio de pago alcanza a las devoluciones")]
        public async Task FiltraPorMedioDePago()
        {
            await DevolverAsync(await VenderAsync(medio: "Tarjeta de crédito"));
            int efectivo = await Base.MedioAsync("Efectivo"), credito = await Base.MedioAsync("Tarjeta de crédito");
            Assert.Equal((0m, 0), ((await KpisAsync(Diciembre, efectivo)).Devuelto, (await KpisAsync(Diciembre, efectivo)).Unidades));
            Assert.Equal((11_000m, -1), ((await KpisAsync(Diciembre, credito)).Devuelto, (await KpisAsync(Diciembre, credito)).Unidades));
            Assert.Equal(0m, (await ListarAsync(Diciembre, medio: efectivo)).Metricas.TotalDevuelto);
            Assert.Equal(11_000m, (await ListarAsync(Diciembre, medio: credito)).Metricas.TotalDevuelto);
        }

        [Fact(DisplayName = "El ranking de productos resta unidades y el de clientes, lo reintegrado")]
        public async Task RankingDeProductosYClientes_Netos()
        {
            await DevolverAsync(await VenderAsync(fecha: Diciembre.AddDays(-1)));

            var producto = Assert.Single(await FilasAsync<ReporteProductoRankingDTO>(Mes(Diciembre, TipoReporte.RankingProductos)));
            Assert.Equal((1, 10_000m, 5_000m, 1m), (producto.Unidades, producto.Recaudado, producto.CMV, producto.Participacion));
            var cliente = Assert.Single(await FilasAsync<ClienteRankingDTO>(Mes(Diciembre, TipoReporte.MejoresClientes)));
            Assert.Equal((1, 10_000m, 20_000m, Diciembre.AddDays(-1)), (cliente.Compras, cliente.Total, cliente.TicketPromedio, cliente.UltimaCompra));
        }

        [Fact(DisplayName = "Un cliente que en el período sólo devolvió aparece en negativo, sin fecha de compra")]
        public async Task RankingDeClientes_SoloDevolvio()
        {
            await DevolverAsync(await VenderAsync());
            var reporte = await ReporteService.Instancia.GenerarAsync(Mes(Diciembre, TipoReporte.MejoresClientes));
            var cliente = Assert.Single(reporte.Filas.Cast<ClienteRankingDTO>());
            Assert.Equal((0, -10_000m, 0m, null, 0m),
                (cliente.Compras, cliente.Total, cliente.TicketPromedio, cliente.UltimaCompra, cliente.Participacion));
            Assert.Equal(0m, reporte.Kpis.Single(k => k.Titulo == "Clientes con compras").Valor);
            var productos = await ReporteService.Instancia.GenerarAsync(Mes(Diciembre, TipoReporte.RankingProductos));
            Assert.Equal(0m, productos.Kpis.Single(k => k.Titulo == "Títulos vendidos").Valor);
        }

        [Fact(DisplayName = "Las devoluciones anuladas no cuentan en ningún lado")]
        public async Task LasAnuladasNoCuentan()
        {
            int venta = await VenderAsync();
            await DevolucionesService.Instancia.AnularAsync(await DevolverAsync(venta), Motivo);

            var kpis = await KpisAsync(Diciembre);
            Assert.Equal((0m, 0, 0m), (kpis.Devuelto, kpis.Unidades, kpis.CMV));
            Assert.Empty(await FilasAsync<ReporteProductoRankingDTO>(Mes(Diciembre, TipoReporte.RankingProductos)));
            var fila = (await ListarAsync()).Ventas.Single();
            Assert.Equal((0m, "Completada"), (fila.Devuelto, fila.Estado));
            Assert.Equal(0m, (await ListarAsync(Diciembre)).Metricas.TotalDevuelto);
            Assert.Equal(0, ControladoraDetallesVenta.Instancia.BuscarDetalles(venta).Single().Devueltos);
            Assert.Empty((await ControladoraVentas.Instancia.GenerarTicketAsync(venta))!.Devoluciones);
        }

        [Fact(DisplayName = "El listado muestra lo devuelto y el estado que corresponde")]
        public async Task Listado_EstadoYDevuelto()
        {
            int venta = await VenderAsync();
            await DevolverAsync(venta);
            var fila = (await ListarAsync()).Ventas.Single();
            Assert.Equal((10_000m, "Devolución parcial", true, false), (fila.Devuelto, fila.Estado, fila.TieneDevoluciones, fila.DevueltaCompleta));
            Assert.Equal(1, ControladoraDetallesVenta.Instancia.BuscarDetalles(venta).Single().Devueltos);

            await DevolverAsync(venta);
            fila = (await ListarAsync()).Ventas.Single();
            Assert.Equal((20_000m, "Devuelta", true), (fila.Devuelto, fila.Estado, fila.DevueltaCompleta));
            Assert.Equal(2, ControladoraDetallesVenta.Instancia.BuscarDetalles(venta).Single().Devueltos);
        }

        [Fact(DisplayName = "Las métricas de un mes sin ventas igual muestran lo devuelto")]
        public async Task Metricas_PeriodoSinVentas()
        {
            await DevolverAsync(await VenderAsync());
            var m = (await ListarAsync(Diciembre)).Metricas;
            Assert.Equal((0, 0m, 10_000m, -10_000m), (m.CantidadCompletadas, m.TotalVendido, m.TotalDevuelto, m.TotalRecaudado));
            m = (await ListarAsync(Noviembre)).Metricas;
            Assert.Equal((20_000m, 0m, 20_000m), (m.TotalVendido, m.TotalDevuelto, m.TotalRecaudado));
        }

        [Fact(DisplayName = "El ticket promedio no resta las devoluciones")]
        public async Task Metricas_TicketPromedioNoResta()
        {
            await DevolverAsync(await VenderAsync(fecha: Diciembre));
            Assert.Equal(20_000m, (await ListarAsync(Diciembre)).Metricas.TicketPromedio);
            Assert.Equal(20_000m, (await KpisAsync(Diciembre)).TicketPromedio);
        }

        [Fact(DisplayName = "El filtro \"Con devoluciones\" y el de completadas")]
        public async Task FiltroConDevoluciones()
        {
            int devuelta = await VenderAsync();
            await VenderAsync();
            await DevolverAsync(devuelta);
            Assert.Equal(devuelta, (await ListarAsync(estado: EstadoVentaFiltro.ConDevoluciones)).Ventas.Single().VENDTO_ID);
            Assert.Equal(2, (await ListarAsync(estado: EstadoVentaFiltro.Completadas)).TotalRegistros);
            Assert.Equal(0m, (await ListarAsync(estado: EstadoVentaFiltro.Anuladas)).Metricas.TotalDevuelto);
        }

        [Fact(DisplayName = "Los comprobantes de venta y de devolución salen con los datos guardados")]
        public async Task Comprobantes()
        {
            int venta = await VenderAsync(medio: "Tarjeta de crédito");
            int id = await DevolverAsync(venta);
            var pie = Assert.Single((await ControladoraVentas.Instancia.GenerarTicketAsync(venta))!.Devoluciones);
            Assert.Equal(new DevolucionTicketDTO(Devolucion.FormatearComprobante(id), Diciembre, 11_000m), pie);

            var t = (await DevolucionesService.Instancia.GenerarTicketAsync(id))!;
            Assert.Equal((Devolucion.FormatearComprobante(id), Venta.FormatearComprobante(venta), Diciembre, "Tarjeta de crédito", Motivo, BaseDePruebas.NombreUsuario),
                (t.Comprobante, t.ComprobanteVenta, t.Fecha, t.MedioPago, t.Motivo, t.Usuario));
            Assert.Equal((10_000m, 1_000m, 11_000m, false), (t.Subtotal, t.Ajuste, t.Total, t.Anulada));
            Assert.Equal(("Rayuela", 1, 10_000m, 10_000m),
                (t.Detalles.Single().Libro, t.Detalles.Single().Cantidad, t.Detalles.Single().PrecioUnitario, t.Detalles.Single().Subtotal));
            Assert.Null(await DevolucionesService.Instancia.GenerarTicketAsync(-1));

            Base.IniciarSesion("RealizarVenta");
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => DevolucionesService.Instancia.GenerarTicketAsync(id));
        }
    }
}
