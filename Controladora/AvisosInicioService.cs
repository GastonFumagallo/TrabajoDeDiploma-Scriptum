using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;

namespace Controladora
{
    /// <summary>Cuenta lo que la reposición tiene pendiente, para avisarlo al entrar al sistema.</summary>
    public sealed class AvisosInicioService
    {
        private static readonly Lazy<AvisosInicioService> instancia = new(() => new AvisosInicioService());
        public static AvisosInicioService Instancia => instancia.Value;

        private AvisosInicioService() { }

        /// <summary>
        /// Carga los eventos de seguridad que esperan en esta PC, entre quien entre, y devuelve cuántos siguen esperando.
        /// Sólo se le avisa a quien puede ver la auditoría: a los demás les devuelve 0.
        /// </summary>
        public async Task<int> ContarEventosSinCargarAsync(CancellationToken ct = default)
        {
            bool avisa = PermisoService.Instancia.TienePermiso(AuditoriaService.PermisoVer);
            int enEspera = await Task.Run(BitacoraSeguridad.CargarPendientes, ct);
            return avisa ? enEspera : 0;
        }

        /// <summary>Cada número sale del mismo criterio que la lista que abre su aviso. Sin acceso a Inventario no hay nada que avisar.</summary>
        public async Task<PendientesReposicion> ObtenerPendientesAsync(CancellationToken ct = default)
        {
            if (!PermisoService.Instancia.PuedeAccederFormulario(InventarioService.Formulario)) return new PendientesReposicion();

            var paraPedir = await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario { Estado = FiltroEstadoStock.FaltaPedir }, ct: ct);
            int devoluciones = await DevolucionProveedorService.Instancia.ContarPendientesAsync(ct);

            await using var db = new Libreria();
            var hoy = DateTime.Today;
            var prometidas = await db.OrdenesReposicion.AsNoTracking().Where(OrdenReposicion.EstaAtrasada(hoy))
                .Select(o => o.OR_FechaPrometida).ToListAsync(ct);
            var limite = hoy.AddDays(PendientesReposicion.DiasPorVencer);
            var facturas = await CuentaProveedorService.PorPagar(db).Where(f => f.Vencimiento <= limite)
                .Select(f => new { Vencida = f.Vencimiento < hoy, f.Pendiente }).ToListAsync(ct);
            return new PendientesReposicion
            {
                ParaPedir = paraPedir.Count,
                SinStock = paraPedir.Count(p => p.Estado == EstadoStock.Agotado),
                Atrasadas = prometidas.Count,
                DiasDeAtraso = prometidas.Count == 0 ? 0 : (hoy - prometidas.Min()!.Value.Date).Days,
                Borradores = await db.OrdenesReposicion.CountAsync(o => o.OR_Estado == EstadoOrden.Pendiente, ct),
                Devoluciones = devoluciones,
                FacturasVencidas = facturas.Count(f => f.Vencida),
                MontoVencido = facturas.Where(f => f.Vencida).Sum(f => f.Pendiente),
                FacturasPorVencer = facturas.Count(f => !f.Vencida),
                MontoPorVencer = facturas.Where(f => !f.Vencida).Sum(f => f.Pendiente),
            };
        }
    }
}
