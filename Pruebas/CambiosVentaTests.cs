using Controladora;
using Modelo;
using System.Globalization;
using Xunit;

namespace Pruebas
{
    /// <summary>Qué cambió desde que se armó el carrito, tal como se le muestra al cajero.</summary>
    public class CambiosVentaTests
    {
        public CambiosVentaTests() => CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-AR");

        private static readonly PrecioCarrito Rayuela = new(1, "Rayuela", 18_000m);

        private static LibroCatalogoDTO Libro(int id, decimal precio) => new() { Id = id, Titulo = "Rayuela", Precio = precio };

        private static MetodoPago Credito(decimal ajuste) =>
            new() { MP_ID = 3, MP_Nombre = "Tarjeta de crédito", MP_Tipo = TipoMedioPago.Credito, MP_PorcentajeAjuste = ajuste, MP_Estado = true };

        [Fact(DisplayName = "Precio distinto: muestra el anterior y el nuevo")]
        public void PrecioDistinto() =>
            Assert.Equal(["Rayuela: $18.000,00 → $19.500,00"], CambiosVenta.DeLibros([Rayuela], [Libro(1, 19_500m)]));

        [Fact(DisplayName = "Sin cambios no informa nada")]
        public void SinCambios()
        {
            Assert.Empty(CambiosVenta.DeLibros([Rayuela], [Libro(1, 18_000m), Libro(2, 5m)]));
            Assert.Null(CambiosVenta.DelMedio(Credito(10m), [Credito(10m)]));
        }

        [Fact(DisplayName = "Libro dado de baja")]
        public void LibroDadoDeBaja() =>
            Assert.Equal(["Rayuela: ya no está disponible"], CambiosVenta.DeLibros([Rayuela], [Libro(2, 18_000m)]));

        [Fact(DisplayName = "Cambio del porcentaje del medio")]
        public void CambioDePorcentaje() =>
            Assert.Equal("Tarjeta de crédito: +10,00 % → +12,00 %", CambiosVenta.DelMedio(Credito(10m), [Credito(12m)]));

        [Fact(DisplayName = "Medio desactivado")]
        public void MedioDesactivado() =>
            Assert.Equal("Tarjeta de crédito: ya no está disponible", CambiosVenta.DelMedio(Credito(10m), []));
    }
}
