using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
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
