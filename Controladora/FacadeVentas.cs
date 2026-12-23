using Controladora.Abm;
using Controladora.MetodoPagoStrategy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora
{
    /// <summary>
    /// Patrón Facade del módulo de ventas: es el único punto de entrada de la pantalla de venta
    /// (<c>FrmRealizarVenta</c>) y de la anulación. Ofrece operaciones simples y oculta el subsistema que las
    /// resuelve: <see cref="CajaService"/>, <see cref="ClienteService"/>, <see cref="LibroService"/>,
    /// <see cref="ControladoraMetodosPago"/>, <see cref="CalculadoraVenta"/> (con el Strategy de medios de pago),
    /// <see cref="RegistroStock"/>, <see cref="ControladoraVentas"/> y el DbContext <see cref="Libreria"/>.
    /// La vista no conoce esas clases ni el orden en que se coordinan.
    ///
    /// Operaciones de escritura (registrar y anular). Cada una:
    ///  - exige el permiso de la operación y toma el usuario de la sesión,
    ///  - usa su propio DbContext de vida corta (nunca el contexto global compartido),
    ///  - corre dentro de una transacción explícita, con Commit al final y Rollback ante cualquier error,
    ///  - devuelve <see cref="ResultadoVenta.Error"/> para errores de negocio (mensaje apto para el usuario)
    ///    y deja propagar las excepciones técnicas para que la UI las informe.
    /// </summary>
    public sealed class FacadeVentas
    {
        private static readonly Lazy<FacadeVentas> instancia = new(() => new FacadeVentas());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static FacadeVentas Instancia => instancia.Value;

        private FacadeVentas() { }

        #region Datos y cálculos para la pantalla de venta (delegan en el subsistema)

        /// <summary>Caja abierta que se muestra en el encabezado, o null si no hay ninguna.</summary>
        public Task<CajaActivaDTO?> ObtenerCajaActivaAsync(CancellationToken ct = default) =>
            CajaService.Instancia.ObtenerCajaActivaAsync(ct);

        /// <summary>Libros activos con precio y stock, para buscar y cargar en el carrito.</summary>
        public Task<List<LibroCatalogoDTO>> ObtenerCatalogoAsync(CancellationToken ct = default) =>
            LibroService.Instancia.ObtenerCatalogoVentaAsync(ct);

        /// <summary>Clientes activos, con Consumidor Final primero (lo crea si no existe).</summary>
        public Task<List<ClienteDTO>> ObtenerClientesAsync(CancellationToken ct = default) =>
            ClienteService.Instancia.ObtenerParaVentaAsync(ct);

        /// <summary>Medios de pago activos (los únicos con los que se puede cobrar). Cuenta corriente, sólo a quien puede fiar.</summary>
        public async Task<List<MetodoPago>> ObtenerMediosPagoAsync(CancellationToken ct = default)
        {
            var medios = await ControladoraMetodosPago.Instancia.ObtenerMetodosPagoAsync(soloActivos: true, ct);
            if (!PermisoService.Instancia.TienePermiso(CuentaCorrienteService.PermisoVender))
                medios.RemoveAll(m => m.MP_Tipo == TipoMedioPago.CuentaCorriente);
            return medios;
        }

        /// <summary>Límite, saldo y disponible del cliente, para avisar antes de fiarle.</summary>
        public Task<EstadoCuenta> ObtenerEstadoCuentaAsync(int clienteId, CancellationToken ct = default) =>
            CuentaCorrienteService.Instancia.ObtenerEstadoAsync(clienteId, ct);

        /// <summary>
        /// Vista previa de los importes con la misma fórmula que usa <see cref="RegistrarVentaAsync"/>
        /// (<see cref="CalculadoraVenta"/> + la estrategia del medio de pago), con la tasa de IVA configurada.
        /// </summary>
        public CalculoVenta CalcularVenta(decimal subtotal, decimal porcentajeDescuento, MetodoPago? metodoPago, decimal? montoRecibido) =>
            CalculadoraVenta.Calcular(subtotal, porcentajeDescuento, metodoPago, montoRecibido, ConfiguracionVentas.TasaIVA);

        /// <summary>Igual que la anterior, con uno o dos pagos.</summary>
        public CalculoVenta CalcularVenta(decimal subtotal, decimal porcentajeDescuento, IReadOnlyList<PagoPropuesto> pagos, decimal? montoRecibido) =>
            CalculadoraVenta.Calcular(subtotal, porcentajeDescuento, pagos, montoRecibido, ConfiguracionVentas.TasaIVA);

        /// <summary>Tope del descuento manual que puede aplicar un vendedor, en porcentaje.</summary>
        public decimal DescuentoMaximoPorcentaje => ConfiguracionVentas.DescuentoMaximoPorcentaje;

        /// <summary>true si el medio de pago es efectivo (el único que admite monto recibido y vuelto).</summary>
        public bool EsEfectivo(MetodoPago? metodoPago) =>
            metodoPago != null && MetodoPagoStrategyFactory.EsEfectivo(metodoPago);

        /// <summary>Datos del ticket de una venta ya registrada.</summary>
        public Task<TicketVentaDTO?> GenerarTicketAsync(int ventaId, CancellationToken ct = default) =>
            ControladoraVentas.Instancia.GenerarTicketAsync(ventaId, ct);

        #endregion

        #region Registrar venta

        /// <summary>
        /// Registra la venta completa en una única transacción:
        /// 0) exige una caja abierta (bloqueada hasta el Commit) y asocia la venta a ella;
        /// 1) valida cliente, medios de pago, libros, pago suficiente y límite de cuenta corriente con los datos actuales;
        /// 2) descuenta stock con un UPDATE condicional (no puede quedar negativo aunque vendan dos cajas a la vez);
        /// 3) inserta cabecera, detalles y pagos (uno por medio); 4) Commit. Ante cualquier falla, Rollback y no queda nada a medias.
        /// </summary>
        public async Task<ResultadoVenta> RegistrarVentaAsync(SolicitudVenta solicitud, decimal? totalEsperado = null, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir("RealizarVenta");
            if (solicitud.PorcentajeDescuento > 0)
                PermisoService.Instancia.Exigir("AplicarDescuento");
            string usuario = UsuarioDeSesion();

            string? error = ValidarSolicitud(solicitud);
            if (error != null)
                return ResultadoVenta.Error(error);

            // Consolidamos por libro por si la UI mandara el mismo ID en dos líneas.
            var cantidades = solicitud.Items
                .GroupBy(i => i.LibroId)
                .ToDictionary(g => g.Key, g => g.Sum(i => i.Cantidad));

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            try
            {
                // 0. Caja abierta, bloqueada hasta el Commit: si en paralelo se está cerrando, esta venta espera y
                //    después no encuentra caja (no puede entrar a una caja cerrada ni quedar afuera de su arqueo).
                var caja = await Controladora.CajaService.BloquearCajaAbiertaAsync(db, ct);
                if (caja == null)
                    return await FallarAsync(tx, Controladora.CajaService.MensajeSinCajaAbierta);

                // 1. Medios de pago activos, en el orden en que se cargaron.
                var medioIds = solicitud.Pagos.Select(p => p.MetodoPagoId).ToList();
                var medios = await db.MetodosPago.Where(m => medioIds.Contains(m.MP_ID) && m.MP_Estado).ToDictionaryAsync(m => m.MP_ID, ct);
                if (medios.Count != medioIds.Count)
                    return await FallarAsync(tx, "El medio de pago seleccionado no existe o está inactivo.");
                var pagos = solicitud.Pagos.Select(p => new PagoPropuesto(medios[p.MetodoPagoId], p.Importe)).ToList();

                // 2. Cliente (o Consumidor Final por defecto). Si se le fía, queda bloqueado antes de leerlo: su límite, su
                //    estado y su saldo no cambian hasta el Commit.
                bool fiada = medios.Values.Any(m => m.MP_Tipo == TipoMedioPago.CuentaCorriente);
                if (fiada)
                {
                    PermisoService.Instancia.Exigir(CuentaCorrienteService.PermisoVender);
                    if (solicitud.ClienteId is not int aBloquear)
                        return await FallarAsync(tx, EstadoCuenta.FaltaCliente);
                    await CuentaCorrienteService.BloquearClienteAsync(db, aBloquear, ct);
                }
                var cliente = solicitud.ClienteId is int clienteId
                    ? await db.Clientes.FirstOrDefaultAsync(c => c.CLI_ID == clienteId, ct)
                    : await Controladora.Abm.ClienteService.ObtenerOCrearConsumidorFinalAsync(db, ct);
                if (cliente == null)
                    return await FallarAsync(tx, "El cliente seleccionado ya no existe.");
                if (!cliente.CLI_Activo)
                    return await FallarAsync(tx, "El cliente seleccionado está dado de baja.");

                // 3. Libros con precio actual de la base (el precio de la grilla puede estar desactualizado).
                var ids = cantidades.Keys.ToList();
                var libros = await db.Libros.Where(l => ids.Contains(l.LIB_ID)).ToDictionaryAsync(l => l.LIB_ID, ct);
                if (libros.Count != ids.Count)
                    return await FallarAsync(tx, "Uno o más libros del carrito ya no existen.");
                var inactivo = libros.Values.FirstOrDefault(l => !l.LIB_Activo);
                if (inactivo != null)
                    return await FallarAsync(tx, $"'{inactivo.LIB_Titulo}' está dado de baja y no se puede vender.");

                // 4. Importes con la misma fórmula que ve el cajero.
                decimal subtotal = cantidades.Sum(kv => libros[kv.Key].LIB_PrecioVenta * kv.Value);
                var calculo = CalculadoraVenta.Calcular(subtotal, solicitud.PorcentajeDescuento, pagos,
                    solicitud.MontoRecibido, ConfiguracionVentas.TasaIVA);

                if (totalEsperado is decimal esperado && esperado != calculo.Total)
                    return await FallarAsync(tx,
                        $"El total cambió desde que se armó el carrito (antes ${esperado:N2}, ahora ${calculo.Total:N2}). " +
                        "Revise la venta antes de cobrar.");

                if (calculo.ErrorPagos != null)
                    return await FallarAsync(tx, calculo.ErrorPagos);

                if (calculo.PagoInsuficiente)
                    return await FallarAsync(tx, $"El monto recibido (${calculo.Recibido:N2}) no cubre el total (${calculo.Total:N2}).");

                if (fiada)
                {
                    decimal importe = calculo.Pagos.Where(p => p.Metodo.MP_Tipo == TipoMedioPago.CuentaCorriente).Sum(p => p.Importe);
                    var cuenta = await CuentaCorrienteService.LeerEstadoAsync(db, cliente.CLI_ID, ct);
                    if (cuenta.MotivoRechazo(importe) is string rechazo)
                        return await FallarAsync(tx, rechazo);
                }

                // 5. Descuento de stock atómico (sólo si todavía alcanza) con su movimiento de historial.
                //    Siempre por LIB_ID, como las recepciones y devoluciones: si se cruzan, una espera a la otra en vez de
                //    terminar en deadlock. Los renglones de la venta (paso 6) siguen en el orden del carrito.
                var movimientos = new List<MovimientoStock>();
                foreach (var (libroId, cantidad) in cantidades.OrderBy(c => c.Key))
                {
                    var mov = await RegistroStock.AplicarAsync(db, libroId, -cantidad, TipoMovimientoStock.Venta,
                        usuario, motivo: "Venta", ct: ct);

                    if (mov == null)
                        return await FallarAsync(tx, $"Stock insuficiente para '{libros[libroId].LIB_Titulo}'.");
                    movimientos.Add(mov);
                }

                // 6. Cabecera + detalles + pagos (movimiento de caja), en un solo SaveChanges.
                var ahora = DateTime.Now;
                var venta = new Venta
                {
                    VEN_Fecha = ahora,
                    CLI_ID = cliente.CLI_ID,
                    VEN_Cliente = cliente,
                    MP_ID = pagos.Count == 1 ? pagos[0].Metodo.MP_ID : null,
                    VEN_Subtotal = calculo.Subtotal,
                    VEN_PorcentajeDescuento = calculo.PorcentajeDescuento,
                    VEN_Descuento = calculo.Descuento,
                    VEN_AjusteMedioPago = calculo.AjusteMedioPago,
                    VEN_IVA = calculo.IVA,
                    VEN_Total = calculo.Total,
                    VEN_Usuario = usuario,
                    CAJ_ID = caja.CAJ_ID,
                };

                foreach (var (libroId, cantidad) in cantidades)
                {
                    venta.VEN_Detalles.Add(new DetalleVenta
                    {
                        DV_Venta = venta,
                        LIB_ID = libroId,
                        DV_Libro = libros[libroId],
                        DV_Cantidad = cantidad,
                        DV_PrecioUnitario = libros[libroId].LIB_PrecioVenta,
                        DV_CostoUnitario = libros[libroId].LIB_PrecioCosto,   // foto del costo para el CMV
                    });
                }

                foreach (var pago in calculo.Pagos)
                    venta.VEN_Pagos.Add(new PagoVenta
                    {
                        PAG_Venta = venta,
                        MP_ID = pago.Metodo.MP_ID,
                        PAG_MetodoPago = pago.Metodo,
                        PAG_Monto = pago.Importe,
                        PAG_Ajuste = pago.Ajuste,
                        PAG_Recibido = pago.Recibido,
                        PAG_Vuelto = pago.Vuelto,
                        PAG_Fecha = ahora,
                    });

                db.Ventas.Add(venta);
                await db.SaveChangesAsync(ct);

                // 7. Historial de stock con el número de comprobante (recién se conoce tras el primer guardado).
                foreach (var mov in movimientos)
                    mov.MOV_Referencia = Venta.FormatearComprobante(venta.VEN_ID);
                db.MovimientosStock.AddRange(movimientos);
                await db.SaveChangesAsync(ct);

                await tx.CommitAsync(ct);

                return ResultadoVenta.Ok(venta.VEN_ID, calculo);
            }
            catch
            {
                // Rollback explícito y re-lanzamos: la UI informa el error técnico al usuario.
                await RollbackSeguroAsync(tx);
                throw;
            }
        }

        /// <summary>Validaciones previas a abrir la transacción. Interno para poder probarlo (proyecto Pruebas).</summary>
        internal static string? ValidarSolicitud(SolicitudVenta s)
        {
            if (s.Items == null || s.Items.Count == 0)
                return "El carrito está vacío.";
            if (s.Items.Any(i => i.Cantidad <= 0))
                return "Todas las cantidades deben ser mayores a cero.";
            if (ValidarPagos(s.Pagos) is string errorPagos)
                return errorPagos;
            if (s.PorcentajeDescuento < 0 || s.PorcentajeDescuento > ConfiguracionVentas.DescuentoMaximoPorcentaje)
                return $"El descuento debe estar entre 0 % y {ConfiguracionVentas.DescuentoMaximoPorcentaje:0.##} %.";
            return null;
        }

        /// <summary>Un pago por el total, o dos con medios distintos: el importe del primero y el segundo por lo que falta.</summary>
        private static string? ValidarPagos(IReadOnlyList<PagoSolicitud> pagos)
        {
            if (pagos.Count == 0 || pagos.Any(p => p.MetodoPagoId <= 0))
                return "Seleccione un medio de pago.";
            if (pagos.Count > 2)
                return "Una venta admite hasta dos medios de pago.";
            if (pagos.Count == 2 && pagos[0].MetodoPagoId == pagos[1].MetodoPagoId)
                return "Los dos medios de pago tienen que ser distintos.";
            if (pagos[^1].Importe != null || (pagos.Count == 2 && pagos[0].Importe is not > 0m))
                return "Indique cuánto se paga con el primer medio.";
            return null;
        }

        #endregion

        #region Anular venta

        /// <summary>
        /// Qué pasaría al anular la venta, para avisarlo antes de confirmar. No bloquea nada:
        /// <see cref="AnularVentaAsync"/> vuelve a evaluarlo con la caja bloqueada.
        /// </summary>
        public async Task<VistaPreviaAnulacion> PrevisualizarAnulacionAsync(int ventaId, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir("AnularVenta");
            await using var db = new Libreria();
            var abierta = await db.Cajas.AsNoTracking().FirstOrDefaultAsync(c => c.CAJ_Estado == EstadoCaja.Abierta, ct);
            return await EvaluarAnulacionAsync(db, ventaId, abierta, ct);
        }

        /// <summary>
        /// Regla del reintegro. Si la venta es de la caja abierta, sale de su arqueo y no hay reintegro. Si es de otra
        /// caja (o anterior al control de caja), el efectivo cobrado sale de la abierta. En los dos casos la caja
        /// abierta tiene que tener ese efectivo.
        /// </summary>
        private static async Task<VistaPreviaAnulacion> EvaluarAnulacionAsync(Libreria db, int ventaId, Caja? abierta, CancellationToken ct)
        {
            static VistaPreviaAnulacion Impedir(string motivo) => new(0m, null, motivo);

            var venta = await db.Ventas.AsNoTracking()
                .Where(v => v.VEN_ID == ventaId)
                .Select(v => new
                {
                    v.VEN_Anulada,
                    v.CAJ_ID,
                    TieneDevoluciones = v.VEN_Devoluciones.Any(d => !d.DEV_Anulada),
                    Pagos = v.VEN_Pagos.OrderBy(p => p.PAG_ID)
                        .Select(p => new { p.PAG_Monto, p.PAG_MetodoPago.MP_Nombre, p.PAG_MetodoPago.MP_Tipo }).ToList(),
                })
                .FirstOrDefaultAsync(ct);
            if (venta == null) return Impedir("La venta no existe.");
            if (venta.VEN_Anulada) return Impedir("La venta ya estaba anulada.");
            if (venta.TieneDevoluciones)
                return Impedir("La venta tiene devoluciones. Devolvé lo que queda en lugar de anularla.");

            decimal efectivo = venta.Pagos.Where(p => p.MP_Tipo == TipoMedioPago.Efectivo).Sum(p => p.PAG_Monto);
            var otros = venta.Pagos.Where(p => p.MP_Tipo is not (TipoMedioPago.Efectivo or TipoMedioPago.CuentaCorriente)).ToList();
            VistaPreviaAnulacion Permitir(decimal reintegro, int? cajaId) => new(reintegro, cajaId, null)
            {
                PorOtrosMedios = otros.Sum(p => p.PAG_Monto),
                OtrosMedios = string.Join(" + ", otros.Select(p => p.MP_Nombre)),
                ACuentaCorriente = venta.Pagos.Where(p => p.MP_Tipo == TipoMedioPago.CuentaCorriente).Sum(p => p.PAG_Monto),
            };
            if (efectivo <= 0) return Permitir(0m, null);

            if (abierta == null)
                return Impedir("Para devolver el efectivo de esta venta hace falta una caja abierta.");
            if (await Controladora.CajaService.EfectivoDisponibleAsync(db, abierta, ct) < efectivo)
                return Impedir($"La caja abierta no tiene efectivo suficiente para reintegrar {efectivo:C2}.");

            return venta.CAJ_ID == abierta.CAJ_ID
                ? Permitir(0m, null)
                : Permitir(efectivo, abierta.CAJ_ID);
        }

        /// <summary>
        /// Anula una venta (baja lógica) y devuelve al stock las unidades vendidas, todo en una transacción.
        /// Si se cobró en efectivo en otra caja, el dinero sale de la caja abierta (<see cref="Venta.CAJ_ReintegroID"/>)
        /// y el arqueo ya cerrado no cambia.
        /// La venta no se borra: queda en el historial con fecha, motivo y usuario de la anulación (auditoría).
        /// </summary>
        public async Task<ResultadoVenta> AnularVentaAsync(int ventaId, string motivo, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir("AnularVenta");
            string usuario = UsuarioDeSesion();

            motivo = motivo?.Trim() ?? string.Empty;
            if (motivo.Length < 5)
                return ResultadoVenta.Error("Indique un motivo de anulación (al menos 5 caracteres).");
            if (motivo.Length > 250)
                motivo = motivo[..250];

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            try
            {
                // Mismo orden de bloqueo que la venta: caja, venta, libros. Con la caja bloqueada no se puede cerrar ni
                // gastar su efectivo en otra anulación hasta terminar esta. La venta se bloquea aparte porque puede no
                // haber caja abierta, y mientras tanto no se tiene que registrar una devolución.
                var abierta = await Controladora.CajaService.BloquearCajaAbiertaAsync(db, ct);
                await DevolucionesService.BloquearVentaAsync(db, ventaId, ct);
                var evaluacion = await EvaluarAnulacionAsync(db, ventaId, abierta, ct);
                if (evaluacion.Impedimento != null)
                    return await FallarAsync(tx, evaluacion.Impedimento);

                // UPDATE condicional: si dos usuarios anulan la misma venta a la vez, sólo uno afecta la fila,
                // y por lo tanto el stock se repone una única vez.
                int filas = await db.Ventas
                    .Where(v => v.VEN_ID == ventaId && !v.VEN_Anulada)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(v => v.VEN_Anulada, true)
                        .SetProperty(v => v.CAJ_ReintegroID, evaluacion.CajaId)
                        .SetProperty(v => v.VEN_FechaAnulacion, DateTime.Now)
                        .SetProperty(v => v.VEN_MotivoAnulacion, motivo)
                        .SetProperty(v => v.VEN_UsuarioAnulacion, usuario), ct);

                if (filas == 0)
                {
                    bool existe = await db.Ventas.AnyAsync(v => v.VEN_ID == ventaId, ct);
                    return await FallarAsync(tx, existe ? "La venta ya estaba anulada." : "La venta no existe.");
                }

                var detalles = await db.DetallesVenta.AsNoTracking()
                    .Where(d => d.VEN_ID == ventaId)
                    .GroupBy(d => d.LIB_ID)
                    .Select(g => new { LibroId = g.Key, Cantidad = g.Sum(d => d.DV_Cantidad) })
                    .ToListAsync(ct);

                // Mismo orden de libros que la venta y las recepciones, para no cruzarse con otra operación.
                foreach (var d in detalles.OrderBy(d => d.LibroId))
                {
                    var mov = await RegistroStock.AplicarAsync(db, d.LibroId, d.Cantidad, TipoMovimientoStock.AnulacionVenta,
                        usuario, motivo: "Anulación de venta", observacion: motivo,
                        referencia: Venta.FormatearComprobante(ventaId), ct: ct);
                    if (mov != null)
                        db.MovimientosStock.Add(mov);
                }

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return ResultadoVenta.Anulada(ventaId, evaluacion);
            }
            catch
            {
                await RollbackSeguroAsync(tx);
                throw;
            }
        }

        #endregion

        #region Helpers transaccionales

        /// <summary>Quién opera sale de la sesión, nunca de lo que mande la pantalla.</summary>
        private static string UsuarioDeSesion() =>
            Sesion.Instancia.Usuario?.USU_Nombre ?? throw new AccesoDenegadoException("sesión iniciada");

        private static async Task<ResultadoVenta> FallarAsync(IDbContextTransaction tx, string mensaje)
        {
            await RollbackSeguroAsync(tx);
            return ResultadoVenta.Error(mensaje);
        }

        /// <summary>Rollback que nunca tapa la excepción original (si la conexión ya se cayó, el rollback también falla).</summary>
        private static async Task RollbackSeguroAsync(IDbContextTransaction tx)
        {
            try { await tx.RollbackAsync(CancellationToken.None); }
            catch { /* la transacción se descarta igual al hacer Dispose */ }
        }

        #endregion
    }
}
