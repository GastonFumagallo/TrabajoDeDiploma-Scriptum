using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;

namespace Controladora
{
    /// <summary>Mide cuánto tarda cada proveedor con las órdenes que ya entregó. Sólo lee: no se guarda en ningún lado.</summary>
    internal static class PlazosProveedor
    {
        /// <summary>Plazo real por proveedor, sin los que tienen pocas órdenes. Con un id, sólo el de ese proveedor.</summary>
        internal static async Task<Dictionary<int, PlazoReal>> MedirAsync(Libreria db, int? proveedorId = null, CancellationToken ct = default)
        {
            DateTime desde = DateTime.Today.AddYears(-1);
            var ordenes = await db.OrdenesReposicion.AsNoTracking()
                .Where(o => o.OR_Estado == EstadoOrden.Recibida && o.OR_FechaSolicitud != null && (proveedorId == null || o.OR_PROV_ID == proveedorId))
                .Select(o => new
                {
                    Proveedor = o.OR_PROV_ID,
                    Pedida = o.OR_FechaSolicitud!.Value,
                    // OR_FechaRecepcion no sirve: en una orden cerrada con faltante es la fecha del cierre.
                    Llego = o.OR_Recepciones.Where(r => !r.REC_Anulada).Max(r => (DateTime?)r.REC_Fecha),
                })
                .Where(o => o.Llego >= desde)
                .ToListAsync(ct);

            var plazos = new Dictionary<int, PlazoReal>();
            foreach (var g in ordenes.GroupBy(o => o.Proveedor))
                if (PlazoReal.Medir(g.OrderByDescending(o => o.Llego).Select(o => (o.Llego!.Value.Date - o.Pedida.Date).Days)) is { } plazo)
                    plazos[g.Key] = plazo;
            return plazos;
        }
    }
}
