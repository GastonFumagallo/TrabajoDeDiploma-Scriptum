using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Cuenta corriente de los clientes. El saldo no se guarda: se calcula con las compras fiadas, sus devoluciones y los
    /// cobros, sin contar lo anulado. Así no puede desfasarse de los comprobantes que lo forman.
    /// </summary>
    public sealed class CuentaCorrienteService
    {
        public const string PermisoVender = "VenderCuentaCorriente";
        public const string PermisoCobrar = "CobrarCuentaCorriente";

        private static readonly Lazy<CuentaCorrienteService> instancia = new(() => new CuentaCorrienteService());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static CuentaCorrienteService Instancia => instancia.Value;
        private CuentaCorrienteService() { }

        /// <summary>Límite, saldo y disponible de hoy. Lo consulta quien fía y quien cobra.</summary>
        public async Task<EstadoCuenta> ObtenerEstadoAsync(int clienteId, CancellationToken ct = default)
        {
            if (!PermisoService.Instancia.TienePermiso(PermisoVender))
                PermisoService.Instancia.Exigir(PermisoCobrar);
            await using var db = new Libreria();
            return await LeerEstadoAsync(db, clienteId, ct);
        }

        /// <summary>Medios con los que se puede cobrar una deuda: los activos, menos la propia cuenta corriente.</summary>
        public async Task<List<MetodoPago>> ObtenerMediosDeCobroAsync(CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoCobrar);
            var medios = await ControladoraMetodosPago.Instancia.ObtenerMetodosPagoAsync(soloActivos: true, ct);
            medios.RemoveAll(m => m.MP_Tipo == TipoMedioPago.CuentaCorriente);
            return medios;
        }

        /// <summary>
        /// Registra lo que paga el cliente en la caja indicada, que tiene que seguir abierta. No lleva recargo ni descuento.
        /// También se le cobra a un cliente dado de baja: la deuda sigue siendo suya.
        /// </summary>
        public async Task<ResultadoCobro> RegistrarCobroAsync(SolicitudCobro s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoCobrar);
            string usuario = UsuarioDeSesion();
            string? observacion = string.IsNullOrWhiteSpace(s.Observacion) ? null : s.Observacion.Trim();
            Validar(s, observacion);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var caja = await MovimientosCajaService.BloquearAsync(db, s.CajaId, ct);
            await BloquearClienteAsync(db, s.ClienteId, ct);

            var estado = await LeerEstadoAsync(db, s.ClienteId, ct);
            if (estado.Saldo != s.SaldoEsperado)
                throw new ReglaNegocioException($"El saldo cambió: ahora es {estado.Saldo:C2}. Revisalo antes de cobrar.");
            if (estado.Saldo <= 0m)
                throw new ReglaNegocioException($"{estado.Cliente} no debe nada.");
            if (s.Importe > estado.Saldo)
                throw new ReglaNegocioException($"{estado.Cliente} debe {estado.Saldo:C2}: no se puede cobrar más que eso.");
            if (!await db.MetodosPago.AnyAsync(m => m.MP_ID == s.MetodoPagoId && m.MP_Estado && m.MP_Tipo != TipoMedioPago.CuentaCorriente, ct))
                throw new ReglaNegocioException("Ese medio de pago no existe, está inactivo o no sirve para cobrar una deuda.");

            var cobro = new CobroCuenta
            {
                CLI_ID = s.ClienteId,
                CAJ_ID = caja.CAJ_ID,
                MP_ID = s.MetodoPagoId,
                COB_Importe = s.Importe,
                COB_SaldoPosterior = estado.Saldo - s.Importe,
                COB_Fecha = DateTime.Now,
                COB_Usuario = usuario,
                COB_Observacion = observacion,
            };
            db.CobrosCuenta.Add(cobro);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new ResultadoCobro(cobro.COB_ID, cobro.COB_Importe, cobro.COB_SaldoPosterior);
        }

        /// <summary>
        /// Anula un cobro mientras su caja siga abierta y, si fue en efectivo, mientras ese dinero siga en ella. La deuda
        /// vuelve a subir, aunque supere el límite.
        /// </summary>
        public async Task AnularCobroAsync(int cobroId, string motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoCobrar);
            string usuario = UsuarioDeSesion();
            motivo = motivo?.Trim() ?? "";
            if (motivo.Length is < MovimientosCajaService.LargoMotivoMinimo or > MovimientosCajaService.LargoMotivo)
                throw new ValidacionException("Motivo", "Indicá el motivo de la anulación " +
                    $"(entre {MovimientosCajaService.LargoMotivoMinimo} y {MovimientosCajaService.LargoMotivo} caracteres).");

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var caja = await CajaService.BloquearCajaAbiertaAsync(db, ct);

            // Recién con la caja bloqueada el estado del cobro es definitivo.
            var cobro = await db.CobrosCuenta.Include(c => c.COB_MetodoPago).FirstOrDefaultAsync(c => c.COB_ID == cobroId, ct)
                ?? throw new ReglaNegocioException("El cobro ya no existe.");
            if (cobro.COB_Anulado)
                throw new ReglaNegocioException("El cobro ya estaba anulado.");
            if (caja?.CAJ_ID != cobro.CAJ_ID)
                throw new ReglaNegocioException("Sólo se puede anular un cobro mientras su caja siga abierta.");
            if (cobro.COB_MetodoPago.MP_Tipo == TipoMedioPago.Efectivo
                && await CajaService.EfectivoDisponibleAsync(db, caja, ct) < cobro.COB_Importe)
                throw new ReglaNegocioException("No se puede anular: ese efectivo ya salió de la caja.");

            cobro.COB_Anulado = true;
            cobro.COB_FechaAnulacion = DateTime.Now;
            cobro.COB_MotivoAnulacion = motivo;
            cobro.COB_UsuarioAnulacion = usuario;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }

        /// <summary>Todo lo que formó el saldo, en orden, con el saldo después de cada movimiento.</summary>
        public async Task<ResumenCuenta> ObtenerResumenAsync(int clienteId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoCobrar);
            await using var db = new Libreria();
            var estado = await LeerEstadoAsync(db, clienteId, ct);

            var compras = await PagosFiados(db).AsNoTracking().Where(p => p.PAG_Venta.CLI_ID == clienteId)
                .Select(p => new { p.VEN_ID, p.PAG_Venta.VEN_Fecha, p.PAG_Monto, Dividida = p.PAG_Venta.VEN_Pagos.Count > 1 }).ToListAsync(ct);
            var devoluciones = await ReintegrosFiados(db).AsNoTracking().Where(r => r.RDV_Pago.PAG_Venta.CLI_ID == clienteId)
                .Select(r => new { r.DEV_ID, r.RDV_Devolucion.DEV_Fecha, r.RDV_Monto }).ToListAsync(ct);
            var cobros = await db.CobrosCuenta.AsNoTracking().Where(c => c.CLI_ID == clienteId)
                .Select(c => new
                {
                    c.COB_ID, c.COB_Fecha, c.COB_Importe, c.COB_MetodoPago.MP_Nombre, c.COB_Observacion, c.COB_Anulado, c.COB_MotivoAnulacion,
                    CajaAbierta = c.COB_Caja.CAJ_Estado == EstadoCaja.Abierta,
                }).ToListAsync(ct);

            var renglones = compras
                .Select(c => new RenglonCuenta(c.VEN_Fecha, TipoRenglon.Compra, c.VEN_ID, Venta.FormatearComprobante(c.VEN_ID),
                    c.Dividida ? "Compra (parte)" : "Compra", c.PAG_Monto, 0m, 0m))
                .Concat(devoluciones.Select(d => new RenglonCuenta(d.DEV_Fecha, TipoRenglon.Devolucion, d.DEV_ID,
                    Devolucion.FormatearComprobante(d.DEV_ID), "Devolución", 0m, d.RDV_Monto, 0m)))
                .Concat(cobros.Select(c => new RenglonCuenta(c.COB_Fecha, TipoRenglon.Cobro, c.COB_ID,
                    CobroCuenta.FormatearComprobante(c.COB_ID),
                    $"Cobro, {c.MP_Nombre}{(c.COB_Observacion == null ? "" : $": {c.COB_Observacion}")}", 0m, c.COB_Importe, 0m,
                    c.COB_Anulado, c.COB_MotivoAnulacion, PuedeAnular: !c.COB_Anulado && c.CajaAbierta)))
                .OrderBy(r => r.Fecha).ThenBy(r => r.Tipo).ThenBy(r => r.OrigenId)
                .ToList();

            decimal saldo = 0m;
            for (int i = 0; i < renglones.Count; i++)
            {
                if (!renglones[i].Anulado) saldo += renglones[i].Debe - renglones[i].Pago;
                renglones[i] = renglones[i] with { Saldo = saldo };
            }
            // El total es el de los renglones leídos: así coinciden aunque entre una consulta y otra se registre algo.
            return new ResumenCuenta(estado with { Saldo = saldo }, renglones);
        }

        /// <summary>Datos del recibo, para darlo al cobrar o reimprimirlo después. Null si el cobro no existe.</summary>
        public async Task<ReciboCobroDTO?> GenerarReciboAsync(int cobroId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoCobrar);
            await using var db = new Libreria();
            return await db.CobrosCuenta.AsNoTracking().Where(c => c.COB_ID == cobroId)
                .Select(c => new ReciboCobroDTO
                {
                    Comprobante = CobroCuenta.FormatearComprobante(c.COB_ID),
                    Fecha = c.COB_Fecha,
                    Cliente = c.COB_Cliente.CLI_Persona.PER_Nombre,
                    MedioPago = c.COB_MetodoPago.MP_Nombre,
                    Importe = c.COB_Importe,
                    SaldoPosterior = c.COB_SaldoPosterior,
                    Usuario = c.COB_Usuario,
                    Observacion = c.COB_Observacion,
                    Anulado = c.COB_Anulado,
                    FechaAnulacion = c.COB_FechaAnulacion,
                    MotivoAnulacion = c.COB_MotivoAnulacion,
                })
                .FirstOrDefaultAsync(ct);
        }

        private static void Validar(SolicitudCobro s, string? observacion)
        {
            var errores = new Dictionary<string, string>();
            if (s.Importe <= 0)
                errores["Importe"] = "El importe tiene que ser mayor a cero.";
            else if (decimal.Round(s.Importe, 2) != s.Importe)
                errores["Importe"] = "El importe admite hasta dos decimales.";
            if (observacion?.Length > CobroCuenta.LargoObservacion)
                errores["Observacion"] = $"La observación no puede superar los {CobroCuenta.LargoObservacion} caracteres.";
            if (errores.Count > 0) throw new ValidacionException(errores);
        }

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");

        internal static async Task<EstadoCuenta> LeerEstadoAsync(Libreria db, int clienteId, CancellationToken ct)
        {
            var clientes = db.Clientes.AsNoTracking().Where(c => c.CLI_ID == clienteId);
            var cliente = await clientes.Select(c => new { c.CLI_Persona.PER_Nombre, c.CLI_LimiteCredito, c.CLI_ConsumidorFinal })
                              .FirstOrDefaultAsync(ct)
                          ?? throw new ReglaNegocioException("El cliente ya no existe.");
            var saldos = await SaldosAsync(db, clientes, ct);
            return new EstadoCuenta(clienteId, cliente.PER_Nombre, cliente.CLI_LimiteCredito, saldos.GetValueOrDefault(clienteId),
                cliente.CLI_ConsumidorFinal);
        }

        /// <summary>
        /// Saldo de cada cliente con movimientos; el que no está, no debe nada. Es la única fórmula del saldo:
        /// compras fiadas − devoluciones − cobros.
        /// </summary>
        internal static async Task<Dictionary<int, decimal>> SaldosAsync(Libreria db, IQueryable<Cliente> clientes, CancellationToken ct)
        {
            var ids = clientes.Select(c => c.CLI_ID);
            var compras = await PagosFiados(db).Where(p => ids.Contains(p.PAG_Venta.CLI_ID))
                .GroupBy(p => p.PAG_Venta.CLI_ID).Select(g => new { g.Key, Total = g.Sum(p => p.PAG_Monto) }).ToListAsync(ct);
            var devuelto = await ReintegrosFiados(db).Where(r => ids.Contains(r.RDV_Pago.PAG_Venta.CLI_ID))
                .GroupBy(r => r.RDV_Pago.PAG_Venta.CLI_ID).Select(g => new { g.Key, Total = -g.Sum(r => r.RDV_Monto) }).ToListAsync(ct);
            var cobros = await db.CobrosCuenta.Where(c => !c.COB_Anulado && ids.Contains(c.CLI_ID))
                .GroupBy(c => c.CLI_ID).Select(g => new { g.Key, Total = -g.Sum(c => c.COB_Importe) }).ToListAsync(ct);
            return compras.Concat(devuelto).Concat(cobros).GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Total));
        }

        internal static IQueryable<PagoVenta> PagosFiados(Libreria db) =>
            db.PagosVenta.Where(p => p.PAG_MetodoPago.MP_Tipo == TipoMedioPago.CuentaCorriente && !p.PAG_Venta.VEN_Anulada);

        internal static IQueryable<ReintegroDevolucion> ReintegrosFiados(Libreria db) =>
            db.ReintegrosDevolucion.Where(r => r.RDV_Pago.PAG_MetodoPago.MP_Tipo == TipoMedioPago.CuentaCorriente
                                               && !r.RDV_Devolucion.DEV_Anulada && !r.RDV_Pago.PAG_Venta.VEN_Anulada);

        /// <summary>
        /// Bloquea al cliente hasta el Commit: mientras se decide si se le fía o se le cobra, nadie más cambia su límite, su
        /// estado ni su saldo. Va siempre después de la caja y antes de la venta y los libros.
        /// </summary>
        internal static async Task BloquearClienteAsync(Libreria db, int clienteId, CancellationToken ct) =>
            await db.Database.SqlQuery<int>($"SELECT CLI_ID AS Value FROM Clientes WITH (UPDLOCK, ROWLOCK) WHERE CLI_ID = {clienteId}")
                .ToListAsync(ct);
    }
}
