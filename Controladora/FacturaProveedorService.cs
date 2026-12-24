using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Facturas de proveedores: cada una cubre entregas completas y se compara con lo recibido a su costo real. No mueve stock.
    ///
    /// Registrar bloquea las órdenes de esas entregas, siempre en el mismo orden: no se cruza con otra factura, con una
    /// devolución ni con la anulación de una entrega.
    /// </summary>
    public sealed class FacturaProveedorService
    {
        private static readonly Lazy<FacturaProveedorService> instancia = new(() => new FacturaProveedorService());
        public static FacturaProveedorService Instancia => instancia.Value;
        private FacturaProveedorService() { }

        public const string Permiso = "RegistrarFacturaProveedor";

        private static IQueryable<RecepcionOrden> SinFacturar(Libreria db) =>
            db.RecepcionesOrden.AsNoTracking().Where(r => !r.REC_Anulada && !r.REC_Facturas.Any(f => !f.EFA_Factura.FAP_Anulada));

        /// <summary>Entregas del proveedor que todavía no están en ninguna factura, la más nueva primero.</summary>
        public async Task<List<EntregaDeProveedorDTO>> ObtenerEntregasSinFacturarAsync(int proveedorId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await LeerEntregas(SinFacturar(db).Where(r => r.REC_Orden.OR_PROV_ID == proveedorId)).ToListAsync(ct);
        }

        private static IQueryable<EntregaDeProveedorDTO> LeerEntregas(IQueryable<RecepcionOrden> entregas) => entregas
            .OrderByDescending(r => r.REC_Fecha).ThenByDescending(r => r.REC_ID)
            .Select(r => new EntregaDeProveedorDTO
            {
                RecepcionId = r.REC_ID,
                OrdenId = r.OR_ID,
                Fecha = r.REC_Fecha,
                Remito = r.REC_Remito,
                Unidades = r.REC_Detalles.Sum(d => (int?)d.DRE_Cantidad) ?? 0,
                Importe = r.REC_Detalles.Sum(d => (decimal?)(d.DRE_Cantidad * d.DRE_Costo)) ?? 0m,
            });

        /// <summary>Cuántas entregas faltan facturar, sin contar las anteriores a que se cargaran facturas.</summary>
        public async Task<int> ContarSinFacturarAsync(CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await SinFacturar(db).CountAsync(r => !r.REC_PreviaAFacturas, ct);
        }

        /// <summary>Facturas, la última registrada primero.</summary>
        public async Task<List<FacturaProveedorDTO>> ObtenerAsync(FiltroFacturas filtro = FiltroFacturas.Vigentes, int? proveedorId = null, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var query = db.FacturasProveedor.AsNoTracking();
            if (filtro != FiltroFacturas.Todas) query = query.Where(f => f.FAP_Anulada == (filtro == FiltroFacturas.Anuladas));
            if (proveedorId is int proveedor) query = query.Where(f => f.PROV_ID == proveedor);
            var facturas = await query.OrderByDescending(f => f.FAP_ID).Select(f => new FacturaProveedorDTO
            {
                FacturaId = f.FAP_ID,
                Numero = f.FAP_Numero,
                Proveedor = f.FAP_Proveedor.PROV_Empresa != "" ? f.FAP_Proveedor.PROV_Empresa : f.FAP_Proveedor.PER_Proveedor.PER_Nombre,
                Fecha = f.FAP_Fecha,
                Vencimiento = f.FAP_Vencimiento,
                Total = f.FAP_Total,
                OtrosImportes = f.FAP_OtrosImportes,
                Observaciones = f.FAP_Observaciones,
                FechaRegistro = f.FAP_FechaRegistro,
                Usuario = f.FAP_Usuario,
                Anulada = f.FAP_Anulada,
                FechaAnulacion = f.FAP_FechaAnulacion,
                UsuarioAnulacion = f.FAP_UsuarioAnulacion,
                MotivoAnulacion = f.FAP_MotivoAnulacion,
                Pagado = f.FAP_Pagos.Where(p => !p.PFA_Pago.PAP_Anulado).Sum(p => (decimal?)p.PFA_Importe) ?? 0m,
                Entregas = f.FAP_Entregas.OrderBy(e => e.EFA_Recepcion.REC_Fecha).ThenBy(e => e.REC_ID).Select(e => new EntregaDeProveedorDTO
                {
                    RecepcionId = e.REC_ID,
                    OrdenId = e.EFA_Recepcion.OR_ID,
                    Fecha = e.EFA_Recepcion.REC_Fecha,
                    Remito = e.EFA_Recepcion.REC_Remito,
                    Unidades = e.EFA_Recepcion.REC_Detalles.Sum(d => (int?)d.DRE_Cantidad) ?? 0,
                    Importe = e.EFA_Recepcion.REC_Detalles.Sum(d => (decimal?)(d.DRE_Cantidad * d.DRE_Costo)) ?? 0m,
                }).ToList(),
            }).ToListAsync(ct);
            return filtro == FiltroFacturas.ConDiferencia ? facturas.Where(f => f.Diferencia != 0).ToList() : facturas;
        }

        /// <summary>Registra la factura, todo o nada. Con diferencia, sólo si es la que se confirmó.</summary>
        public async Task<ResultadoOperacion> RegistrarAsync(FacturaProveedorSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            string? observaciones = string.IsNullOrWhiteSpace(s.Observaciones) ? null : s.Observaciones.Trim();
            string? numero = FacturaProveedor.NormalizarNumero(s.Numero);
            if (Validar(s, numero, observaciones) is string error) return ResultadoOperacion.Error(error);
            var ids = s.Recepciones.ToList();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            // Primero las órdenes, como al anular una entrega o devolver. Recién con ellas bloqueadas se mira qué falta facturar.
            var ordenes = await db.RecepcionesOrden.Where(r => ids.Contains(r.REC_ID)).Select(r => r.OR_ID).Distinct().OrderBy(id => id).ToListAsync(ct);
            foreach (int ordenId in ordenes)
                await db.OrdenesReposicion.FromSqlInterpolated($"SELECT * FROM OrdenesReposicion WITH (UPDLOCK, ROWLOCK) WHERE OR_ID = {ordenId}")
                    .AsNoTracking().LoadAsync(ct);

            var entregas = await LeerEntregas(SinFacturar(db).Where(r => ids.Contains(r.REC_ID) && r.REC_Orden.OR_PROV_ID == s.ProveedorId)).ToListAsync(ct);
            if (entregas.Count != ids.Count) return ResultadoOperacion.Error("Una de las entregas ya se facturó o se anuló. Vuelva a elegirlas.");
            if (await db.FacturasProveedor.AnyAsync(f => f.PROV_ID == s.ProveedorId && f.FAP_Numero == numero && !f.FAP_Anulada, ct))
                return Repetida(numero!);

            decimal diferencia = FacturaProveedor.Diferencia(s.Total, s.OtrosImportes, entregas.Sum(e => e.Importe));
            if (diferencia != s.DiferenciaAceptada)
                return ResultadoOperacion.Error($"La factura no coincide con lo recibido: hay {Math.Abs(diferencia):C2} de {(diferencia > 0 ? "más" : "menos")}. Revísela y confirme la diferencia.");

            var factura = new FacturaProveedor
            {
                PROV_ID = s.ProveedorId,
                FAP_Numero = numero!,
                FAP_Fecha = s.Fecha.Date,
                FAP_Vencimiento = s.Vencimiento?.Date,
                FAP_Total = s.Total,
                FAP_OtrosImportes = s.OtrosImportes,
                FAP_Observaciones = observaciones,
                FAP_FechaRegistro = DateTime.Now,
                FAP_Usuario = usuario,
                FAP_Entregas = ids.Order().Select(id => new EntregaFacturada { REC_ID = id }).ToList(),
            };
            db.FacturasProveedor.Add(factura);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                return Repetida(numero!);   // otro puesto la cargó al mismo tiempo
            }
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(factura.FAP_ID, $"Se registró la factura {numero} por {s.Total:C2}.");
        }

        private static ResultadoOperacion Repetida(string numero) => ResultadoOperacion.Error($"La factura {numero} de este proveedor ya está cargada.");

        private static string? Validar(FacturaProveedorSolicitud s, string? numero, string? observaciones)
        {
            if (s.Recepciones.Count == 0) return "Elija al menos una entrega.";
            if (s.Recepciones.Distinct().Count() != s.Recepciones.Count) return "Hay una entrega repetida en la factura.";
            if (numero == null) return "Escriba el número como figura en la factura, por ejemplo A 0003-00001245.";
            if (s.Fecha.Date > DateTime.Today) return "La fecha de la factura no puede ser futura.";
            if (s.Vencimiento?.Date < s.Fecha.Date) return "El vencimiento no puede ser anterior a la fecha de la factura.";
            if (s.Total <= 0) return "El total de la factura debe ser mayor a cero.";
            if (s.OtrosImportes > s.Total) return "Los otros importes no pueden superar el total de la factura.";
            if (decimal.Round(s.Total, 2) != s.Total || decimal.Round(s.OtrosImportes, 2) != s.OtrosImportes) return "Los importes admiten hasta dos decimales.";
            if (observaciones?.Length > FacturaProveedor.MaximoObservaciones)
                return $"Las observaciones no pueden superar los {FacturaProveedor.MaximoObservaciones} caracteres.";
            return null;
        }

        /// <summary>Se cargó mal: queda en el historial y sus entregas se pueden volver a facturar.</summary>
        public async Task<ResultadoOperacion> AnularAsync(int facturaId, string? motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var factura = await db.FacturasProveedor
                .FromSqlInterpolated($"SELECT * FROM FacturasProveedor WITH (UPDLOCK, ROWLOCK) WHERE FAP_ID = {facturaId}")
                .FirstOrDefaultAsync(ct);
            if (factura == null) return ResultadoOperacion.Error("La factura ya no existe.");
            if (await CuentaProveedorService.ImpedimentoParaAnularFacturaAsync(db, facturaId, ct) is string pagada) return ResultadoOperacion.Error(pagada);
            if (factura.Anular(DateTime.Now, usuario, motivo) is string impedimento) return ResultadoOperacion.Error(impedimento);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(facturaId, $"Se anuló la factura {factura.FAP_Numero}. Sus entregas quedaron sin facturar.");
        }

        /// <summary>Por qué no se puede anular una entrega, si está facturada; o null. La orden tiene que estar bloqueada.</summary>
        internal static async Task<string?> ImpedimentoParaAnularAsync(Libreria db, int recepcionId, CancellationToken ct)
        {
            string? numero = await db.EntregasFacturadas.Where(e => e.REC_ID == recepcionId && !e.EFA_Factura.FAP_Anulada)
                .Select(e => e.EFA_Factura.FAP_Numero).FirstOrDefaultAsync(ct);
            return numero == null ? null : $"No se puede anular la entrega: está en la factura {numero}. Antes hay que anular la factura.";
        }

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");
    }
}
