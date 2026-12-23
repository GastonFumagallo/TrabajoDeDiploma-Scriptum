using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;

namespace Controladora
{
    /// <summary>Unidades que todavía tienen que llegar de las órdenes activas. Una entrega parcial descuenta lo que ya entró.</summary>
    internal static class StockEnPedido
    {
        /// <param name="libroIds">Libros a consultar, o null para todos.</param>
        /// <param name="excluirOrdenId">Orden que no se cuenta (la que se está editando).</param>
        /// <returns>Unidades por libro. Un libro sin nada pedido no figura.</returns>
        public static async Task<Dictionary<int, int>> PorLibroAsync(
            Libreria db, IReadOnlyCollection<int>? libroIds, int? excluirOrdenId, CancellationToken ct)
        {
            var query = db.DetallesOrdenReposicion.AsNoTracking().Where(d => EstadoOrden.Activos.Contains(d.DOR_Orden.OR_Estado));
            if (libroIds != null) query = query.Where(d => libroIds.Contains(d.LIB_ID));
            if (excluirOrdenId is int orden) query = query.Where(d => d.OR_ID != orden);

            // La resta se hace por ítem y en memoria: lo que sobra de uno no compensa a otro, y SQL Server no admite una
            // suma dentro de otra.
            var items = await query
                .Select(d => new
                {
                    d.LIB_ID,
                    Pedida = d.DOR_CantidadPedida,
                    Recibida = d.DOR_Recepciones.Where(r => !r.DRE_Recepcion.REC_Anulada).Sum(r => (int?)r.DRE_Cantidad) ?? 0,
                })
                .ToListAsync(ct);
            return items
                .GroupBy(i => i.LIB_ID)
                .Select(g => (Libro: g.Key, Unidades: g.Sum(i => DetalleOrdenReposicion.Pendiente(i.Pedida, i.Recibida))))
                .Where(x => x.Unidades > 0)
                .ToDictionary(x => x.Libro, x => x.Unidades);
        }
    }
}
