using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>Datos de un ingreso o egreso nuevo. El tipo sale del concepto y el usuario, de la sesión.</summary>
    public sealed record NuevoMovimientoCaja(int CajaId, ConceptoMovimientoCaja Concepto, decimal Importe, string? Detalle);

    public interface IMovimientosCajaService
    {
        /// <summary>Registra un ingreso o egreso en la caja indicada, que tiene que seguir abierta. Devuelve su Id.</summary>
        Task<int> RegistrarAsync(NuevoMovimientoCaja movimiento, CancellationToken ct = default);

        /// <summary>Anula un movimiento de la caja abierta. No se borra: queda con fecha, motivo y usuario.</summary>
        Task AnularAsync(int movimientoId, string motivo, CancellationToken ct = default);

        /// <summary>Movimientos de una caja, del más viejo al más nuevo, con el efectivo que tiene que haber.</summary>
        Task<MovimientosCajaDTO> ObtenerAsync(int cajaId, CancellationToken ct = default);
    }

    /// <summary>
    /// Ingresos y egresos de efectivo ajenos a las ventas, cargados a mano. El pago a un proveedor lo crea y lo anula
    /// <see cref="CuentaProveedorService"/>. Cada operación bloquea la caja abierta igual que las ventas
    /// y el cierre (<see cref="CajaService.BloquearCajaAbiertaAsync"/>): dos puestos no pueden sacar el mismo efectivo
    /// y ningún movimiento queda afuera del arqueo.
    /// </summary>
    public sealed class MovimientosCajaService : IMovimientosCajaService
    {
        public const string Permiso = "RegistrarMovimientoCaja";
        public const int LargoDetalle = 200;
        public const int LargoMotivoMinimo = 5, LargoMotivo = 250;

        private static readonly Lazy<MovimientosCajaService> instancia = new(() => new MovimientosCajaService());

        /// <summary>Singleton perezoso, igual que <see cref="CajaService.Instancia"/>.</summary>
        public static MovimientosCajaService Instancia => instancia.Value;

        private MovimientosCajaService() { }

        public async Task<int> RegistrarAsync(NuevoMovimientoCaja movimiento, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            string? detalle = string.IsNullOrWhiteSpace(movimiento.Detalle) ? null : movimiento.Detalle.Trim();
            Validar(movimiento, detalle);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var caja = await BloquearAsync(db, movimiento.CajaId, ct);
            var tipo = ConceptosCaja.Tipo(movimiento.Concepto);
            if (tipo == TipoMovimientoCaja.Egreso)
            {
                var disponible = await CajaService.EfectivoDisponibleAsync(db, caja, ct);
                if (movimiento.Importe > disponible)
                    throw new ReglaNegocioException($"En la caja hay {disponible:C2}. No se puede registrar un egreso mayor.");
            }

            var nuevo = new MovimientoCaja
            {
                CAJ_ID = caja.CAJ_ID,
                MCJ_Fecha = DateTime.Now,
                MCJ_Tipo = tipo,
                MCJ_Concepto = movimiento.Concepto,
                MCJ_Importe = movimiento.Importe,
                MCJ_Detalle = detalle,
                MCJ_Usuario = usuario,
            };
            db.MovimientosCaja.Add(nuevo);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return nuevo.MCJ_ID;
        }

        public async Task AnularAsync(int movimientoId, string motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            motivo = motivo?.Trim() ?? "";
            if (motivo.Length is < LargoMotivoMinimo or > LargoMotivo)
                throw new ValidacionException("Motivo",
                    $"Indicá el motivo de la anulación (entre {LargoMotivoMinimo} y {LargoMotivo} caracteres).");

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            int cajaId = await db.MovimientosCaja.Where(m => m.MCJ_ID == movimientoId).Select(m => (int?)m.CAJ_ID).FirstOrDefaultAsync(ct)
                ?? throw new ReglaNegocioException("El movimiento ya no existe.");
            var caja = await BloquearAsync(db, cajaId, ct);

            // Recién con la caja bloqueada el estado del movimiento es definitivo.
            var movimiento = await db.MovimientosCaja.FirstAsync(m => m.MCJ_ID == movimientoId, ct);
            if (await CuentaProveedorService.PagoDelEgresoAsync(db, movimientoId, ct) is int pago)
                throw new ReglaNegocioException($"Es del pago {PagoProveedor.FormatearNumero(pago)} a un proveedor. Se anula desde Inventario, pestaña Cuentas.");
            if (movimiento.MCJ_Anulado)
                throw new ReglaNegocioException("El movimiento ya estaba anulado.");
            if (movimiento.MCJ_Tipo == TipoMovimientoCaja.Ingreso
                && await CajaService.EfectivoDisponibleAsync(db, caja, ct) < movimiento.MCJ_Importe)
                throw new ReglaNegocioException("No se puede anular: ese efectivo ya salió de la caja.");

            movimiento.MCJ_Anulado = true;
            movimiento.MCJ_FechaAnulacion = DateTime.Now;
            movimiento.MCJ_MotivoAnulacion = motivo;
            movimiento.MCJ_UsuarioAnulacion = usuario;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        public async Task<MovimientosCajaDTO> ObtenerAsync(int cajaId, CancellationToken ct = default)
        {
            // Sin ninguno de los dos permisos no se informa ni si la caja existe.
            if (!PermisoService.Instancia.TienePermiso(CajaService.PermisoHistorial))
                PermisoService.Instancia.Exigir(Permiso);

            await using var db = new Libreria();
            var caja = await db.Cajas.AsNoTracking().FirstOrDefaultAsync(c => c.CAJ_ID == cajaId, ct)
                ?? throw new ReglaNegocioException("La caja ya no existe.");
            bool abierta = caja.CAJ_Estado == EstadoCaja.Abierta;
            PermisoService.Instancia.Exigir(abierta ? Permiso : CajaService.PermisoHistorial);

            var movimientos = await db.MovimientosCaja.AsNoTracking()
                .Where(m => m.CAJ_ID == cajaId)
                .OrderBy(m => m.MCJ_ID)
                .Select(m => new MovimientoCajaDTO
                {
                    Id = m.MCJ_ID,
                    Fecha = m.MCJ_Fecha,
                    Tipo = m.MCJ_Tipo,
                    Concepto = m.MCJ_Concepto,
                    Importe = m.MCJ_Importe,
                    Detalle = m.MCJ_Detalle,
                    Usuario = m.MCJ_Usuario,
                    Anulado = m.MCJ_Anulado,
                    FechaAnulacion = m.MCJ_FechaAnulacion,
                    MotivoAnulacion = m.MCJ_MotivoAnulacion,
                    UsuarioAnulacion = m.MCJ_UsuarioAnulacion,
                })
                .ToListAsync(ct);

            return new MovimientosCajaDTO
            {
                CajaId = cajaId,
                Abierta = abierta,
                // De una caja cerrada vale la foto del cierre: lo que pase después no la cambia.
                EfectivoDisponible = abierta ? await CajaService.EfectivoDisponibleAsync(db, caja, ct) : caja.CAJ_EfectivoEsperado ?? 0m,
                Movimientos = movimientos,
            };
        }

        private static void Validar(NuevoMovimientoCaja movimiento, string? detalle)
        {
            if (!Enum.IsDefined(movimiento.Concepto))
                throw new ValidacionException("Concepto", "Elegí un concepto.");
            if (!ConceptosCaja.EsManual(movimiento.Concepto))
                throw new ValidacionException("Concepto", "El pago a un proveedor se registra desde Inventario, pestaña Cuentas.");

            var errores = new Dictionary<string, string>();
            if (movimiento.Importe <= 0)
                errores["Importe"] = "El importe tiene que ser mayor a cero.";
            else if (movimiento.Importe > CajaService.MontoMaximo)
                errores["Importe"] = "El importe es demasiado grande. Revisalo.";
            else if (decimal.Round(movimiento.Importe, 2) != movimiento.Importe)
                errores["Importe"] = "El importe admite hasta dos decimales.";

            if (detalle == null && ConceptosCaja.ExigeDetalle(movimiento.Concepto))
                errores["Detalle"] = "Indicá de qué se trata.";
            else if (detalle?.Length > LargoDetalle)
                errores["Detalle"] = $"El detalle no puede superar los {LargoDetalle} caracteres.";

            if (errores.Count > 0) throw new ValidacionException(errores);
        }

        /// <summary>
        /// Bloquea la caja indicada, que tiene que ser la abierta. Si otro puesto la cerró y abrió otra, se rechaza:
        /// el movimiento no se carga en una caja que el usuario no estaba viendo.
        /// </summary>
        internal static async Task<Caja> BloquearAsync(Libreria db, int cajaId, CancellationToken ct)
        {
            var caja = await CajaService.BloquearCajaAbiertaAsync(db, ct);
            return caja?.CAJ_ID == cajaId
                ? caja
                : throw new ReglaNegocioException($"La caja #{cajaId} ya no está abierta. Actualizá la pantalla.");
        }

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");
    }
}
