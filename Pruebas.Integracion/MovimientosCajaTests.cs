using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Cómo entran los ingresos y egresos en el arqueo, con los movimientos cargados directo en la base.</summary>
    public class ArqueoConMovimientosTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static readonly CajaService Caja = CajaService.Instancia;

        private static async Task InsertarAsync(int caja, ConceptoMovimientoCaja concepto, decimal importe, bool anulado = false)
        {
            await using var db = new Libreria();
            db.MovimientosCaja.Add(new MovimientoCaja
            {
                CAJ_ID = caja, MCJ_Fecha = DateTime.Now, MCJ_Tipo = ConceptosCaja.Tipo(concepto), MCJ_Concepto = concepto,
                MCJ_Importe = importe, MCJ_Usuario = "x", MCJ_Anulado = anulado,
            });
            await db.SaveChangesAsync();
        }

        /// <summary>Fondo 20.000, venta 10.000, ingreso 5.000 y egreso 3.000.</summary>
        private async Task<int> CajaConMovimientosAsync()
        {
            int caja = await Caja.AbrirCajaAsync(20_000m);
            await Base.VenderAsync(await Base.CrearLibroAsync(10_000m, 5), 1, await Base.MedioAsync("Efectivo"));
            await InsertarAsync(caja, ConceptoMovimientoCaja.Aporte, 5_000m);
            await InsertarAsync(caja, ConceptoMovimientoCaja.Gasto, 3_000m);
            return caja;
        }

        [Fact(DisplayName = "El arqueo suma los ingresos y resta los egresos; los anulados no cuentan")]
        public async Task ElArqueoSumaIngresosYRestaEgresos()
        {
            int caja = await CajaConMovimientosAsync();
            await InsertarAsync(caja, ConceptoMovimientoCaja.Aporte, 700m, anulado: true);
            await InsertarAsync(caja, ConceptoMovimientoCaja.Retiro, 900m, anulado: true);

            var arqueo = await Caja.ObtenerArqueoAsync(caja);
            Assert.Equal((5_000m, 3_000m, 32_000m, 10_000m),
                (arqueo.IngresosEfectivo, arqueo.EgresosEfectivo, arqueo.EfectivoEsperado, arqueo.TotalVentas));
        }

        [Fact(DisplayName = "El cierre guarda los totales y el historial los devuelve")]
        public async Task ElCierreGuardaLosTotales()
        {
            int caja = await CajaConMovimientosAsync();
            var cierre = await Caja.CerrarCajaAsync(caja, 32_000m, null);
            Assert.Equal((5_000m, 3_000m, 0m), (cierre.IngresosEfectivo, cierre.EgresosEfectivo, cierre.Diferencia));

            var historial = (await Caja.ObtenerDetalleCajaAsync(caja)).Caja;
            Assert.Equal((5_000m, 3_000m, 32_000m), (historial.IngresosEfectivo, historial.EgresosEfectivo, historial.EfectivoEsperado));
        }

        [Fact(DisplayName = "Una caja cerrada antes de existir los movimientos se lee con totales en cero")]
        public async Task CajaVieja_TotalesNull_SeLeenComoCero()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            await Caja.CerrarCajaAsync(caja, 1_000m, null);
            await using (var db = new Libreria())
                await db.Cajas.ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.CAJ_IngresosEfectivo, (decimal?)null).SetProperty(c => c.CAJ_EgresosEfectivo, (decimal?)null));

            var historial = (await Caja.ObtenerDetalleCajaAsync(caja)).Caja;
            Assert.Equal((0m, 0m, 1_000m), (historial.IngresosEfectivo, historial.EgresosEfectivo, historial.EfectivoEsperado));
        }

        [Fact(DisplayName = "Un egreso puede dejar sin fondos al reintegro de una venta")]
        public async Task UnEgresoDejaSinFondosAUnReintegro()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await Base.VenderAsync(await Base.CrearLibroAsync(10_000m, 5), 1, await Base.MedioAsync("Efectivo"));
            await InsertarAsync(caja, ConceptoMovimientoCaja.Retiro, 1m);

            var resultado = await FacadeVentas.Instancia.AnularVentaAsync(venta, "Devolución");
            Assert.False(resultado.Exito);
            Assert.Contains("efectivo suficiente", resultado.Mensaje);
        }
    }
}
