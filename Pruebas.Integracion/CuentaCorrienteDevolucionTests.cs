using Controladora;
using Controladora.Abm;
using Modelo;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Devolver o anular una venta fiada baja la deuda: no sale dinero de la caja.</summary>
    public class CuentaCorrienteDevolucionTests(BaseDePruebas b) : PruebaCuentaCorriente(b)
    {
        [Fact(DisplayName = "Devolver la mitad de una venta combinada: su parte sale de la caja y el resto baja la deuda")]
        public async Task DevolverCombinada_CadaParteLoSuyo()
        {
            int venta = await VenderAsync(6, new(efectivo, 20_000m), new(cuenta));
            await DevolverAsync(venta, 3);
            Assert.Equal(20_000m, await SaldoAsync(ana));
            var arqueo = await ArqueoAsync();
            Assert.Equal((11_000m, 10_000m, 0m), (arqueo.EfectivoEsperado, arqueo.DevolucionesEfectivo, arqueo.DevolucionesOtrosMedios));

            var datos = await DevolucionesService.Instancia.PrepararAsync(venta);
            Assert.Equal(new[] { (true, false), (false, true) }, datos.Pagos.Select(p => (p.EsEfectivo, p.EsCuentaCorriente)));
            Assert.Equal(new[] { (true, false), (false, true) },
                DevolucionesService.Instancia.Repartir(datos, 30_000m).Select(r => (r.EsEfectivo, r.EsCuentaCorriente)));
        }

        [Fact(DisplayName = "Devolver algo ya pagado deja saldo a favor, que se usa en la próxima compra aunque el límite sea cero")]
        public async Task DevolverLoPagado_DejaSaldoAFavor()
        {
            Base.IniciarSesion([.. PermisosVenta, "EliminarCliente"]);
            int venta = await FiarAsync(2);
            await CobrarAsync(20_000m);
            decimal antes = (await ArqueoAsync()).EfectivoEsperado;
            await DevolverAsync(venta, 2);
            Assert.Equal((-20_000m, antes), (await SaldoAsync(ana), (await ArqueoAsync()).EfectivoEsperado));

            var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => ClienteService.Instancia.CambiarEstadoAsync(ana, false));
            Assert.Equal($"No se puede dar de baja: tiene {20_000m:C2} a favor en su cuenta corriente.", ex.Message);

            await using (var db = new Modelo.Contexto.Libreria())
            {
                db.Clientes.Single(c => c.CLI_ID == ana).CLI_LimiteCredito = 0m;
                await db.SaveChangesAsync();
            }
            await FiarAsync(2);
            Assert.Equal(0m, await SaldoAsync(ana));
            var rechazo = (await Servicio.ObtenerEstadoAsync(ana)).MotivoRechazo(10_000m);
            Assert.Equal("Ana Pérez no tiene cuenta corriente.", rechazo);
        }

        [Fact(DisplayName = "Anular una venta fiada la descuenta de la cuenta; si ya se cobró, queda a favor")]
        public async Task AnularFiada_SeDescuentaDeLaCuenta()
        {
            int venta = await VenderAsync(3, new(efectivo, 10_000m), new(cuenta));
            await CobrarAsync(5_000m);

            var previa = await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(venta);
            Assert.Equal((20_000m, 0m, ""), (previa.ACuentaCorriente, previa.PorOtrosMedios, previa.OtrosMedios));
            var r = await FacadeVentas.Instancia.AnularVentaAsync(venta, "Error de carga");
            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal((20_000m, 0m), (r.ACuentaCorriente, r.PorOtrosMedios));

            Assert.Equal(-5_000m, await SaldoAsync(ana));
            Assert.Equal(6_000m, (await ArqueoAsync()).EfectivoEsperado);
            Assert.Equal(-5_000m, (await Servicio.ObtenerResumenAsync(ana)).Estado.Saldo);
        }

        [Fact(DisplayName = "Anular la devolución vuelve a subir la deuda aunque pase el límite")]
        public async Task AnularDevolucion_PuedePasarElLimite()
        {
            int venta = await FiarAsync(5);
            int devolucion = await DevolverAsync(venta, 2);
            await FiarAsync(2);
            await DevolucionesService.Instancia.AnularAsync(devolucion, "Error de carga");
            Assert.Equal(70_000m, await SaldoAsync(ana));
        }

        [Fact(DisplayName = "El historial de caja no cuenta como devuelto por otros medios lo que fue a la cuenta")]
        public async Task Historial_NoCuentaLoDeLaCuenta()
        {
            await DevolverAsync(await FiarAsync(2), 1);
            await CajaService.Instancia.CerrarCajaAsync(caja, 1_000m, null);
            Assert.Equal(0m, (await CajaService.Instancia.ObtenerDetalleCajaAsync(caja)).DevolucionesOtrosMedios);
        }

        [Fact(DisplayName = "El recibo guarda lo que quedó debiendo ese día, aunque después cambie")]
        public async Task Recibo_ConservaElSaldoDelDia()
        {
            await FiarAsync(3);
            int cobro = (await CobrarAsync(10_000m)).CobroId;
            await CobrarAsync(5_000m);
            await Servicio.AnularCobroAsync(cobro, "Error de carga");

            var recibo = (await Servicio.GenerarReciboAsync(cobro))!;
            Assert.Equal((CobroCuenta.FormatearComprobante(cobro), "Ana Pérez", "Efectivo", 10_000m, 20_000m, BaseDePruebas.NombreUsuario),
                (recibo.Comprobante, recibo.Cliente, recibo.MedioPago, recibo.Importe, recibo.SaldoPosterior, recibo.Usuario));
            Assert.Equal((true, "Error de carga"), (recibo.Anulado, recibo.MotivoAnulacion));
            Assert.Null(await Servicio.GenerarReciboAsync(-1));
        }
    }
}
