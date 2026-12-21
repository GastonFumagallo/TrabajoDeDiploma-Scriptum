using Modelo;

namespace Controladora
{
    /// <summary>Precio con el que un libro entró al carrito.</summary>
    public sealed record PrecioCarrito(int LibroId, string Titulo, decimal Precio);

    /// <summary>
    /// Qué cambió en la base desde que se armó el carrito, en texto para el cajero. Se usa cuando la venta se rechaza
    /// porque el total ya no coincide.
    /// </summary>
    public static class CambiosVenta
    {
        private const string NoDisponible = "ya no está disponible";

        public static IReadOnlyList<string> DeLibros(IEnumerable<PrecioCarrito> carrito, IEnumerable<LibroCatalogoDTO> catalogo)
        {
            var precios = catalogo.ToDictionary(l => l.Id, l => l.Precio);
            var cambios = new List<string>();
            foreach (var linea in carrito)
            {
                if (!precios.TryGetValue(linea.LibroId, out var actual))
                    cambios.Add($"{linea.Titulo}: {NoDisponible}");
                else if (actual != linea.Precio)
                    cambios.Add($"{linea.Titulo}: ${linea.Precio:N2} → ${actual:N2}");
            }
            return cambios;
        }

        /// <summary>El cambio del medio de pago elegido, o null si sigue igual.</summary>
        public static string? DelMedio(MetodoPago antes, IEnumerable<MetodoPago> activos)
        {
            var actual = activos.FirstOrDefault(m => m.MP_ID == antes.MP_ID);
            if (actual == null)
                return $"{antes.MP_Nombre}: {NoDisponible}";
            return actual.MP_PorcentajeAjuste == antes.MP_PorcentajeAjuste
                ? null
                : $"{antes.MP_Nombre}: {Porcentaje(antes.MP_PorcentajeAjuste)} → {Porcentaje(actual.MP_PorcentajeAjuste)}";
        }

        private static string Porcentaje(decimal valor) => valor.ToString("+0.00;-0.00;0.00") + " %";
    }
}
