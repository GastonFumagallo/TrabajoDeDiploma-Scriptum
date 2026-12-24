using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Modelo;
using Modelo.Contexto;
using System;
using System.Collections.Generic;
using System.Text;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Lógica del inventario: consultas para el panel de control, ajustes manuales auditados y
    /// parámetros de reposición. Cada método usa su propio DbContext de vida corta; las lecturas
    /// son proyecciones a DTO con AsNoTracking (una sola consulta SQL, sin N+1).
    /// </summary>
    public sealed class InventarioService
    {
        private static readonly Lazy<InventarioService> instancia = new(() => new InventarioService());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static InventarioService Instancia => instancia.Value;
        private InventarioService() { }

        /// <summary>Sección de Inventario: sin ella no se ve nada del módulo.</summary>
        public const string Formulario = "FrmGestionarInventario";
        public const string PermisoAjustar = "AjustarStock";
        public const string AvisoSinStock = "Estuvo sin stock: puede quedar corto.";
        private const string ParametrosIncoherentes =
            "Los valores deben cumplir: 0 ≤ mínimo ≤ punto de reposición ≤ óptimo, y el óptimo debe ser mayor a 0.";

        #region Consultas

        /// <summary>Productos del inventario con estado, proveedor habitual y unidades ya pedidas. Ordena los más urgentes primero.</summary>
        /// <param name="excluirOrdenId">Orden cuyas unidades no se cuentan como pedidas (la que se está editando).</param>
        public async Task<List<ProductoInventarioDTO>> ObtenerInventarioAsync(FiltroInventario filtro, int? excluirOrdenId = null,
            CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var query = db.Libros.AsNoTracking().Where(l => l.LIB_Activo);   // los libros dados de baja no se gestionan

            if (!string.IsNullOrWhiteSpace(filtro.Texto))
            {
                string texto = filtro.Texto.Trim();
                string? isbn = Libro.NormalizarISBN(texto);
                query = query.Where(l => l.LIB_Titulo.Contains(texto)
                                      || l.LIB_Autor.Contains(texto)
                                      || l.LIB_Editorial.Contains(texto)
                                      || (isbn != null && l.LIB_ISBN != null && l.LIB_ISBN.Contains(isbn)));
            }

            if (filtro.GeneroId is int generoId)
                query = query.Where(l => l.GEN_ID == generoId);

            if (filtro.ProveedorId is int proveedorId)
                query = query.Where(l => l.LIB_Proveedores.Any(pl => pl.PROV_ID == proveedorId));

            query = filtro.Estado switch
            {
                FiltroEstadoStock.Agotados => query.Where(l => l.LIB_Stock <= 0),
                FiltroEstadoStock.BajoMinimo => query.Where(l => l.LIB_Stock <= l.LIB_StockMinimo),
                FiltroEstadoStock.RequierenReposicion or FiltroEstadoStock.FaltaPedir => query.Where(l => l.LIB_Stock <= l.LIB_PuntoReposicion),
                _ => query,
            };

            var productos = await query
                // Primero lo más urgente: agotados, críticos, a reponer, normales.
                .OrderBy(l => l.LIB_Stock <= 0 ? 0 : l.LIB_Stock <= l.LIB_StockMinimo ? 1 : l.LIB_Stock <= l.LIB_PuntoReposicion ? 2 : 3)
                .ThenBy(l => l.LIB_Titulo)
                .Select(l => new ProductoInventarioDTO
                {
                    LibroId = l.LIB_ID,
                    Codigo = l.LIB_ISBN,
                    Titulo = l.LIB_Titulo,
                    Autor = l.LIB_Autor,
                    Categoria = l.LIB_Genero.GEN_Nombre,
                    // Proveedor habitual: el marcado o, si no hay, el más barato (subconsulta, no N+1).
                    ProveedorHabitualId = l.LIB_Proveedores.Where(pl => pl.PL_Proveedor.PROV_Activo)
                        .OrderByDescending(pl => pl.PL_Habitual).ThenBy(pl => pl.PL_PrecioCompra).ThenBy(pl => pl.PROV_ID)
                        .Select(pl => (int?)pl.PROV_ID).FirstOrDefault(),
                    ProveedorHabitual = l.LIB_Proveedores.Where(pl => pl.PL_Proveedor.PROV_Activo)
                        .OrderByDescending(pl => pl.PL_Habitual).ThenBy(pl => pl.PL_PrecioCompra).ThenBy(pl => pl.PROV_ID)
                        .Select(pl => pl.PL_Proveedor.PROV_Empresa != "" ? pl.PL_Proveedor.PROV_Empresa : pl.PL_Proveedor.PER_Proveedor.PER_Nombre)
                        .FirstOrDefault(),
                    Stock = l.LIB_Stock,
                    StockMinimo = l.LIB_StockMinimo,
                    PuntoReposicion = l.LIB_PuntoReposicion,
                    StockOptimo = l.LIB_StockOptimo,
                    PrecioCosto = l.LIB_PrecioCosto,
                    PrecioVenta = l.LIB_PrecioVenta,
                })
                .ToListAsync(ct);

            var enPedido = await StockEnPedido.PorLibroAsync(db, libroIds: null, excluirOrdenId, ct);
            foreach (var p in productos) p.EnPedido = enPedido.GetValueOrDefault(p.LibroId);
            // Lo pedido se calcula en memoria, así que "falta pedir" se termina de filtrar acá.
            return filtro.Estado == FiltroEstadoStock.FaltaPedir ? productos.Where(p => p.CantidadSugerida > 0).ToList() : productos;
        }

        /// <summary>Indicadores de todo el catálogo, en una sola consulta agregada.</summary>
        public async Task<ResumenInventarioDTO> ObtenerResumenAsync(CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.Libros.AsNoTracking().Where(l => l.LIB_Activo)
                .GroupBy(_ => 1)
                .Select(g => new ResumenInventarioDTO
                {
                    Total = g.Count(),
                    Agotados = g.Count(l => l.LIB_Stock <= 0),
                    Criticos = g.Count(l => l.LIB_Stock > 0 && l.LIB_Stock <= l.LIB_StockMinimo),
                    AReponer = g.Count(l => l.LIB_Stock > l.LIB_StockMinimo && l.LIB_Stock <= l.LIB_PuntoReposicion),
                    Normales = g.Count(l => l.LIB_Stock > l.LIB_PuntoReposicion),
                    ValorCosto = g.Sum(l => (decimal?)(l.LIB_Stock * l.LIB_PrecioCosto)) ?? 0m,
                })
                .FirstOrDefaultAsync(ct) ?? new ResumenInventarioDTO();
        }

        public async Task<List<OpcionDTO>> ObtenerGenerosAsync(CancellationToken ct = default)
        {
            await using var db = new Libreria();
            return await db.Generos.AsNoTracking()
                .OrderBy(g => g.GEN_Nombre)
                .Select(g => new OpcionDTO(g.GEN_ID, g.GEN_Nombre))
                .ToListAsync(ct);
        }

        /// <summary>Proveedores asociados a un libro: primero el habitual, después del más barato al más caro.</summary>
        public async Task<List<ProveedorDeLibroDTO>> ObtenerProveedoresDeLibroAsync(int libroId, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var proveedores = await db.ProveedoresLibros.AsNoTracking()
                .Where(pl => pl.LIB_ID == libroId)
                .OrderByDescending(pl => pl.PL_Proveedor.PROV_Activo).ThenByDescending(pl => pl.PL_Habitual)
                .ThenBy(pl => pl.PL_PrecioCompra).ThenBy(pl => pl.PROV_ID)
                .Select(pl => new ProveedorDeLibroDTO
                {
                    Empresa = pl.PL_Proveedor.PROV_Empresa,
                    Contacto = pl.PL_Proveedor.PER_Proveedor.PER_Nombre,
                    Telefono = pl.PL_Proveedor.PER_Proveedor.PER_Telefono,
                    Email = pl.PL_Proveedor.PER_Proveedor.PER_Mail,
                    PrecioCompra = pl.PL_PrecioCompra,
                    Habitual = !pl.PL_Proveedor.PROV_Activo ? "Inactivo" : pl.PL_Habitual ? "Elegido" : "",
                })
                .ToListAsync(ct);
            if (proveedores.Count > 0 && proveedores[0].Habitual == "") proveedores[0].Habitual = "Por precio";
            return proveedores;
        }

        /// <summary>
        /// Libros con un proveedor marcado para los que otro proveedor activo es al menos 5 % más barato, con el mejor precio.
        /// Es sólo un aviso: menos que eso no justifica revisar el pedido.
        /// </summary>
        public async Task<List<MejorPrecioDTO>> ObtenerMasBaratosAsync(IEnumerable<int> libroIds, CancellationToken ct = default)
        {
            var ids = libroIds.Distinct().ToList();
            await using var db = new Libreria();
            return await (
                from h in db.ProveedoresLibros.AsNoTracking()
                where h.PL_Habitual && h.PL_Proveedor.PROV_Activo && ids.Contains(h.LIB_ID)
                from m in db.ProveedoresLibros
                    .Where(m => m.LIB_ID == h.LIB_ID && m.PL_Proveedor.PROV_Activo && m.PL_PrecioCompra <= h.PL_PrecioCompra * 0.95m)
                    .OrderBy(m => m.PL_PrecioCompra).ThenBy(m => m.PROV_ID).Take(1)
                orderby h.PL_Libro.LIB_Titulo
                select new MejorPrecioDTO(h.PL_Libro.LIB_Titulo,
                    m.PL_Proveedor.PROV_Empresa != "" ? m.PL_Proveedor.PROV_Empresa : m.PL_Proveedor.PER_Proveedor.PER_Nombre,
                    m.PL_PrecioCompra, h.PL_PrecioCompra)).ToListAsync(ct);
        }

        /// <summary>Historial de movimientos de un libro, del más reciente al más antiguo.</summary>
        public async Task<List<MovimientoStockDTO>> ObtenerMovimientosAsync(int libroId, int maximo = 500, CancellationToken ct = default)
        {
            await using var db = new Libreria();
            var movimientos = await db.MovimientosStock.AsNoTracking()
                .Where(m => m.LIB_ID == libroId)
                .OrderByDescending(m => m.MOV_Fecha).ThenByDescending(m => m.MOV_ID)
                .Take(maximo)
                .Select(m => new MovimientoStockDTO
                {
                    Fecha = m.MOV_Fecha,
                    Tipo = m.MOV_Tipo,
                    Cantidad = m.MOV_Cantidad,
                    StockAnterior = m.MOV_StockAnterior,
                    StockResultante = m.MOV_StockResultante,
                    Motivo = m.MOV_Motivo,
                    Observacion = m.MOV_Observacion,
                    Referencia = m.MOV_Referencia,
                    Usuario = m.MOV_Usuario,
                })
                .ToListAsync(ct);

            // La traducción del código a texto se hace en memoria (no es traducible a SQL).
            movimientos.ForEach(m => m.Tipo = TipoMovimientoStock.Descripcion(m.Tipo));
            return movimientos;
        }

        /// <summary>
        /// Compara los parámetros de cada libro activo con los que corresponden a sus ventas y al plazo de su proveedor habitual:
        /// el cargado en la ficha o, si falta, lo que tarda según sus entregas.
        /// Sólo lee. Los días contados son completos: las ventas de hoy no entran.
        /// </summary>
        public async Task<List<SugerenciaParametrosDTO>> SugerirParametrosAsync(CriterioReposicion criterio, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoAjustar);
            if (criterio.Error is string error) throw new ReglaNegocioException(error);

            DateTime hoy = DateTime.Today, desde = hoy.AddDays(-criterio.PeriodoDias);
            await using var db = new Libreria();

            var libros = await db.Libros.AsNoTracking().Where(l => l.LIB_Activo)
                .OrderBy(l => l.LIB_Titulo).ThenBy(l => l.LIB_ID)
                .Select(l => new
                {
                    l.LIB_ID, l.LIB_Titulo, l.LIB_Stock,
                    Actual = new ParametrosStock(l.LIB_StockMinimo, l.LIB_PuntoReposicion, l.LIB_StockOptimo),
                    // El mismo proveedor habitual que muestra el inventario.
                    Proveedor = l.LIB_Proveedores.Where(pl => pl.PL_Proveedor.PROV_Activo)
                        .OrderByDescending(pl => pl.PL_Habitual).ThenBy(pl => pl.PL_PrecioCompra).ThenBy(pl => pl.PROV_ID)
                        .Select(pl => new
                        {
                            Id = pl.PROV_ID,
                            Nombre = pl.PL_Proveedor.PROV_Empresa != "" ? pl.PL_Proveedor.PROV_Empresa : pl.PL_Proveedor.PER_Proveedor.PER_Nombre,
                            Plazo = pl.PL_Proveedor.PROV_PlazoEntregaDias,
                        })
                        .FirstOrDefault(),
                })
                .ToListAsync(ct);

            var vendidas = await db.DetallesVenta.AsNoTracking()
                .Where(d => !d.DV_Venta.VEN_Anulada && d.DV_Venta.VEN_Fecha >= desde && d.DV_Venta.VEN_Fecha < hoy)
                .GroupBy(d => d.LIB_ID)
                .Select(g => new { Libro = g.Key, Unidades = g.Sum(d => d.DV_Cantidad), Primera = g.Min(d => d.DV_Venta.VEN_Fecha) })
                .ToDictionaryAsync(x => x.Libro, ct);

            // Lo devuelto de esas mismas ventas, sin importar cuándo se devolvió.
            var devueltas = await db.DetallesDevolucion.AsNoTracking()
                .Where(d => !d.DDV_Devolucion.DEV_Anulada && !d.DDV_DetalleVenta.DV_Venta.VEN_Anulada
                         && d.DDV_DetalleVenta.DV_Venta.VEN_Fecha >= desde && d.DDV_DetalleVenta.DV_Venta.VEN_Fecha < hoy)
                .GroupBy(d => d.DDV_DetalleVenta.LIB_ID)
                .Select(g => new { Libro = g.Key, Unidades = g.Sum(d => d.DDV_Cantidad) })
                .ToDictionaryAsync(x => x.Libro, x => x.Unidades, ct);

            // Libros que entraron al catálogo dentro del período: su primer movimiento es posterior al inicio y partió de cero.
            // Si ya tenía stock, el libro es anterior al historial.
            var ingresos = await db.MovimientosStock.AsNoTracking()
                .Where(m => m.MOV_Fecha >= desde && m.MOV_StockAnterior <= 0
                         && !db.MovimientosStock.Any(o => o.LIB_ID == m.LIB_ID && o.MOV_ID < m.MOV_ID))
                .Select(m => new { m.LIB_ID, m.MOV_Fecha })
                .ToDictionaryAsync(x => x.LIB_ID, x => x.MOV_Fecha, ct);

            // Quedó en cero en el período, o venía en cero y volvió a tener (el primer ingreso de un libro no es una falta).
            var sinStock = (await db.MovimientosStock.AsNoTracking()
                .Where(m => m.MOV_Fecha >= desde && (m.MOV_StockResultante <= 0
                         || m.MOV_StockAnterior <= 0 && db.MovimientosStock.Any(o => o.LIB_ID == m.LIB_ID && o.MOV_ID < m.MOV_ID)))
                .Select(m => m.LIB_ID).Distinct().ToListAsync(ct)).ToHashSet();

            var plazos = await PlazosProveedor.MedirAsync(db, ct: ct);

            return libros.Select(l =>
            {
                var venta = vendidas.GetValueOrDefault(l.LIB_ID);
                int netas = (venta?.Unidades ?? 0) - devueltas.GetValueOrDefault(l.LIB_ID);

                DateTime inicio = desde;
                if (ingresos.TryGetValue(l.LIB_ID, out var ingreso))
                    inicio = venta != null && venta.Primera < ingreso ? venta.Primera.Date : ingreso.Date;

                var plazo = l.Proveedor == null ? null : plazos.GetValueOrDefault(l.Proveedor.Id);
                var r = CalculadoraReposicion.Calcular(netas, (hoy - inicio).Days, l.Proveedor != null, l.Proveedor?.Plazo ?? plazo?.Dias, criterio);
                var s = new SugerenciaParametrosDTO
                {
                    LibroId = l.LIB_ID,
                    Titulo = l.LIB_Titulo,
                    Proveedor = l.Proveedor?.Nombre,
                    PlazoEntregaDias = l.Proveedor?.Plazo,
                    PlazoReal = plazo,
                    Vendidas = netas,
                    Actual = l.Actual,
                    Sugerido = r.Sugerido,
                };
                string avisos = $"{s.AvisoPlazo} {(l.LIB_Stock <= 0 || sinStock.Contains(l.LIB_ID) ? AvisoSinStock : null)}".Trim();
                s.Aviso = r.Motivo ?? (avisos == "" ? null : avisos);
                return s;
            }).ToList();
        }

        #endregion

        #region Operaciones

        /// <summary>
        /// Ajuste manual de stock (rotura, deterioro, devolución, conteo físico...). Exige motivo,
        /// valida que un egreso no deje stock negativo y registra el movimiento en el historial.
        /// </summary>
        public async Task<ResultadoOperacion> AjustarStockAsync(AjusteStockSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoAjustar);
            if (string.IsNullOrWhiteSpace(s.Motivo))
                return ResultadoOperacion.Error("Indique el motivo del ajuste.");
            if (s.Tipo == TipoAjusteStock.ConteoFisico ? s.Cantidad < 0 : s.Cantidad <= 0)
                return ResultadoOperacion.Error(s.Tipo == TipoAjusteStock.ConteoFisico
                    ? "El stock contado no puede ser negativo."
                    : "La cantidad debe ser mayor a cero.");

            string usuario = AuditoriaLibros.UsuarioActual;   // el de la sesión: la pantalla no lo elige
            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                if (!await db.Libros.AnyAsync(l => l.LIB_ID == s.LibroId, ct))
                    return await FallarAsync(tx, "El libro ya no existe.");

                MovimientoStock? mov = s.Tipo switch
                {
                    TipoAjusteStock.Ingreso => await RegistroStock.AplicarAsync(db, s.LibroId, s.Cantidad,
                        TipoMovimientoStock.AjusteIngreso, usuario, s.Motivo, s.Observacion, ct: ct),
                    TipoAjusteStock.Egreso => await RegistroStock.AplicarAsync(db, s.LibroId, -s.Cantidad,
                        TipoMovimientoStock.AjusteEgreso, usuario, s.Motivo, s.Observacion, ct: ct),
                    _ => await RegistroStock.FijarAsync(db, s.LibroId, s.Cantidad, usuario, s.Motivo, s.Observacion, ct),
                };

                if (mov == null)
                    return await FallarAsync(tx, s.Tipo == TipoAjusteStock.Egreso
                        ? "No hay stock suficiente para ese egreso."
                        : "El stock cambió mientras se hacía el ajuste (por ejemplo, por una venta). Revise y vuelva a intentar.");

                db.MovimientosStock.Add(mov);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return ResultadoOperacion.Ok(s.LibroId, $"Stock actualizado: {mov.MOV_StockAnterior} → {mov.MOV_StockResultante}.");
            }
            catch
            {
                await RollbackSeguroAsync(tx);
                throw;
            }
        }

        /// <summary>Actualiza mínimo, punto de reposición y óptimo, validando que sean coherentes.</summary>
        public async Task<ResultadoOperacion> ActualizarParametrosAsync(ParametrosStockSolicitud s, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoAjustar);
            var nuevo = new ParametrosStock(s.StockMinimo, s.PuntoReposicion, s.StockOptimo);
            if (!nuevo.EsValido) return ResultadoOperacion.Error(ParametrosIncoherentes);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                var actual = await db.Libros.AsNoTracking()
                    .Where(l => l.LIB_ID == s.LibroId)
                    .Select(l => new ParametrosStock(l.LIB_StockMinimo, l.LIB_PuntoReposicion, l.LIB_StockOptimo))
                    .FirstOrDefaultAsync(ct);
                if (actual == null)
                    return await FallarAsync(tx, "El libro ya no existe.");
                if (!await CambiarParametrosAsync(db, db.Libros, s.LibroId, actual, nuevo, ct))
                    return await FallarAsync(tx, "Otro usuario cambió los parámetros de este libro. Vuelva a intentar.");

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return ResultadoOperacion.Ok(s.LibroId);
            }
            catch
            {
                await RollbackSeguroAsync(tx);
                throw;
            }
        }

        /// <summary>
        /// Aplica los parámetros elegidos de la lista de sugerencias, todos juntos. Saltea, y nombra en el mensaje, los libros
        /// que otro usuario cambió o dio de baja después de abrir la lista.
        /// </summary>
        public async Task<ResultadoOperacion> AplicarParametrosAsync(IReadOnlyList<CambioParametros> cambios, CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(PermisoAjustar);
            if (cambios.Count == 0) return ResultadoOperacion.Error("Elija al menos un libro.");
            if (cambios.Any(c => !c.Nuevo.EsValido)) return ResultadoOperacion.Error(ParametrosIncoherentes);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                var salteados = new List<string>();
                foreach (var c in cambios.OrderBy(c => c.LibroId))   // siempre en el mismo orden, para no trabarse con una venta
                    if (!await CambiarParametrosAsync(db, db.Libros.Where(l => l.LIB_Activo), c.LibroId, c.Actual, c.Nuevo, ct))
                        salteados.Add(c.Titulo);

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);

                string aviso = AvisoSalteados(salteados);
                int aplicados = cambios.Count - salteados.Count;
                return aplicados == 0
                    ? ResultadoOperacion.Conflicto("No se actualizó ningún libro." + aviso)
                    : ResultadoOperacion.Ok(mensaje: (aplicados == 1 ? "Se actualizó 1 libro." : $"Se actualizaron {aplicados} libros.") + aviso);
            }
            catch
            {
                await RollbackSeguroAsync(tx);
                throw;
            }
        }

        /// <summary>Los libros que no se cambiaron, para agregar al resultado; vacío si no hubo ninguno.</summary>
        internal static string AvisoSalteados(IReadOnlyList<string> titulos)
        {
            const int maximo = 10;
            return titulos.Count == 0 ? string.Empty
                : "\n\nNo se tocaron, porque otro usuario los cambió o los dio de baja:\n"
                  + string.Join("\n", titulos.Take(maximo).Select(t => "• " + t))
                  + (titulos.Count > maximo ? $"\n…y {titulos.Count - maximo} más." : "");
        }

        /// <summary>Cambia los parámetros sólo si siguen siendo los que se leyeron, y agrega la auditoría al contexto. false si no se cambió.</summary>
        private static async Task<bool> CambiarParametrosAsync(Libreria db, IQueryable<Libro> libros, int libroId,
            ParametrosStock actual, ParametrosStock nuevo, CancellationToken ct)
        {
            int filasCambiadas = await libros
                .Where(l => l.LIB_ID == libroId && l.LIB_StockMinimo == actual.Minimo && l.LIB_PuntoReposicion == actual.Punto && l.LIB_StockOptimo == actual.Optimo)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(l => l.LIB_StockMinimo, nuevo.Minimo)
                    .SetProperty(l => l.LIB_PuntoReposicion, nuevo.Punto)
                    .SetProperty(l => l.LIB_StockOptimo, nuevo.Optimo), ct);
            if (filasCambiadas == 0) return false;

            var filas = AuditoriaLibros.Comparar(Campos(actual), Campos(nuevo),
                OperacionAuditoriaLibro.ParametrosStock, AuditoriaLibros.UsuarioActual, DateTime.Now);
            foreach (var f in filas) f.LIB_ID = libroId;
            db.AuditoriaLibros.AddRange(filas);
            return true;

            static Dictionary<string, string?> Campos(ParametrosStock p) => new()
            {
                ["Stock mínimo"] = p.Minimo.ToString(),
                ["Punto de reposición"] = p.Punto.ToString(),
                ["Stock óptimo"] = p.Optimo.ToString(),
            };
        }

        #endregion

        internal static async Task<ResultadoOperacion> FallarAsync(IDbContextTransaction tx, string mensaje)
        {
            await RollbackSeguroAsync(tx);
            return ResultadoOperacion.Error(mensaje);
        }

        /// <summary>Rollback que nunca tapa la excepción original.</summary>
        internal static async Task RollbackSeguroAsync(IDbContextTransaction tx)
        {
            try { await tx.RollbackAsync(CancellationToken.None); }
            catch { /* la transacción se descarta igual al hacer Dispose */ }
        }
    }
}
