using Controladora;
using Modelo;
using Xunit;

namespace Pruebas
{
    /// <summary>Importes de una venta que se paga con dos medios (<see cref="CalculadoraVenta"/>).</summary>
    public class PagosCombinadosTests
    {
        private static MetodoPago Medio(int id, TipoMedioPago tipo, decimal ajuste) =>
            new() { MP_ID = id, MP_Nombre = tipo.ToString(), MP_Estado = true, MP_Tipo = tipo, MP_PorcentajeAjuste = ajuste };

        private static readonly MetodoPago Efectivo = Medio(1, TipoMedioPago.Efectivo, 0m);
        private static readonly MetodoPago Debito = Medio(2, TipoMedioPago.Debito, -5m);
        private static readonly MetodoPago Credito = Medio(3, TipoMedioPago.Credito, 10m);

        private static CalculoVenta Calcular(decimal subtotal, MetodoPago primero, decimal importe, MetodoPago resto,
            decimal? recibido = null, decimal descuento = 0m) =>
            CalculadoraVenta.Calcular(subtotal, descuento, [new(primero, importe), new(resto)], recibido, 0m);

        [Fact(DisplayName = "$ 20.000 en efectivo y el resto con crédito: el recargo es sólo sobre el resto")]
        public void EfectivoYCredito()
        {
            var c = Calcular(60_000m, Efectivo, 20_000m, Credito, recibido: 25_000m);
            Assert.Null(c.ErrorPagos);
            Assert.Equal(new[] { 20_000m, 44_000m }, c.Pagos.Select(p => p.Importe));
            Assert.Equal(new[] { 25_000m, 44_000m }, c.Pagos.Select(p => p.Recibido));
            Assert.Equal(new[] { 0m, 4_000m }, c.Pagos.Select(p => p.Ajuste));
            Assert.Equal((64_000m, 4_000m, 69_000m, 5_000m, false),
                (c.Total, c.AjusteMedioPago, c.Recibido, c.Vuelto, c.PagoInsuficiente));
        }

        [Fact(DisplayName = "$ 19.000 con débito cubren $ 20.000 de la compra")]
        public void DebitoYEfectivo()
        {
            var c = Calcular(60_000m, Debito, 19_000m, Efectivo, recibido: 40_000m);
            Assert.Equal((20_000m, 40_000m), (c.Pagos[0].Cubre, c.Pagos[1].Importe));
            Assert.Equal((59_000m, -1_000m, 0m), (c.Total, c.AjusteMedioPago, c.Vuelto));
        }

        [Fact(DisplayName = "El descuento manual se aplica antes de repartir")]
        public void DescuentoManualPrimero() =>
            Assert.Equal(58_000m, Calcular(60_000m, Efectivo, 14_000m, Credito, descuento: 10m).Total);

        [Fact(DisplayName = "El importe cargado no cambia aunque los centavos no den justo")]
        public void ElPrimerImporteNoCambia()
        {
            var c = Calcular(100m, Medio(4, TipoMedioPago.Otro, 7m), 33.33m, Efectivo);
            Assert.Equal((31.15m, 33.33m, 68.85m, 102.18m), (c.Pagos[0].Cubre, c.Pagos[0].Importe, c.Pagos[1].Importe, c.Total));
        }

        [Fact(DisplayName = "Ajustes extremos sobre centavos")]
        public void AjustesExtremos()
        {
            var c = Calcular(0.03m, Medio(4, TipoMedioPago.Otro, -50m), 0.01m, Medio(5, TipoMedioPago.Otro, 50m));
            Assert.Equal(new[] { 0.02m, 0.01m }, c.Pagos.Select(p => p.Cubre));
            Assert.Equal(new[] { 0.01m, 0.02m }, c.Pagos.Select(p => p.Importe));
        }

        [Theory(DisplayName = "El primer importe tiene que cubrir algo, pero no todo")]
        [InlineData(0)]
        [InlineData(60_000)]
        [InlineData(70_000)]
        public void PrimerImporteFueraDeRango(int importe)
        {
            var c = Calcular(60_000m, Efectivo, importe, Credito);
            Assert.Equal($"El importe con Efectivo tiene que ser mayor a $0 y menor a ${60_000m:N2}.", c.ErrorPagos);
            Assert.All(c.Pagos, p => Assert.True(p.Importe >= 0));
        }

        [Fact(DisplayName = "Lo recibido tiene que alcanzar para la parte en efectivo")]
        public void RecibidoInsuficiente() =>
            Assert.True(Calcular(60_000m, Efectivo, 20_000m, Credito, recibido: 19_999.99m).PagoInsuficiente);

        [Fact(DisplayName = "Dos medios de tipo efectivo: lo recibido se compara con la suma")]
        public void DosEfectivos()
        {
            var dolares = Medio(6, TipoMedioPago.Efectivo, 0m);
            Assert.True(Calcular(60_000m, Efectivo, 20_000m, dolares, recibido: 59_999m).PagoInsuficiente);
            var c = Calcular(60_000m, Efectivo, 20_000m, dolares, recibido: 61_000m);
            Assert.Equal((false, 1_000m), (c.PagoInsuficiente, c.Vuelto));
        }

        [Theory(DisplayName = "Con un solo pago da lo mismo que siempre")]
        [InlineData(TipoMedioPago.Efectivo, -10, 9_000)]
        [InlineData(TipoMedioPago.Debito, -5, 9_500)]
        [InlineData(TipoMedioPago.Credito, 10, 11_000)]
        [InlineData(TipoMedioPago.Otro, 50, 15_000)]
        public void UnSoloPago_IgualQueAntes(TipoMedioPago tipo, int ajuste, int total)
        {
            var medio = Medio(9, tipo, ajuste);
            var c = CalculadoraVenta.Calcular(10_000m, 0m, [new(medio)], 20_000m, 0.21m);
            var antes = CalculadoraVenta.Calcular(10_000m, 0m, medio, 20_000m, 0.21m);
            Assert.Equal(total, Assert.Single(c.Pagos).Importe);
            Assert.Equal((antes.Total, antes.AjusteMedioPago, antes.IVA, antes.Recibido, antes.Vuelto),
                (c.Total, c.AjusteMedioPago, c.IVA, c.Recibido, c.Vuelto));
            Assert.Null(c.ErrorPagos);
        }
    }
}
