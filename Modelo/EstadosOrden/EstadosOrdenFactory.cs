using System;
using System.Collections.Generic;
using System.Linq;

namespace Modelo.EstadosOrden
{
    /// <summary>Obtiene la clase de estado a partir del texto guardado. No tienen datos propios: alcanza una instancia de cada una.</summary>
    public static class EstadosOrdenFactory
    {
        public static IReadOnlyList<EstadoOrdenBase> Todos { get; } = new EstadoOrdenBase[]
        {
            new EstadoPendiente(), new EstadoSolicitada(), new EstadoRecibidaParcial(), new EstadoRecibida(), new EstadoCancelada(),
        };

        public static EstadoOrdenBase Obtener(string codigo) =>
            Todos.FirstOrDefault(e => e.Codigo == codigo)
            ?? throw new InvalidOperationException($"Estado de orden de reposición desconocido: '{codigo}'.");
    }
}
