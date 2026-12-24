using System;
using System.Collections.Generic;

namespace Modelo
{
    /// <summary>Un libro cuyo costo cambió en una entrega, para decidir su precio de venta.</summary>
    public sealed class RevisionPrecioDTO
    {
        public const string OtroCosto = "El costo volvió a cambiar.", OtroPrecio = "El precio ya cambió.",
            Inactivo = "El libro está dado de baja.", BajoCosto = "Se vende por debajo del costo.", SinGanancia = "Se vende sin ganancia.",
            BajoElCosto = "Bajó el costo.", SinCostoAnterior = "No tenía costo: escriba el precio.", YaSinGanancia = "Ya se vendía sin ganancia: escriba el precio.",
            CostoCero = "El costo quedó en cero.";

        /// <summary>A cuántos pesos se puede redondear el precio propuesto.</summary>
        public static readonly IReadOnlyList<int> Redondeos = [1, 10, 100, 500];
        public const int RedondeoHabitual = 100;
        public const decimal PrecioMaximo = 100_000_000m;

        public int LibroId { get; init; }
        public string Titulo { get; init; } = string.Empty;
        /// <summary>Costo y precio que tenía el libro antes de la entrega.</summary>
        public decimal CostoAnterior { get; init; }
        public decimal PrecioAnterior { get; init; }
        /// <summary>Costo con que llegó.</summary>
        public decimal CostoRecibido { get; init; }
        public decimal CostoActual { get; init; }
        public decimal PrecioActual { get; init; }
        public bool Activo { get; init; } = true;

        /// <summary>Por qué ya no se puede revisar desde esta entrega; null si se puede.</summary>
        public string? Impedimento =>
            !Activo ? Inactivo : CostoActual != CostoRecibido ? OtroCosto : PrecioActual != PrecioAnterior ? OtroPrecio : null;
        public bool SePuede => Impedimento == null;
        public string? Aviso => Impedimento
            ?? (CostoRecibido <= 0 ? CostoCero
              : PrecioActual < CostoRecibido ? BajoCosto
              : PrecioActual == CostoRecibido ? SinGanancia
              : CostoAnterior <= 0 ? SinCostoAnterior
              : PrecioAnterior <= CostoAnterior ? YaSinGanancia
              : CostoRecibido < CostoAnterior ? BajoElCosto : null);

        /// <summary>Precio que conserva el margen, redondeado hacia arriba; null si hay que escribirlo a mano.</summary>
        public decimal? Proponer(int redondeo)
        {
            if (!SePuede || CostoRecibido <= 0 || CostoAnterior <= 0 || PrecioAnterior <= CostoAnterior) return null;
            decimal precio = Math.Ceiling(PrecioAnterior * CostoRecibido / CostoAnterior / redondeo) * redondeo;
            if (precio > PrecioMaximo) return null;
            return CostoRecibido < CostoAnterior && precio >= PrecioActual ? null : precio;
        }

        /// <summary>Ganancia sobre el precio de venta; null si no hay costo o precio.</summary>
        public static decimal? Margen(decimal costo, decimal precio) => costo <= 0 || precio <= 0 ? null : (precio - costo) / precio;
    }

    /// <summary>Precio elegido para un libro de la entrega.</summary>
    public sealed record CambioPrecio(int LibroId, decimal PrecioNuevo);
}
