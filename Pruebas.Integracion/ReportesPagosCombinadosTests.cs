using Controladora;
using Modelo;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Listado y reportes con dos ventas (libros de $ 10.000 y costo $ 5.000): una de seis libros pagada con $ 20.000 en
    /// efectivo y $ 44.000 con crédito, y otra de un libro sólo en efectivo.
    /// </summary>
    public class ReportesPagosCombinadosTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private int libro, combinada;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(0m);
            libro = await Base.CrearLibroAsync(10_000m, 10);
            int efectivo = await Base.MedioAsync("Efectivo");
            combinada = await Base.VenderCombinadoAsync(libro, 6, efectivo, 20_000m, await Base.MedioAsync("Tarjeta de crédito"));
            await Base.VenderAsync(libro, 1, efectivo);
        }

        private async Task<int?> MedioAsync(string? nombre) => nombre == null ? null : await Base.MedioAsync(nombre);

        private async Task DevolverAsync(int cantidad)
        {
            var servicio = DevolucionesService.Instancia;
            var datos = await servicio.PrepararAsync(combinada);
            var items = new[] { new ItemDevolucion(datos.Lineas.Single().DetalleId, cantidad, 0) };
            await servicio.RegistrarAsync(new(combinada, datos.CajaId!.Value, items, "Ya lo tenía", servicio.Calcular(datos, items).Total));
        }

        private async Task<ParametrosReporte> PeriodoAsync(string? medio, TipoReporte tipo = TipoReporte.VentasPorPeriodo) => new()
        {
            Tipo = tipo, Desde = DateTime.Today.AddDays(-1), Hasta = DateTime.Today.AddDays(1), Agrupacion = Agrupacion.Mensual,
            MetodoPagoId = await MedioAsync(medio), TopN = 10, ExcluirConsumidorFinal = false,
        };

        private async Task<List<T>> FilasAsync<T>(TipoReporte tipo, string? medio = null) =>
            (await ReporteService.Instancia.GenerarAsync(await PeriodoAsync(medio, tipo))).Filas.Cast<T>().ToList();

        private async Task<PaginaVentas> ListarAsync(string? medio) =>
            await ControladoraVentas.Instancia.BuscarVentasAsync(new FiltroVentas { MetodoPagoId = await MedioAsync(medio) }, 1, null);

        [Theory(DisplayName = "Listado: con filtro, los totales son sólo los de ese medio")]
        [InlineData("Efectivo", 2, 30_000, 10_000)]
        [InlineData("Tarjeta de crédito", 1, 44_000, 22_000)]
        [InlineData("Transferencia", 0, 0, 0)]
        [InlineData(null, 2, 74_000, 32_000)]
        public async Task Listado(string? medio, int ventas, int vendido, int devuelto)
        {
            await DevolverAsync(3);
            var pagina = await ListarAsync(medio);
            Assert.Equal((ventas, ventas, (decimal)vendido, (decimal)devuelto), (pagina.Ventas.Count, pagina.Metricas.CantidadCompletadas,
                pagina.Metricas.TotalVendido, pagina.Metricas.TotalDevuelto));
        }

        [Fact(DisplayName = "El listado muestra los dos medios y el total de la venta aunque se filtre por uno")]
        public async Task Listado_MuestraLosDosMedios()
        {
            var venta = Assert.Single((await ListarAsync("Tarjeta de crédito")).Ventas);
            Assert.Equal(("Efectivo + Tarjeta de crédito", 64_000m), (venta.MetodoPago, venta.TotalVenta));
        }

        [Fact(DisplayName = "Por medio de pago: cada uno suma lo suyo y la venta combinada cuenta una vez en el total")]
        public async Task PorMedioDePago()
        {
            await DevolverAsync(3);
            var reporte = await ReporteService.Instancia.GenerarAsync(await PeriodoAsync(null, TipoReporte.VentasPorMedioPago));
            Assert.Equal(new[] { ("Tarjeta de crédito", 1, 44_000m, 22_000m), ("Efectivo", 2, 30_000m, 10_000m) },
                reporte.Filas.Cast<VentasMedioPagoDTO>().Select(f => (f.MedioPago, f.CantidadVentas, f.Vendido, f.Devuelto)));
            Assert.Equal(2, (await ReporteService.Instancia.ObtenerKpisVentasAsync(await PeriodoAsync(null))).CantidadVentas);
        }

        [Theory(DisplayName = "Por período: importe y costo en la proporción de ese medio, unidades enteras")]
        [InlineData("Efectivo", 2, 30_000, 14_375, 7)]
        [InlineData("Tarjeta de crédito", 1, 44_000, 20_625, 6)]
        [InlineData(null, 2, 74_000, 35_000, 7)]
        public async Task PorPeriodo(string? medio, int ventas, int vendido, int costo, int unidades)
        {
            var esperado = (ventas, (decimal)vendido, (decimal)costo, unidades);
            var kpis = await ReporteService.Instancia.ObtenerKpisVentasAsync(await PeriodoAsync(medio));
            Assert.Equal(esperado, (kpis.CantidadVentas, kpis.Vendido, kpis.CMV, kpis.Unidades));
            var filas = await FilasAsync<ReporteVentasDTO>(TipoReporte.VentasPorPeriodo, medio);
            Assert.Equal(esperado, (filas.Sum(f => f.CantidadVentas), filas.Sum(f => f.Vendido), filas.Sum(f => f.CMV), filas.Sum(f => f.Unidades)));
        }

        [Theory(DisplayName = "Devuelta la combinada completa, no deja importe ni costo con ningún filtro")]
        [InlineData("Efectivo", 10_000, 5_000)]
        [InlineData("Tarjeta de crédito", 0, 0)]
        [InlineData(null, 10_000, 5_000)]
        public async Task DevueltaCompleta(string? medio, int facturado, int costo)
        {
            await DevolverAsync(6);
            var kpis = await ReporteService.Instancia.ObtenerKpisVentasAsync(await PeriodoAsync(medio));
            Assert.Equal(((decimal)facturado, (decimal)costo), (kpis.TotalFacturado, kpis.CMV));
        }

        [Theory(DisplayName = "Mejores clientes: el total es lo pagado con ese medio")]
        [InlineData("Efectivo", 2, 30_000)]
        [InlineData("Tarjeta de crédito", 1, 44_000)]
        [InlineData(null, 2, 74_000)]
        public async Task MejoresClientes(string? medio, int compras, int total)
        {
            var cliente = Assert.Single(await FilasAsync<ClienteRankingDTO>(TipoReporte.MejoresClientes, medio));
            Assert.Equal((compras, (decimal)total, 1m), (cliente.Compras, cliente.Total, cliente.Participacion));
        }

        [Fact(DisplayName = "El ranking de productos cuenta la venta entera: un libro no se divide")]
        public async Task RankingDeProductos_VentaEntera()
        {
            var libros = Assert.Single(await FilasAsync<ReporteProductoRankingDTO>(TipoReporte.RankingProductos, "Tarjeta de crédito"));
            Assert.Equal((6, 60_000m), (libros.Unidades, libros.Recaudado));
        }

        [Fact(DisplayName = "El ticket lleva un importe por medio, en el orden de carga")]
        public async Task Ticket()
        {
            var ticket = (await ControladoraVentas.Instancia.GenerarTicketAsync(combinada))!;
            Assert.Equal("Efectivo + Tarjeta de crédito", ticket.MetodoPago);
            Assert.Equal(new[] { new ImporteMedioDTO("Efectivo", 20_000m), new("Tarjeta de crédito", 44_000m) }, ticket.Pagos);
        }

        [Fact(DisplayName = "Lo recibido en el ticket es sólo el efectivo: la tarjeta no da vuelto")]
        public async Task Ticket_RecibidoSoloEnEfectivo()
        {
            int venta = await Base.VenderCombinadoAsync(libro, 3, await Base.MedioAsync("Efectivo"), 20_000m,
                await Base.MedioAsync("Tarjeta de crédito"), recibido: 50_000m);
            var ticket = (await ControladoraVentas.Instancia.GenerarTicketAsync(venta))!;
            Assert.Equal((31_000m, 50_000m, 30_000m), (ticket.Total, ticket.Recibido, ticket.Vuelto));
        }
    }
}
