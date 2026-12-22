using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Cobros de un cliente con límite de $ 50.000 y libros de $ 10.000. La caja abre con $ 1.000.</summary>
    public class CobrosCuentaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static CuentaCorrienteService Servicio => CuentaCorrienteService.Instancia;
        private int caja, libro, efectivo, credito, transferencia, cuenta, ana;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(1_000m);
            caja = (await CajaService.Instancia.ObtenerCajaActivaAsync())!.Id;
            libro = await Base.CrearLibroAsync(10_000m, 20);
            efectivo = await Base.MedioAsync("Efectivo");
            credito = await Base.MedioAsync("Tarjeta de crédito");
            transferencia = await Base.MedioAsync("Transferencia");
            cuenta = await Base.HabilitarCuentaCorrienteAsync();
            ana = await Base.CrearClienteAsync(50_000m);
        }

        private async Task<int> VenderAsync(int cantidad, params PagoSolicitud[] pagos)
        {
            var r = await FacadeVentas.Instancia.RegistrarVentaAsync(new SolicitudVenta
            {
                ClienteId = ana, Pagos = pagos, MontoRecibido = 9_999_999m, Items = new[] { new ItemVentaSolicitud(libro, cantidad) },
            });
            Assert.True(r.Exito, r.Mensaje);
            return r.VentaId;
        }

        private Task<int> FiarAsync(int cantidad) => VenderAsync(cantidad, new PagoSolicitud(cuenta));

        private static async Task<decimal> SaldoAsync(int cliente) => (await Servicio.ObtenerEstadoAsync(cliente)).Saldo;

        private async Task<ResultadoCobro> CobrarAsync(decimal importe, int? medio = null) =>
            await Servicio.RegistrarCobroAsync(new SolicitudCobro(ana, caja, medio ?? efectivo, importe, null, await SaldoAsync(ana)));

        private Task<ArqueoCajaDTO> ArqueoAsync() => CajaService.Instancia.ObtenerArqueoAsync(caja);

        [Fact(DisplayName = "El ejemplo del diseño: compra, compra dividida, cobro y devolución")]
        public async Task EjemploDelDiseno()
        {
            int primera = await FiarAsync(3);
            Assert.Equal(30_000m, await SaldoAsync(ana));
            int segunda = await VenderAsync(3, new(efectivo, 10_000m), new(cuenta));
            Assert.Equal(50_000m, await SaldoAsync(ana));
            var cobro = await CobrarAsync(25_000m);
            Assert.Equal((25_000m, 25_000m), (cobro.Importe, cobro.SaldoPosterior));

            await using var db = new Libreria();
            int detalle = await db.DetallesVenta.Where(d => d.VEN_ID == primera).Select(d => d.DV_ID).SingleAsync();
            await DevolucionesService.Instancia.RegistrarAsync(new SolicitudDevolucion(primera, caja, [new(detalle, 1, 0)], "No lo quiso", 10_000m));
            Assert.Equal(15_000m, await SaldoAsync(ana));

            var resumen = await Servicio.ObtenerResumenAsync(ana);
            Assert.Equal((15_000m, 35_000m), (resumen.Estado.Saldo, resumen.Estado.Disponible));
            Assert.Equal(new[]
            {
                (TipoRenglon.Compra, Venta.FormatearComprobante(primera), "Compra", 30_000m, 0m, 30_000m),
                (TipoRenglon.Compra, Venta.FormatearComprobante(segunda), "Compra (parte)", 20_000m, 0m, 50_000m),
                (TipoRenglon.Cobro, CobroCuenta.FormatearComprobante(cobro.CobroId), "Cobro, Efectivo", 0m, 25_000m, 25_000m),
                (TipoRenglon.Devolucion, resumen.Renglones[3].Comprobante, "Devolución", 0m, 10_000m, 15_000m),
            }, resumen.Renglones.Select(r => (r.Tipo, r.Comprobante, r.Detalle, r.Debe, r.Pago, r.Saldo)));
            Assert.StartsWith("DV-", resumen.Renglones[3].Comprobante);
        }

        [Fact(DisplayName = "Se cobra hasta el total de la deuda, y ni un centavo más")]
        public async Task Cobrar_HastaLaDeuda()
        {
            await FiarAsync(1);
            await Assert.ThrowsAsync<ValidacionException>(() => CobrarAsync(0m));
            await Assert.ThrowsAsync<ValidacionException>(() => CobrarAsync(10.005m));
            var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => CobrarAsync(10_000.01m));
            Assert.Equal($"Ana Pérez debe {10_000m:C2}: no se puede cobrar más que eso.", ex.Message);

            Assert.Equal(0m, (await CobrarAsync(10_000m)).SaldoPosterior);
            ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => CobrarAsync(1m));
            Assert.Equal("Ana Pérez no debe nada.", ex.Message);
        }

        [Fact(DisplayName = "Hace falta la caja abierta, el permiso y un medio activo que no sea cuenta corriente")]
        public async Task Cobrar_LoQueNoCorresponde_SeRechaza()
        {
            await FiarAsync(1);
            await Assert.ThrowsAsync<ReglaNegocioException>(() => CobrarAsync(1_000m, cuenta));
            await using (var db = new Libreria())
                await db.MetodosPago.Where(m => m.MP_ID == transferencia).ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_Estado, false));
            await Assert.ThrowsAsync<ReglaNegocioException>(() => CobrarAsync(1_000m, transferencia));

            Base.IniciarSesion(PermisosVenta.Where(p => p != CuentaCorrienteService.PermisoCobrar).ToArray());
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => CobrarAsync(1_000m));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.ObtenerResumenAsync(ana));
            Base.IniciarSesion(PermisosVenta);

            await CajaService.Instancia.CerrarCajaAsync(caja, 1_000m, null);
            await Assert.ThrowsAsync<ReglaNegocioException>(() => CobrarAsync(1_000m));
            Assert.Equal(10_000m, await SaldoAsync(ana));
        }

        [Fact(DisplayName = "Pagar con un medio con recargo baja la deuda por lo que se pagó, sin recargo")]
        public async Task CobrarConCredito_SinRecargo()
        {
            await FiarAsync(2);
            Assert.Equal(10_000m, (await CobrarAsync(10_000m, credito)).SaldoPosterior);
        }

        [Fact(DisplayName = "Dos puestos cobran el total a la vez: uno solo lo registra")]
        public async Task DosCobrosALaVez_SeRegistraUno()
        {
            await FiarAsync(1);
            var solicitud = new SolicitudCobro(ana, caja, efectivo, 10_000m, null, 10_000m);
            var errores = await Task.WhenAll(
                Record.ExceptionAsync(() => Servicio.RegistrarCobroAsync(solicitud)),
                Record.ExceptionAsync(() => Servicio.RegistrarCobroAsync(solicitud)));
            var error = Assert.IsType<ReglaNegocioException>(Assert.Single(errores, e => e != null));
            Assert.Equal($"El saldo cambió: ahora es {0m:C2}. Revisalo antes de cobrar.", error.Message);
            Assert.Equal(0m, await SaldoAsync(ana));
        }

        [Fact(DisplayName = "A un cliente dado de baja se le puede cobrar")]
        public async Task ClienteInactivo_SeLeCobra()
        {
            await FiarAsync(1);
            await using var db = new Libreria();
            await db.Clientes.Where(c => c.CLI_ID == ana).ExecuteUpdateAsync(s => s.SetProperty(c => c.CLI_Activo, false));
            Assert.Equal(0m, (await CobrarAsync(10_000m)).SaldoPosterior);
        }

        [Fact(DisplayName = "Anular un cobro vuelve a subir la deuda y lo deja a la vista con su motivo")]
        public async Task Anular_VuelveASubirLaDeuda()
        {
            await FiarAsync(1);
            int cobro = (await CobrarAsync(4_000m)).CobroId;
            Assert.True((await Servicio.ObtenerResumenAsync(ana)).Renglones[1].PuedeAnular);
            await Assert.ThrowsAsync<ValidacionException>(() => Servicio.AnularCobroAsync(cobro, " "));

            await Servicio.AnularCobroAsync(cobro, "Error de carga");
            Assert.Equal(10_000m, await SaldoAsync(ana));
            var renglon = (await Servicio.ObtenerResumenAsync(ana)).Renglones[1];
            Assert.Equal((true, "Error de carga", false, 4_000m, 10_000m),
                (renglon.Anulado, renglon.MotivoAnulacion, renglon.PuedeAnular, renglon.Pago, renglon.Saldo));
            Assert.Equal(1_000m, (await ArqueoAsync()).EfectivoEsperado);
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.AnularCobroAsync(cobro, "Error de carga"));
        }

        [Fact(DisplayName = "No se anula un cobro en efectivo que ya salió de la caja, ni el de una caja cerrada")]
        public async Task Anular_SinEfectivoOConCajaCerrada_SeRechaza()
        {
            await FiarAsync(1);
            int cobro = (await CobrarAsync(4_000m)).CobroId, transferido = (await CobrarAsync(1_000m, transferencia)).CobroId;
            Base.IniciarSesion([.. PermisosVenta, MovimientosCajaService.Permiso]);
            await MovimientosCajaService.Instancia.RegistrarAsync(new(caja, ConceptoMovimientoCaja.Retiro, 1_000.01m, null));
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.AnularCobroAsync(cobro, "Error de carga"));
            await Servicio.AnularCobroAsync(transferido, "Error de carga");   // no mueve efectivo

            await CajaService.Instancia.CerrarCajaAsync(caja, 3_999.99m, null);
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.AnularCobroAsync(cobro, "Error de carga"));
            Assert.False((await Servicio.ObtenerResumenAsync(ana)).Renglones[1].PuedeAnular);
            Assert.Equal(6_000m, await SaldoAsync(ana));
        }

        [Fact(DisplayName = "Caja: lo fiado no es efectivo y los cobros van aparte de las ventas")]
        public async Task Arqueo_CobrosAparteDeLasVentas()
        {
            await FiarAsync(3);
            Assert.Equal(1_000m, (await ArqueoAsync()).EfectivoEsperado);
            await CobrarAsync(10_000m);
            await CobrarAsync(5_000m, transferencia);

            var arqueo = await ArqueoAsync();
            Assert.Equal((11_000m, 1, 30_000m), (arqueo.EfectivoEsperado, arqueo.CantidadVentas, arqueo.TotalVentas));
            Assert.Equal((10_000m, 5_000m, 2), (arqueo.CobrosEfectivo, arqueo.CobrosOtrosMedios, arqueo.CantidadCobros));
            Assert.Equal((30_000m, false), (arqueo.TotalesPorMedio.Single().Total, arqueo.TotalesPorMedio.Single().EsEfectivo));

            var cierre = await CajaService.Instancia.CerrarCajaAsync(caja, 11_000m, null);
            Assert.Equal((0m, 10_000m, 5_000m), (cierre.Diferencia, cierre.CobrosEfectivo, cierre.CobrosOtrosMedios));
            await using var db = new Libreria();
            await db.CobrosCuenta.ExecuteDeleteAsync();   // el historial lee lo guardado, no recalcula
            var historial = (await CajaService.Instancia.ObtenerDetalleCajaAsync(caja)).Caja;
            Assert.Equal((10_000m, 5_000m, 11_000m), (historial.CobrosEfectivo, historial.CobrosOtrosMedios, historial.EfectivoEsperado));
        }
    }
}
