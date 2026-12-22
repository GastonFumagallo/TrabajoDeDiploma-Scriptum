using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Un cliente con límite de $ 50.000 y libros de $ 10.000. La caja abre con $ 1.000.</summary>
    public abstract class PruebaCuentaCorriente(BaseDePruebas b) : PruebaConBase(b)
    {
        protected static CuentaCorrienteService Servicio => CuentaCorrienteService.Instancia;
        protected int caja, libro, efectivo, credito, transferencia, cuenta, ana;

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

        protected async Task<int> VenderAsync(int cantidad, params PagoSolicitud[] pagos)
        {
            var r = await FacadeVentas.Instancia.RegistrarVentaAsync(new SolicitudVenta
            {
                ClienteId = ana, Pagos = pagos, MontoRecibido = 9_999_999m, Items = new[] { new ItemVentaSolicitud(libro, cantidad) },
            });
            Assert.True(r.Exito, r.Mensaje);
            return r.VentaId;
        }

        protected Task<int> FiarAsync(int cantidad) => VenderAsync(cantidad, new PagoSolicitud(cuenta));

        protected static async Task<decimal> SaldoAsync(int cliente) => (await Servicio.ObtenerEstadoAsync(cliente)).Saldo;

        protected async Task<ResultadoCobro> CobrarAsync(decimal importe, int? medio = null) =>
            await Servicio.RegistrarCobroAsync(new SolicitudCobro(ana, caja, medio ?? efectivo, importe, null, await SaldoAsync(ana)));

        protected Task<ArqueoCajaDTO> ArqueoAsync() => CajaService.Instancia.ObtenerArqueoAsync(caja);

        /// <summary>Devuelve ejemplares de una venta de un solo título.</summary>
        protected async Task<int> DevolverAsync(int venta, int cantidad)
        {
            await using var db = new Libreria();
            int detalle = await db.DetallesVenta.Where(d => d.VEN_ID == venta).Select(d => d.DV_ID).SingleAsync();
            return (await DevolucionesService.Instancia.RegistrarAsync(
                new SolicitudDevolucion(venta, caja, [new(detalle, cantidad, 0)], "No lo quiso", cantidad * 10_000m))).DevolucionId;
        }
    }
}
