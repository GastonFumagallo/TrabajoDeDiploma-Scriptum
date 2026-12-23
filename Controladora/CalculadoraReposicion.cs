using Modelo;

namespace Controladora
{
    /// <summary>Resultado del cálculo: los valores sugeridos, o el motivo por el que no se sugiere nada.</summary>
    public sealed record ResultadoReposicion(ParametrosStock? Sugerido, string? Motivo);

    /// <summary>
    /// Propone mínimo, punto de reposición y óptimo con lo que se vende por día y lo que tarda el proveedor. No usa la base.
    /// Las cuentas son con enteros: con decimales, una división exacta podría redondear una unidad de más.
    /// </summary>
    public static class CalculadoraReposicion
    {
        public const int MinimoVendidas = 3, MinimoDias = 30;

        public const string SinVentas = "Sin ventas en el período.";
        public const string PocasVentas = "Menos de 3 unidades vendidas.";
        public const string LibroNuevo = "Menos de 30 días en el catálogo.";
        public const string SinProveedor = "Sin proveedor activo.";
        public const string SinPlazo = "Proveedor sin plazo de entrega.";

        /// <param name="vendidas">Unidades vendidas menos las devueltas.</param>
        /// <param name="diasContados">Días en los que se vendieron: el período, o menos si el libro es más nuevo.</param>
        /// <param name="plazoEntrega">Días que tarda el proveedor habitual; null si no lo tiene cargado.</param>
        public static ResultadoReposicion Calcular(int vendidas, int diasContados, bool conProveedor, int? plazoEntrega, CriterioReposicion criterio)
        {
            string? motivo = diasContados < MinimoDias ? LibroNuevo
                : vendidas <= 0 ? SinVentas
                : vendidas < MinimoVendidas ? PocasVentas
                : !conProveedor ? SinProveedor
                : plazoEntrega == null ? SinPlazo
                : null;
            if (motivo != null) return new(null, motivo);

            int VentaEn(int dias) => checked((int)(((long)vendidas * dias + diasContados - 1) / diasContados));
            int punto = VentaEn(plazoEntrega!.Value + criterio.MargenDias);
            return new(new(VentaEn(criterio.MargenDias), punto, punto + VentaEn(criterio.CoberturaDias)), null);
        }
    }
}
