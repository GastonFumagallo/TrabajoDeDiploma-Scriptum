using System;
using System.Collections.Generic;
using System.Linq;

namespace Modelo
{
    /// <summary>Cuánto tarda de verdad un proveedor, según sus últimas órdenes recibidas.</summary>
    /// <param name="Dias">El valor del medio: un atraso excepcional no lo mueve.</param>
    /// <param name="Menor">Lo que tardó la orden más rápida.</param>
    /// <param name="Mayor">Lo que tardó la más lenta.</param>
    /// <param name="Ordenes">Cuántas órdenes se miraron.</param>
    public sealed record PlazoReal(int Dias, int Menor, int Mayor, int Ordenes)
    {
        public const int MinimoOrdenes = 3, MaximoOrdenes = 10;

        /// <param name="dias">Lo que tardó cada orden, la última recibida primero.</param>
        /// <returns>null si son pocas para saberlo.</returns>
        public static PlazoReal? Medir(IEnumerable<int> dias)
        {
            // El mismo día cuenta 1: es el menor plazo que se puede cargar en la ficha.
            var orden = dias.Take(MaximoOrdenes).Select(d => Math.Clamp(d, 1, Proveedor.MaximoPlazoEntrega)).Order().ToArray();
            int n = orden.Length;
            return n < MinimoOrdenes ? null : new((orden[(n - 1) / 2] + orden[n / 2] + 1) / 2, orden[0], orden[^1], n);
        }

        public static string EnDias(int dias) => dias == 1 ? "1 día" : $"{dias} días";

        public override string ToString() =>
            $"Tarda {EnDias(Dias)} ({(Menor == Mayor ? "siempre igual" : $"entre {Menor} y {Mayor}")}, en {Ordenes} órdenes)";
    }
}
