using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Cómo entran las devoluciones en el arqueo, cargadas directo en la base. Escenario: fondo 20.000, venta de
    /// 10.000 y devolución de 4.000.
    /// </summary>
    public class ArqueoConDevolucionesTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static readonly CajaService Caja = CajaService.Instancia;

        private static async Task InsertarAsync(int caja, int ventaId, decimal importe, bool anulada = false)
        {
            await using var db = new Libreria();
            var venta = await db.Ventas.Include(v => v.VEN_Detalles).Include(v => v.VEN_Pagos).SingleAsync(v => v.VEN_ID == ventaId);
            db.Devoluciones.Add(new Devolucion
            {
                VEN_ID = ventaId, CAJ_ID = caja, DEV_Fecha = DateTime.Now, DEV_Usuario = "x", DEV_Motivo = "prueba",
                DEV_Subtotal = importe, DEV_Total = importe, DEV_Anulada = anulada,
                DEV_Detalles = { new DetalleDevolucion { DV_ID = venta.VEN_Detalles.Single().DV_ID, DDV_Cantidad = 1, DDV_Importe = importe } },
                DEV_Reintegros = { new ReintegroDevolucion { PAG_ID = venta.VEN_Pagos.Single().PAG_ID, RDV_Monto = importe } },
            });
            await db.SaveChangesAsync();
        }

        private async Task<(int Caja, int Venta)> VentaConDevolucionAsync(string medio = "Efectivo")
        {
            int caja = await Caja.AbrirCajaAsync(20_000m);
            int venta = await Base.VenderAsync(await Base.CrearLibroAsync(10_000m, 5), 1, await Base.MedioAsync(medio));
            await InsertarAsync(caja, venta, 4_000m);
            return (caja, venta);
        }

        [Fact(DisplayName = "El arqueo resta las devoluciones en efectivo y el total vendido no cambia; las anuladas no cuentan")]
        public async Task ElArqueoRestaLasDevolucionesEnEfectivo()
        {
            var (caja, venta) = await VentaConDevolucionAsync();
            await InsertarAsync(caja, venta, 900m, anulada: true);

            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Equal((4_000m, 1, 0m), (arqueo.DevolucionesEfectivo, arqueo.CantidadDevoluciones, arqueo.DevolucionesOtrosMedios));
            Assert.Equal((26_000m, 10_000m), (arqueo.EfectivoEsperado, arqueo.TotalVentas));
        }

        [Fact(DisplayName = "Las devoluciones de otros medios se informan sin tocar el efectivo")]
        public async Task LasDeOtrosMedios_NoTocanElEfectivo()
        {
            var (caja, _) = await VentaConDevolucionAsync("Tarjeta de crédito");
            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Equal((0m, 0, 4_000m, 20_000m),
                (arqueo.DevolucionesEfectivo, arqueo.CantidadDevoluciones, arqueo.DevolucionesOtrosMedios, arqueo.EfectivoEsperado));

            await Caja.CerrarCajaAsync(caja, 20_000m, null);
            Assert.Equal(4_000m, (await Caja.ObtenerDetalleCajaAsync(caja)).DevolucionesOtrosMedios);
        }

        [Fact(DisplayName = "El cierre guarda las devoluciones y el historial las devuelve")]
        public async Task ElCierreGuardaElTotal()
        {
            var (caja, _) = await VentaConDevolucionAsync();
            var cierre = await Caja.CerrarCajaAsync(caja, 26_000m, null);
            Assert.Equal((4_000m, 0m), (cierre.DevolucionesEfectivo, cierre.Diferencia));

            var detalle = await Caja.ObtenerDetalleCajaAsync(caja);
            Assert.Equal((4_000m, 26_000m, 0m), (detalle.Caja.DevolucionesEfectivo, detalle.Caja.EfectivoEsperado, detalle.DevolucionesOtrosMedios));
        }

        [Fact(DisplayName = "Una caja cerrada antes de existir las devoluciones se lee con el total en cero")]
        public async Task CajaVieja_TotalNull_SeLeeComoCero()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            await Caja.CerrarCajaAsync(caja, 1_000m, null);
            await using (var db = new Libreria())
                await db.Cajas.ExecuteUpdateAsync(s => s.SetProperty(c => c.CAJ_DevolucionesEfectivo, (decimal?)null));

            var historial = (await Caja.ObtenerDetalleCajaAsync(caja)).Caja;
            Assert.Equal((0m, 1_000m), (historial.DevolucionesEfectivo, historial.EfectivoEsperado));
        }

        [Fact(DisplayName = "Una devolución puede dejar sin fondos a un egreso")]
        public async Task UnaDevolucionDejaSinFondosAUnEgreso()
        {
            var (caja, _) = await VentaConDevolucionAsync();
            Base.IniciarSesion(MovimientosCajaService.Permiso);
            await Assert.ThrowsAsync<ReglaNegocioException>(() => MovimientosCajaService.Instancia.RegistrarAsync(
                new NuevoMovimientoCaja(caja, ConceptoMovimientoCaja.Retiro, 26_000.01m, null)));
        }
    }
}
