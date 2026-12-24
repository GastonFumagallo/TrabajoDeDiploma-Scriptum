using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.EstadosOrden;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Cuenta de cada proveedor: lo que se le debe por sus facturas, los pagos y las notas de crédito. El saldo se calcula
    /// siempre de los movimientos sin anular; no se guarda.
    ///
    /// Pagar bloquea primero la caja (si sale efectivo), después las facturas y después las notas, siempre por número. Recién
    /// ahí se mira cuánto falta: dos puestos no pagan lo mismo, ni se anula una factura o una nota mientras se paga.
    /// </summary>
    public sealed class CuentaProveedorService
    {
        private static readonly Lazy<CuentaProveedorService> instancia = new(() => new CuentaProveedorService());
        public static CuentaProveedorService Instancia => instancia.Value;
        private CuentaProveedorService() { }

        public const string Permiso = "PagarProveedor";

        private const string Cambio = "Lo que falta pagar cambió. Revise los importes y vuelva a intentar.";

        internal sealed class FacturaPendiente
        {
            public int ProveedorId { get; set; }
            public int FacturaId { get; set; }
            public string Numero { get; set; } = string.Empty;
            public DateTime Fecha { get; set; }
            public DateTime? Vencimiento { get; set; }
            public decimal Total { get; set; }
            public decimal Pendiente { get; set; }
        }

        /// <summary>Facturas sin anular que todavía no están pagas del todo.</summary>
        internal static IQueryable<FacturaPendiente> PorPagar(Libreria db) => db.FacturasProveedor.AsNoTracking()
            .Where(f => !f.FAP_Anulada)
            .Select(f => new FacturaPendiente
            {
                ProveedorId = f.PROV_ID,
                FacturaId = f.FAP_ID,
                Numero = f.FAP_Numero,
                Fecha = f.FAP_Fecha,
                Vencimiento = f.FAP_Vencimiento,
                Total = f.FAP_Total,
                Pendiente = f.FAP_Total - (f.FAP_Pagos.Where(p => !p.PFA_Pago.PAP_Anulado).Sum(p => (decimal?)p.PFA_Importe) ?? 0m),
            })
            .Where(f => f.Pendiente > 0);

        private sealed class NotaSinUsar
        {
            public int ProveedorId { get; set; }
            public int NotaId { get; set; }
            public string Numero { get; set; } = string.Empty;
            public DateTime Fecha { get; set; }
            public decimal Importe { get; set; }
            public decimal Disponible { get; set; }
        }

        /// <summary>Notas de crédito sin anular a las que todavía les queda importe.</summary>
        private static IQueryable<NotaSinUsar> Disponibles(Libreria db) => db.NotasCreditoProveedor.AsNoTracking()
            .Where(n => !n.NCP_Anulada)
            .Select(n => new NotaSinUsar
            {
                ProveedorId = n.PROV_ID,
                NotaId = n.NCP_ID,
                Numero = n.NCP_Numero,
                Fecha = n.NCP_Fecha,
                Importe = n.NCP_Importe,
                Disponible = n.NCP_Importe - (n.NCP_Usos.Where(u => !u.CRP_Pago.PAP_Anulado).Sum(u => (decimal?)u.CRP_Importe) ?? 0m),
            })
            .Where(n => n.Disponible > 0);

        #region Consultas

        /// <summary>Proveedores con cuenta: primero los que tienen algo vencido, después por próximo vencimiento.</summary>
        /// <param name="soloPendientes">Sólo los que tienen facturas sin pagar o notas de crédito sin usar.</param>
        public async Task<List<CuentaProveedorDTO>> ObtenerCuentasAsync(bool soloPendientes = true, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var facturas = (await PorPagar(db).Select(f => new { f.ProveedorId, f.Vencimiento, f.Pendiente }).ToListAsync(ct)).ToLookup(f => f.ProveedorId);
            var notas = (await Disponibles(db).Select(n => new { n.ProveedorId, n.Disponible }).ToListAsync(ct)).ToLookup(n => n.ProveedorId);

            var proveedores = db.Proveedores.AsNoTracking();
            if (soloPendientes)
            {
                var ids = facturas.Select(f => f.Key).Union(notas.Select(n => n.Key)).ToList();
                proveedores = proveedores.Where(p => ids.Contains(p.PROV_ID));
            }
            else
                proveedores = proveedores.Where(p => db.FacturasProveedor.Any(f => f.PROV_ID == p.PROV_ID) || db.NotasCreditoProveedor.Any(n => n.PROV_ID == p.PROV_ID));

            var hoy = DateTime.Today;
            return (await proveedores.Select(p => new { p.PROV_ID, Nombre = p.PROV_Empresa != "" ? p.PROV_Empresa : p.PER_Proveedor.PER_Nombre }).ToListAsync(ct))
                .Select(p => new CuentaProveedorDTO
                {
                    ProveedorId = p.PROV_ID,
                    Proveedor = p.Nombre,
                    // Lo pagado ya está descontado de cada factura, y lo usado, de cada nota.
                    Saldo = facturas[p.PROV_ID].Sum(f => f.Pendiente) - notas[p.PROV_ID].Sum(n => n.Disponible),
                    Vencido = facturas[p.PROV_ID].Where(f => f.Vencimiento < hoy).Sum(f => f.Pendiente),
                    ProximoVencimiento = facturas[p.PROV_ID].Where(f => f.Vencimiento >= hoy).Min(f => f.Vencimiento),
                })
                .OrderByDescending(c => c.Vencido > 0).ThenBy(c => c.ProximoVencimiento ?? DateTime.MaxValue).ThenBy(c => c.Proveedor)
                .ToList();
        }

        /// <summary>Movimientos del proveedor, el último primero, con el saldo que quedó después de cada uno.</summary>
        public async Task<List<MovimientoCuentaProveedorDTO>> ObtenerMovimientosAsync(int proveedorId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var facturas = await db.FacturasProveedor.AsNoTracking().Where(f => f.PROV_ID == proveedorId && !f.FAP_Anulada)
                .Select(f => new { f.FAP_ID, f.FAP_Numero, f.FAP_Fecha, f.FAP_Vencimiento, f.FAP_Total, f.FAP_Usuario }).ToListAsync(ct);
            var notas = await db.NotasCreditoProveedor.AsNoTracking().Where(n => n.PROV_ID == proveedorId).ToListAsync(ct);
            var pagos = await db.PagosProveedor.AsNoTracking().Where(p => p.PROV_ID == proveedorId)
                .Select(p => new
                {
                    Pago = p,
                    Facturas = p.PAP_Facturas.OrderBy(x => x.PFA_ID).Select(x => new { x.PFA_Factura.FAP_Numero, x.PFA_Importe }).ToList(),
                    Notas = p.PAP_Creditos.OrderBy(x => x.CRP_ID).Select(x => new { x.CRP_Nota.NCP_Numero, x.CRP_Importe }).ToList(),
                }).AsSplitQuery().ToListAsync(ct);

            var movimientos = facturas.Select(f => new MovimientoCuentaProveedorDTO
                {
                    Tipo = TipoMovimientoCuentaProveedor.Factura, Id = f.FAP_ID, Fecha = f.FAP_Fecha, Descripcion = $"Factura {f.FAP_Numero}", Debe = f.FAP_Total,
                    Detalle = (f.FAP_Vencimiento is DateTime v ? $"Vence el {v:dd/MM/yyyy}" : "Sin vencimiento") + $" · {f.FAP_Usuario}",
                })
                .Concat(notas.Select(n => new MovimientoCuentaProveedorDTO
                {
                    Tipo = TipoMovimientoCuentaProveedor.NotaCredito, Id = n.NCP_ID, Fecha = n.NCP_Fecha, Anulado = n.NCP_Anulada,
                    Descripcion = $"Nota de crédito {n.NCP_Numero}" + (n.NCP_Anulada ? " (anulada)" : ""), Haber = n.NCP_Anulada ? null : n.NCP_Importe,
                    Detalle = Anulacion(n.NCP_Anulada, n.NCP_FechaAnulacion, n.NCP_UsuarioAnulacion, n.NCP_MotivoAnulacion) +
                        (n.NCP_Anulada ? $"Por {n.NCP_Importe:C2} · " : "") +
                        (n.DPR_ID is int devolucion ? $"Por la devolución {DevolucionProveedor.FormatearNumero(devolucion)}" : n.NCP_Motivo) + $" · {n.NCP_Usuario}",
                }))
                .Concat(pagos.Select(p => new MovimientoCuentaProveedorDTO
                {
                    Tipo = TipoMovimientoCuentaProveedor.Pago, Id = p.Pago.PAP_ID, Fecha = p.Pago.PAP_Fecha, Anulado = p.Pago.PAP_Anulado,
                    Descripcion = $"Pago {PagoProveedor.FormatearNumero(p.Pago.PAP_ID)}" + (p.Pago.PAP_Anulado ? " (anulado)" : ""),
                    Haber = p.Pago.PAP_Anulado ? null : p.Pago.PAP_Importe,
                    Detalle = Anulacion(p.Pago.PAP_Anulado, p.Pago.PAP_FechaAnulacion, p.Pago.PAP_UsuarioAnulacion, p.Pago.PAP_MotivoAnulacion) + string.Join(" · ",
                        new[] { p.Pago.PAP_Medio is { } medio ? $"{medio} por {p.Pago.PAP_Importe:C2}" + (p.Pago.PAP_Referencia == null ? "" : $" ({p.Pago.PAP_Referencia})") : "Sin dinero" }
                            .Concat(p.Notas.Select(n => $"nota de crédito {n.NCP_Numero} por {n.CRP_Importe:C2}"))
                            .Append("cubre " + string.Join(", ", p.Facturas.Select(f => $"{f.FAP_Numero} por {f.PFA_Importe:C2}")))
                            .Append(p.Pago.PAP_Usuario)),
                }))
                .OrderBy(m => m.Fecha).ThenBy(m => m.Tipo).ThenBy(m => m.Id).ToList();

            decimal saldo = 0;
            foreach (var m in movimientos) m.Saldo = saldo += (m.Debe ?? 0) - (m.Haber ?? 0);
            movimientos.Reverse();
            return movimientos;
        }

        private static string Anulacion(bool anulado, DateTime? fecha, string? usuario, string? motivo) =>
            anulado ? $"Se anuló el {fecha:dd/MM/yyyy} ({usuario}): {motivo} · " : "";

        /// <summary>Facturas sin pagar, las que vencen antes primero; notas de crédito para usar, y el efectivo de la caja abierta.</summary>
        public async Task<DatosPagoProveedorDTO> ObtenerDatosPagoAsync(int proveedorId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            await using var db = new Libreria();
            var caja = await db.Cajas.AsNoTracking().FirstOrDefaultAsync(c => c.CAJ_Estado == EstadoCaja.Abierta, ct);
            return new DatosPagoProveedorDTO
            {
                Facturas = await PorPagar(db).Where(f => f.ProveedorId == proveedorId)
                    .OrderBy(f => f.Vencimiento ?? f.Fecha).ThenBy(f => f.FacturaId)
                    .Select(f => new FacturaPorPagarDTO
                    {
                        FacturaId = f.FacturaId, Numero = f.Numero, Fecha = f.Fecha, Vencimiento = f.Vencimiento, Total = f.Total, Pendiente = f.Pendiente,
                    }).ToListAsync(ct),
                Notas = await Disponibles(db).Where(n => n.ProveedorId == proveedorId).OrderBy(n => n.Fecha).ThenBy(n => n.NotaId)
                    .Select(n => new NotaDisponibleDTO { NotaId = n.NotaId, Numero = n.Numero, Fecha = n.Fecha, Importe = n.Importe, Disponible = n.Disponible })
                    .ToListAsync(ct),
                CajaId = caja?.CAJ_ID,
                EfectivoDisponible = caja == null ? 0m : await CajaService.EfectivoDisponibleAsync(db, caja, ct),
            };
        }

        #endregion

        #region Pagos

        /// <summary>Registra el pago, todo o nada. En efectivo crea también el egreso de la caja abierta.</summary>
        public async Task<ResultadoOperacion> RegistrarPagoAsync(PagoProveedorSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            string? referencia = string.IsNullOrWhiteSpace(s.Referencia) ? null : s.Referencia.Trim();
            if (ValidarPago(s, referencia) is string error) return ResultadoOperacion.Error(error);
            var medio = s.Importe > 0 ? s.Medio : null;

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);   // si se sale sin Commit, no queda nada

            Caja? caja = null;
            if (medio == MedioPagoProveedor.Efectivo)
            {
                caja = await CajaService.BloquearCajaAbiertaAsync(db, ct);
                if (caja == null) return ResultadoOperacion.Error("No hay una caja abierta. Abra la caja o elija otro medio.");
            }
            foreach (int id in s.Facturas.Select(f => f.FacturaId).Order())
                await db.FacturasProveedor.FromSqlInterpolated($"SELECT * FROM FacturasProveedor WITH (UPDLOCK, ROWLOCK) WHERE FAP_ID = {id}").AsNoTracking().LoadAsync(ct);
            foreach (int id in s.Notas.Select(n => n.NotaId).Order())
                await db.NotasCreditoProveedor.FromSqlInterpolated($"SELECT * FROM NotasCreditoProveedor WITH (UPDLOCK, ROWLOCK) WHERE NCP_ID = {id}").AsNoTracking().LoadAsync(ct);

            // Lo que ya está pago, anulado o es de otro proveedor no aparece acá: se rechaza igual que un importe de más.
            var idsFacturas = s.Facturas.Select(f => f.FacturaId).ToList();
            var idsNotas = s.Notas.Select(n => n.NotaId).ToList();
            var facturas = await PorPagar(db).Where(f => f.ProveedorId == s.ProveedorId && idsFacturas.Contains(f.FacturaId)).ToDictionaryAsync(f => f.FacturaId, ct);
            var notas = await Disponibles(db).Where(n => n.ProveedorId == s.ProveedorId && idsNotas.Contains(n.NotaId)).ToDictionaryAsync(n => n.NotaId, n => n.Disponible, ct);
            if (s.Facturas.Any(f => !facturas.TryGetValue(f.FacturaId, out var x) || f.Importe > x.Pendiente) ||
                s.Notas.Any(n => !notas.TryGetValue(n.NotaId, out decimal disponible) || n.Importe > disponible))
                return ResultadoOperacion.Error(Cambio);

            MovimientoCaja? egreso = null;
            if (caja != null)
            {
                decimal hay = await CajaService.EfectivoDisponibleAsync(db, caja, ct);
                if (s.Importe > hay) return ResultadoOperacion.Error($"En la caja hay {hay:C2}. No alcanza para pagar {s.Importe:C2} en efectivo.");
                string proveedor = await db.Proveedores.Where(p => p.PROV_ID == s.ProveedorId)
                    .Select(p => p.PROV_Empresa != "" ? p.PROV_Empresa : p.PER_Proveedor.PER_Nombre).FirstAsync(ct);
                string detalle = $"{proveedor}, {string.Join(", ", s.Facturas.Select(f => facturas[f.FacturaId].Numero))}";
                egreso = new MovimientoCaja
                {
                    CAJ_ID = caja.CAJ_ID,
                    MCJ_Fecha = DateTime.Now,
                    MCJ_Tipo = TipoMovimientoCaja.Egreso,
                    MCJ_Concepto = ConceptoMovimientoCaja.PagoProveedor,
                    MCJ_Importe = s.Importe,
                    MCJ_Detalle = detalle.Length <= MovimientosCajaService.LargoDetalle ? detalle : detalle[..(MovimientosCajaService.LargoDetalle - 1)] + "…",
                    MCJ_Usuario = usuario,
                };
            }

            var pago = new PagoProveedor
            {
                PROV_ID = s.ProveedorId,
                PAP_Fecha = s.Fecha.Date,
                PAP_Medio = medio,
                PAP_Importe = s.Importe,
                PAP_Referencia = referencia,
                PAP_MovimientoCaja = egreso,
                PAP_FechaRegistro = DateTime.Now,
                PAP_Usuario = usuario,
                PAP_Facturas = s.Facturas.Select(f => new PagoFactura { FAP_ID = f.FacturaId, PFA_Importe = f.Importe }).ToList(),
                PAP_Creditos = s.Notas.Select(n => new CreditoPago { NCP_ID = n.NotaId, CRP_Importe = n.Importe }).ToList(),
            };
            db.PagosProveedor.Add(pago);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(pago.PAP_ID, $"Se registró el pago {PagoProveedor.FormatearNumero(pago.PAP_ID)}" +
                (s.Importe > 0 ? $" por {s.Importe:C2}." : ", sólo con notas de crédito."));
        }

        private static string? ValidarPago(PagoProveedorSolicitud s, string? referencia)
        {
            if (s.Facturas.Count == 0) return "Elija al menos una factura.";
            if (s.Facturas.DistinctBy(f => f.FacturaId).Count() != s.Facturas.Count || s.Notas.DistinctBy(n => n.NotaId).Count() != s.Notas.Count)
                return "Hay una factura o una nota de crédito repetida.";
            var partes = s.Facturas.Select(f => f.Importe).Concat(s.Notas.Select(n => n.Importe)).ToList();
            if (partes.Any(p => p <= 0)) return "Los importes tienen que ser mayores a cero.";
            if (s.Importe < 0) return "El importe del pago no puede ser negativo.";
            if (partes.Append(s.Importe).Any(p => decimal.Round(p, 2) != p)) return "Los importes admiten hasta dos decimales.";
            if (s.Facturas.Sum(f => f.Importe) != s.Importe + s.Notas.Sum(n => n.Importe))
                return "Lo repartido entre las facturas no coincide con el importe más las notas de crédito.";
            if (s.Importe > 0 && (s.Medio is not { } medio || !Enum.IsDefined(medio))) return "Elija con qué se pagó.";
            if (s.Fecha.Date > DateTime.Today) return "La fecha del pago no puede ser futura.";
            if (s.Importe > 0 && s.Medio == MedioPagoProveedor.Efectivo && s.Fecha.Date != DateTime.Today)
                return "Un pago en efectivo sale de la caja de hoy: la fecha tiene que ser la de hoy.";
            if (referencia?.Length > PagoProveedor.MaximoReferencia) return $"La referencia no puede superar los {PagoProveedor.MaximoReferencia} caracteres.";
            return null;
        }

        /// <summary>Se cargó mal: sus facturas y notas vuelven a quedar pendientes. En efectivo anula también el egreso, con esa misma caja abierta.</summary>
        public async Task<ResultadoOperacion> AnularPagoAsync(int pagoId, string? motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            // Primero la caja, como al pagar. De qué caja salió no cambia nunca.
            int? cajaId = await db.PagosProveedor.Where(p => p.PAP_ID == pagoId).Select(p => (int?)p.PAP_MovimientoCaja!.CAJ_ID).FirstOrDefaultAsync(ct);
            var caja = cajaId == null ? null : await CajaService.BloquearCajaAbiertaAsync(db, ct);
            var pago = await db.PagosProveedor
                .FromSqlInterpolated($"SELECT * FROM PagosProveedor WITH (UPDLOCK, ROWLOCK) WHERE PAP_ID = {pagoId}")
                .FirstOrDefaultAsync(ct);
            if (pago == null) return ResultadoOperacion.Error("El pago ya no existe.");

            var ahora = DateTime.Now;
            if (pago.Anular(ahora, usuario, motivo) is string impedimento) return ResultadoOperacion.Error(impedimento);
            if (cajaId != null)
            {
                if (caja?.CAJ_ID != cajaId)
                    return ResultadoOperacion.Error($"Se pagó en efectivo con la caja #{cajaId}, que ya se cerró: no se puede anular.");
                var egreso = await db.MovimientosCaja.FirstAsync(m => m.MCJ_ID == pago.MCJ_ID, ct);
                (egreso.MCJ_Anulado, egreso.MCJ_FechaAnulacion, egreso.MCJ_MotivoAnulacion, egreso.MCJ_UsuarioAnulacion) =
                    (true, ahora, pago.PAP_MotivoAnulacion, usuario);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(pagoId, $"Se anuló el pago {PagoProveedor.FormatearNumero(pagoId)}.");
        }

        /// <summary>Por qué no se puede anular una factura, si algún pago la cubre; o null. La factura tiene que estar bloqueada.</summary>
        internal static async Task<string?> ImpedimentoParaAnularFacturaAsync(Libreria db, int facturaId, CancellationToken ct)
        {
            int? pago = await db.PagosFactura.Where(p => p.FAP_ID == facturaId && !p.PFA_Pago.PAP_Anulado).Select(p => (int?)p.PAP_ID).FirstOrDefaultAsync(ct);
            return pago == null ? null : $"No se puede anular la factura: la cubre el pago {PagoProveedor.FormatearNumero(pago.Value)}. Antes hay que anular el pago.";
        }

        /// <summary>Pago que creó ese egreso de caja, o null si se cargó a mano.</summary>
        internal static Task<int?> PagoDelEgresoAsync(Libreria db, int movimientoId, CancellationToken ct) =>
            db.PagosProveedor.Where(p => p.MCJ_ID == movimientoId).Select(p => (int?)p.PAP_ID).FirstOrDefaultAsync(ct);

        #endregion

        #region Notas de crédito

        /// <summary>Carga una nota que no viene de una devolución. La de una devolución se crea al acreditarla.</summary>
        public async Task<ResultadoOperacion> RegistrarNotaCreditoAsync(NotaCreditoSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();
            string numero = s.Numero?.Trim() ?? "";
            string? motivo = NotaCreditoProveedor.NormalizarMotivo(s.Motivo);
            if (numero.Length == 0) return ResultadoOperacion.Error("Indique el número de la nota de crédito.");
            if (numero.Length > DevolucionProveedor.MaximoNotaCredito)
                return ResultadoOperacion.Error($"El número de la nota de crédito no puede superar los {DevolucionProveedor.MaximoNotaCredito} caracteres.");
            if (s.Importe <= 0) return ResultadoOperacion.Error("El importe tiene que ser mayor a cero.");
            if (decimal.Round(s.Importe, 2) != s.Importe) return ResultadoOperacion.Error("Los importes admiten hasta dos decimales.");
            if (s.Fecha.Date > DateTime.Today) return ResultadoOperacion.Error("La fecha de la nota de crédito no puede ser futura.");
            if (motivo == null)
                return ResultadoOperacion.Error($"Indique el motivo de la nota de crédito (al menos {EstadoOrdenBase.MinimoMotivo} caracteres).");

            await using var db = new Libreria();
            if (!await db.Proveedores.AnyAsync(p => p.PROV_ID == s.ProveedorId, ct)) return ResultadoOperacion.Error("El proveedor ya no existe.");
            var repetida = ResultadoOperacion.Error($"La nota de crédito {numero} de este proveedor ya está cargada.");
            if (await db.NotasCreditoProveedor.AnyAsync(n => n.PROV_ID == s.ProveedorId && n.NCP_Numero == numero && !n.NCP_Anulada, ct)) return repetida;

            var nota = new NotaCreditoProveedor
            {
                PROV_ID = s.ProveedorId, NCP_Numero = numero, NCP_Fecha = s.Fecha.Date, NCP_Importe = s.Importe, NCP_Motivo = motivo,
                NCP_FechaRegistro = DateTime.Now, NCP_Usuario = usuario,
            };
            db.NotasCreditoProveedor.Add(nota);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                return repetida;   // otro puesto la cargó al mismo tiempo
            }
            return ResultadoOperacion.Ok(nota.NCP_ID, $"Se registró la nota de crédito {numero} por {s.Importe:C2}.");
        }

        /// <summary>Se cargó mal o ya se había descontado. Si es de una devolución, la devolución no cambia.</summary>
        public async Task<ResultadoOperacion> AnularNotaAsync(int notaId, string? motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(Permiso);
            string usuario = UsuarioDeSesion();

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var nota = await db.NotasCreditoProveedor
                .FromSqlInterpolated($"SELECT * FROM NotasCreditoProveedor WITH (UPDLOCK, ROWLOCK) WHERE NCP_ID = {notaId}")
                .FirstOrDefaultAsync(ct);
            if (nota == null) return ResultadoOperacion.Error("La nota de crédito ya no existe.");
            int? pago = await db.CreditosPago.Where(u => u.NCP_ID == notaId && !u.CRP_Pago.PAP_Anulado).Select(u => (int?)u.PAP_ID).FirstOrDefaultAsync(ct);
            if (pago != null)
                return ResultadoOperacion.Error($"No se puede anular la nota de crédito: se usó en el pago {PagoProveedor.FormatearNumero(pago.Value)}. Antes hay que anular el pago.");
            if (nota.Anular(DateTime.Now, usuario, motivo) is string impedimento) return ResultadoOperacion.Error(impedimento);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ResultadoOperacion.Ok(notaId, $"Se anuló la nota de crédito {nota.NCP_Numero}.");
        }

        #endregion

        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");
    }
}
