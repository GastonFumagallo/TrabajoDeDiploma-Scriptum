using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Precio de venta de los libros cuyo costo cambió al recibir mercadería. Propone uno que conserva el margen, y sólo
    /// cambia los que se eligen (docs/superpowers/specs/2026-12-24-precio-al-recibir-design.md).
    /// </summary>
    public sealed class PreciosService
    {
        private static readonly Lazy<PreciosService> instancia = new(() => new PreciosService());
        public static PreciosService Instancia => instancia.Value;
        private PreciosService() { }

        /// <summary>El mismo que pide la ficha del libro.</summary>
        public const string Permiso = "ModificarLibro";

        /// <summary>Libros de la entrega cuyo costo cambió, por título. Vacía si ninguno cambió o la entrega no existe.</summary>
        public async Task<List<RevisionPrecioDTO>> ObtenerAsync(int recepcionId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            await using var db = new Libreria();
            return await LeerAsync(db, recepcionId, ct);
        }

        private static Task<List<RevisionPrecioDTO>> LeerAsync(Libreria db, int recepcionId, CancellationToken ct) =>
            db.DetallesRecepcion.AsNoTracking()
                .Where(d => d.REC_ID == recepcionId && !d.DRE_Recepcion.REC_Anulada && d.DRE_CostoAnterior != null)
                .OrderBy(d => d.DRE_Item.DOR_Libro.LIB_Titulo).ThenBy(d => d.DRE_ID)
                .Select(d => new RevisionPrecioDTO
                {
                    LibroId = d.DRE_Item.LIB_ID,
                    Titulo = d.DRE_Item.DOR_Libro.LIB_Titulo,
                    CostoAnterior = d.DRE_CostoAnterior!.Value,
                    PrecioAnterior = d.DRE_PrecioAnterior!.Value,
                    CostoRecibido = d.DRE_Costo,
                    CostoActual = d.DRE_Item.DOR_Libro.LIB_PrecioCosto,
                    PrecioActual = d.DRE_Item.DOR_Libro.LIB_PrecioVenta,
                    Activo = d.DRE_Item.DOR_Libro.LIB_Activo,
                })
                .ToListAsync(ct);

        /// <summary>
        /// Cambia los precios elegidos en una única transacción, con su trazabilidad. Los libros que otro usuario cambió
        /// después de abrir la lista se saltean y se informan.
        /// </summary>
        public async Task<ResultadoOperacion> AplicarAsync(int recepcionId, IReadOnlyList<CambioPrecio> cambios, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            if (cambios.Count == 0) return ResultadoOperacion.Error("Elija al menos un libro.");
            if (cambios.Select(c => c.LibroId).Distinct().Count() != cambios.Count) return ResultadoOperacion.Error("Hay un libro repetido.");

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada
            var libros = (await LeerAsync(db, recepcionId, ct)).ToLookup(l => l.LibroId);
            int ordenId = await db.RecepcionesOrden.Where(r => r.REC_ID == recepcionId).Select(r => r.OR_ID).FirstOrDefaultAsync(ct);

            string usuario = AuditoriaLibros.UsuarioActual, referencia = OrdenReposicion.FormatearNumero(ordenId);
            var ahora = DateTime.Now;
            var salteados = new List<string>();
            foreach (var cambio in cambios.OrderBy(c => c.LibroId))   // siempre en el mismo orden, para no trabarse con una venta
            {
                if (!libros.Contains(cambio.LibroId)) return ResultadoOperacion.Error("Uno o más libros no se pueden revisar desde esta entrega.");
                // Si la orden trae el libro en dos renglones, vale el del costo vigente.
                var libro = libros[cambio.LibroId].FirstOrDefault(l => l.SePuede) ?? libros[cambio.LibroId].Last();
                decimal precio = Math.Round(cambio.PrecioNuevo, 2);
                if (precio <= libro.CostoRecibido || precio > RevisionPrecioDTO.PrecioMaximo)
                    return ResultadoOperacion.Error($"El precio de \"{libro.Titulo}\" tiene que ser mayor que su costo ({AuditoriaLibros.Moneda(libro.CostoRecibido)}) " +
                                                    $"y de hasta {AuditoriaLibros.Moneda(RevisionPrecioDTO.PrecioMaximo)}.");
                if (precio == libro.PrecioAnterior && libro.SePuede) return ResultadoOperacion.Error($"\"{libro.Titulo}\" ya tiene ese precio.");
                if (!libro.SePuede || !await CambiarAsync(db, libro, precio, ct))
                {
                    salteados.Add(libro.Titulo);
                    continue;
                }
                var filas = AuditoriaLibros.Comparar(
                    new Dictionary<string, string?> { ["Precio de venta"] = AuditoriaLibros.Moneda(libro.PrecioAnterior) },
                    new Dictionary<string, string?> { ["Precio de venta"] = AuditoriaLibros.Moneda(precio) },
                    OperacionAuditoriaLibro.RevisionPrecio, usuario, ahora, referencia);
                foreach (var f in filas) f.LIB_ID = libro.LibroId;
                db.AuditoriaLibros.AddRange(filas);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            string aviso = InventarioService.AvisoSalteados(salteados);
            int aplicados = cambios.Count - salteados.Count;
            return aplicados == 0
                ? ResultadoOperacion.Conflicto("No se cambió ningún precio." + aviso)
                : ResultadoOperacion.Ok(mensaje: $"Se cambió el precio de {(aplicados == 1 ? "1 libro" : $"{aplicados} libros")}." + aviso);
        }

        /// <summary>
        /// Cambia el precio sólo si el libro sigue como lo dejó la entrega; false si no. Sube la versión para que una ficha
        /// abierta antes no pise el precio nuevo.
        /// </summary>
        private static async Task<bool> CambiarAsync(Libreria db, RevisionPrecioDTO libro, decimal precio, CancellationToken ct) =>
            await db.Libros
                .Where(l => l.LIB_ID == libro.LibroId && l.LIB_Activo && l.LIB_PrecioVenta == libro.PrecioAnterior && l.LIB_PrecioCosto == libro.CostoRecibido)
                .ExecuteUpdateAsync(u => u.SetProperty(l => l.LIB_PrecioVenta, precio).SetProperty(l => l.LIB_Version, l => l.LIB_Version + 1), ct) > 0;
    }
}
