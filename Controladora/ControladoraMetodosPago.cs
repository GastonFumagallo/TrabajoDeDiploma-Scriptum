using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;
using System.Data;

namespace Controladora
{
    /// <summary>
    /// Medios de pago: consulta para cobrar y filtrar, y gestión (alta, edición y activación) con el permiso
    /// <see cref="PermisoGestionar"/>. Un cambio de porcentaje sólo afecta a las ventas futuras: cada venta guarda
    /// su ajuste en pesos.
    /// </summary>
    public sealed class ControladoraMetodosPago
    {
        public const string PermisoGestionar = "GestionarMediosPago";

        private static readonly Lazy<ControladoraMetodosPago> instancia = new(() => new ControladoraMetodosPago());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static ControladoraMetodosPago Instancia => instancia.Value;

        private ControladoraMetodosPago() { }

        /// <summary>Medios de pago para combos. Con <paramref name="soloActivos"/> se ocultan los dados de baja (punto de venta).</summary>
        public async Task<List<MetodoPago>> ObtenerMetodosPagoAsync(bool soloActivos, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var query = db.MetodosPago.AsNoTracking();
            if (soloActivos)
                query = query.Where(m => m.MP_Estado);
            return await query.OrderBy(m => m.MP_Nombre).ToListAsync(ct);
        }

        public async Task<List<MetodoPagoListadoDTO>> ObtenerParaGestionAsync(CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGestionar);
            await using var db = new Libreria();
            return await db.MetodosPago.AsNoTracking()
                .OrderBy(m => m.MP_Nombre)
                .Select(m => new MetodoPagoListadoDTO
                {
                    Id = m.MP_ID,
                    Nombre = m.MP_Nombre,
                    Tipo = m.MP_Tipo,
                    PorcentajeAjuste = m.MP_PorcentajeAjuste,
                    Activo = m.MP_Estado,
                    EnUso = db.Ventas.Any(v => v.MP_ID == m.MP_ID) || db.PagosVenta.Any(p => p.MP_ID == m.MP_ID)
                        || db.CobrosCuenta.Any(c => c.MP_ID == m.MP_ID),
                })
                .ToListAsync(ct);
        }

        /// <summary>Alta o edición. Devuelve el Id.</summary>
        public async Task<int> GuardarAsync(MetodoPagoEdicionDTO dto, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGestionar);
            var nombre = Validar(dto);

            await using var db = new Libreria();
            // Serializable: entre verificar el nombre (o las ventas) y guardar no puede entrar otro cambio.
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            // El TRIM es por los nombres cargados antes de esta validación, que pudieron quedar con espacios.
            if (await db.MetodosPago.AnyAsync(m => m.MP_ID != (dto.Id ?? 0) && m.MP_Nombre.Trim() == nombre, ct))
                throw new ValidacionException(nameof(dto.Nombre), "Ya existe un medio de pago con ese nombre.");

            // Su Id identifica todo lo fiado: tener dos, o cambiarle el tipo, perdería deudas de vista.
            if (dto.Tipo == TipoMedioPago.CuentaCorriente &&
                !await db.MetodosPago.AnyAsync(m => m.MP_ID == (dto.Id ?? 0) && m.MP_Tipo == TipoMedioPago.CuentaCorriente, ct))
                throw new ReglaNegocioException("El medio de tipo cuenta corriente es único y ya viene creado: buscalo en la lista y activalo.");

            MetodoPago medio;
            string? antes = null;
            if (dto.Id is int id)
            {
                medio = await BuscarAsync(db, id, ct);
                if (medio.MP_Tipo != dto.Tipo &&
                    (await db.Ventas.AnyAsync(v => v.MP_ID == id, ct) || await db.PagosVenta.AnyAsync(p => p.MP_ID == id, ct)
                        || await db.CobrosCuenta.AnyAsync(c => c.MP_ID == id, ct)))
                    throw new ReglaNegocioException("El tipo no se puede cambiar porque el medio ya se usó para cobrar.");
                if (medio.MP_Tipo == TipoMedioPago.CuentaCorriente && dto.Tipo != medio.MP_Tipo)
                    throw new ReglaNegocioException("El medio de cuenta corriente no puede cambiar de tipo.");
                antes = Describir(medio);
            }
            else
            {
                medio = new MetodoPago { MP_Estado = true };
                db.MetodosPago.Add(medio);
            }

            medio.MP_Nombre = nombre;
            medio.MP_Tipo = dto.Tipo;
            medio.MP_PorcentajeAjuste = dto.PorcentajeAjuste;
            var despues = Describir(medio);
            if (antes == null)
                db.AuditoriaSeguridad.Add(BitacoraSeguridad.Crear(BitacoraSeguridad.MedioPagoCreado, despues));
            else if (antes != despues)
                db.AuditoriaSeguridad.Add(BitacoraSeguridad.Crear(BitacoraSeguridad.MedioPagoModificado, $"{antes} → {despues}"));
            await GuardarAsync(db, ct);
            await tx.CommitAsync(ct);
            return medio.MP_ID;
        }

        /// <summary>Activa o desactiva un medio. Siempre queda activo al menos uno que no sea cuenta corriente.</summary>
        public async Task CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoGestionar);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var medio = await BuscarAsync(db, id, ct);
            if (medio.MP_Estado == activo) return;
            if (!activo && medio.MP_Tipo != TipoMedioPago.CuentaCorriente &&
                !await db.MetodosPago.AnyAsync(m => m.MP_ID != id && m.MP_Estado && m.MP_Tipo != TipoMedioPago.CuentaCorriente, ct))
                throw new ReglaNegocioException("Tiene que quedar activo al menos un medio de pago que no sea cuenta corriente.");

            medio.MP_Estado = activo;
            db.AuditoriaSeguridad.Add(BitacoraSeguridad.Crear(BitacoraSeguridad.MedioPagoModificado,
                $"{medio.MP_Nombre}: {(activo ? "activado" : "desactivado")}"));
            await GuardarAsync(db, ct);
            await tx.CommitAsync(ct);
        }

        /// <summary>El cambio y su evento, los dos o ninguno.</summary>
        private static async Task GuardarAsync(Libreria db, CancellationToken ct)
        {
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex)
            {
                throw new PersistenciaException("No se pudo guardar el medio de pago en la base de datos. Intentá de nuevo.", ex);
            }
        }

        private static string Validar(MetodoPagoEdicionDTO dto)
        {
            var errores = new Dictionary<string, string>();
            var nombre = dto.Nombre.Trim();
            if (nombre.Length == 0)
                errores[nameof(dto.Nombre)] = "El nombre es obligatorio.";
            else if (nombre.Length > MetodoPago.LargoNombre)
                errores[nameof(dto.Nombre)] = $"El nombre no puede superar los {MetodoPago.LargoNombre} caracteres.";

            if (dto.PorcentajeAjuste is < MetodoPago.AjusteMinimo or > MetodoPago.AjusteMaximo)
                errores[nameof(dto.PorcentajeAjuste)] = $"El ajuste debe estar entre {MetodoPago.AjusteMinimo:0} % y {MetodoPago.AjusteMaximo:0} %.";
            else if (decimal.Round(dto.PorcentajeAjuste, 2) != dto.PorcentajeAjuste)
                errores[nameof(dto.PorcentajeAjuste)] = "El ajuste admite hasta dos decimales.";

            if (!Enum.IsDefined(dto.Tipo))
                errores[nameof(dto.Tipo)] = "Elegí un tipo de medio de pago.";

            return errores.Count == 0 ? nombre : throw new ValidacionException(errores);
        }

        private static async Task<MetodoPago> BuscarAsync(Libreria db, int id, CancellationToken ct) =>
            await db.MetodosPago.FirstOrDefaultAsync(m => m.MP_ID == id, ct)
            ?? throw new ReglaNegocioException("El medio de pago ya no existe.");

        private static string Describir(MetodoPago m) =>
            $"{m.MP_Nombre} ({MetodoPagoListadoDTO.Describir(m.MP_Tipo)}, {m.MP_PorcentajeAjuste:0.##} %)";
    }
}
