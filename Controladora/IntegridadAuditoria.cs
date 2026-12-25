using System.Buffers.Binary;
using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;

namespace Controladora
{
    /// <summary>
    /// Detecta los registros de auditoría que alguien cambió o borró directamente en la base. Cada registro recibe un sello con la huella de
    /// su contenido y un código que incluye el del sello anterior. Se sella aparte de las operaciones, para que ninguna espere a otra.
    /// Es una detección, no un impedimento: los límites están en docs/SEGURIDAD.md.
    /// </summary>
    public static class IntegridadAuditoria
    {
        private const int Lote = 1000;
        private static readonly TimeSpan EsperaAlVerificar = TimeSpan.FromSeconds(30);

        #region Qué se sella

        /// <summary>Un registro ya leído: de <paramref name="Contenido"/> sale su huella y <paramref name="Resumen"/> es para mostrarlo.</summary>
        private sealed record Registro(int Id, string Contenido, string Resumen);

        private abstract class Fuente
        {
            public required string Tabla { get; init; }
            public required string Titulo { get; init; }
            public abstract Task<List<Registro>> SinSellarAsync(Libreria db, int maximo, CancellationToken ct);
            public abstract IAsyncEnumerable<Registro> Todos(Libreria db);
        }

        private sealed class Fuente<T> : Fuente where T : class
        {
            public required Func<T, Registro> Leer { get; init; }
            public required string Clave { get; init; }
            /// <summary>Los que ya no van a cambiar. Por defecto, todos.</summary>
            public Func<IQueryable<T>, IQueryable<T>> Terminados { get; init; } = q => q;

            public override async Task<List<Registro>> SinSellarAsync(Libreria db, int maximo, CancellationToken ct)
            {
                // READPAST: lo que otra caja está guardando en este momento no se espera, se sella la próxima vez.
                string sql = "SELECT * FROM [" + Tabla + "] WITH (READPAST)";
                string tabla = Tabla, clave = Clave;
                var filas = await Terminados(db.Set<T>().FromSqlRaw(sql).AsNoTracking())
                    .Where(x => !db.SellosAuditoria.Any(s => s.SEL_Tabla == tabla && s.SEL_RegistroId == EF.Property<int>(x, clave)))
                    .OrderBy(x => EF.Property<int>(x, clave)).Take(maximo).ToListAsync(ct);
                return filas.Select(Leer).ToList();
            }

            public override async IAsyncEnumerable<Registro> Todos(Libreria db)
            {
                await foreach (var fila in db.Set<T>().AsNoTracking().AsAsyncEnumerable()) yield return Leer(fila);
            }
        }

        // El contenido enumera los campos uno por uno: agregar una columna a la tabla no invalida los sellos que ya existen.
        // No cambiar el orden ni quitar campos: todo lo sellado pasaría a figurar como modificado.
        private static readonly Fuente[] Fuentes =
        [
            new Fuente<AuditoriaLibro>
            {
                Tabla = nameof(Libreria.AuditoriaLibros), Titulo = "Cambios de libros", Clave = nameof(AuditoriaLibro.AUL_ID),
                Leer = a => new(a.AUL_ID, Canonico(a.LIB_ID, a.AUL_Fecha, a.AUL_Usuario, a.AUL_Operacion, a.AUL_Campo, a.AUL_ValorAnterior, a.AUL_ValorNuevo, a.AUL_Lote, a.AUL_Referencia),
                    Resumen(a.AUL_Fecha, a.AUL_Usuario, a.AUL_Campo, $"{a.AUL_ValorAnterior ?? "—"} → {a.AUL_ValorNuevo ?? "—"}")),
            },
            new Fuente<AuditoriaFicha>
            {
                Tabla = nameof(Libreria.AuditoriaFichas), Titulo = "Cambios de clientes y proveedores", Clave = nameof(AuditoriaFicha.AUF_ID),
                Leer = a => new(a.AUF_ID, Canonico(a.CLI_ID, a.PROV_ID, a.AUF_Fecha, a.AUF_Usuario, a.AUF_Operacion, a.AUF_Campo, a.AUF_ValorAnterior, a.AUF_ValorNuevo, a.AUF_Lote),
                    Resumen(a.AUF_Fecha, a.AUF_Usuario, a.AUF_Campo, $"{a.AUF_ValorAnterior ?? "—"} → {a.AUF_ValorNuevo ?? "—"}")),
            },
            new Fuente<AuditoriaPermiso>
            {
                Tabla = nameof(Libreria.AuditoriaPermisos), Titulo = "Cambios de usuarios y permisos", Clave = nameof(AuditoriaPermiso.AUP_ID),
                Leer = a => new(a.AUP_ID, Canonico(a.AUP_Tipo, a.AUP_RegistroId, a.AUP_Nombre, a.AUP_Fecha, a.AUP_Usuario, a.AUP_Operacion, a.AUP_Campo, a.AUP_ElementoId, a.AUP_ValorAnterior, a.AUP_ValorNuevo, a.AUP_Lote),
                    Resumen(a.AUP_Fecha, a.AUP_Usuario, a.AUP_Nombre, a.AUP_Campo, $"{a.AUP_ValorAnterior ?? "—"} → {a.AUP_ValorNuevo ?? "—"}")),
            },
            new Fuente<AuditoriaSeguridad>
            {
                Tabla = nameof(Libreria.AuditoriaSeguridad), Titulo = "Eventos de seguridad", Clave = nameof(AuditoriaSeguridad.AUD_ID),
                Leer = a => new(a.AUD_ID, Canonico(a.AUD_Fecha, a.AUD_Usuario, a.AUD_Evento, a.AUD_Detalle, a.AUD_Equipo, a.AUD_Codigo),
                    Resumen(a.AUD_Fecha, a.AUD_Usuario, a.AUD_Evento, a.AUD_Detalle)),
            },
            new Fuente<MovimientoStock>
            {
                Tabla = nameof(Libreria.MovimientosStock), Titulo = "Movimientos de stock", Clave = nameof(MovimientoStock.MOV_ID),
                Leer = m => new(m.MOV_ID, Canonico(m.LIB_ID, m.MOV_Fecha, m.MOV_Tipo, m.MOV_Cantidad, m.MOV_StockAnterior, m.MOV_StockResultante, m.MOV_Motivo, m.MOV_Observacion, m.MOV_Usuario, m.MOV_Referencia),
                    Resumen(m.MOV_Fecha, m.MOV_Usuario, TipoMovimientoStock.Descripcion(m.MOV_Tipo), $"stock {m.MOV_StockAnterior} → {m.MOV_StockResultante}", m.MOV_Referencia)),
            },
            new Fuente<AuditoriaSesion>
            {
                Tabla = nameof(Libreria.AuditoriaSesiones), Titulo = "Sesiones", Clave = nameof(AuditoriaSesion.AS_ID),
                Terminados = q => q.Where(s => !s.AS_SesionActiva),   // la abierta todavía tiene que recibir su cierre
                Leer = s => new(s.AS_ID, Canonico(s.AS_USU_ID, s.AS_FechaHoraLogin, s.AS_FechaHoraLogout, s.AS_TipoLogout, s.AS_SesionActiva, s.AS_TiempoSesion),
                    Resumen(s.AS_FechaHoraLogin, null, s.AS_SesionActiva ? "Sesión activa" : s.AS_TipoLogout)),
            },
        ];

        private static string Resumen(DateTime fecha, params string?[] partes) =>
            string.Join(" · ", partes.Where(p => !string.IsNullOrWhiteSpace(p)).Prepend(fecha.ToString("dd/MM/yyyy HH:mm")));

        /// <summary>Los campos en un solo texto, cada uno con su largo adelante: dos contenidos distintos nunca dan el mismo.</summary>
        internal static string Canonico(params object?[] campos)
        {
            var sb = new StringBuilder();
            foreach (var campo in campos)
            {
                var texto = campo switch
                {
                    null => null,
                    DateTime f => f.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture),
                    IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                    _ => campo.ToString(),
                };
                if (texto == null) sb.Append("-;");
                else sb.Append(texto.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(texto).Append(';');
            }
            return sb.ToString();
        }

        #endregion

        #region Sellar

        private static byte[] Huella(Registro r) => SHA256.HashData(Encoding.UTF8.GetBytes(r.Contenido));

        private static byte[] Codigo(byte[] anterior, SelloAuditoria s) =>
            SHA256.HashData([.. anterior, .. Encoding.UTF8.GetBytes(Canonico(s.SEL_ID, s.SEL_Tabla, s.SEL_RegistroId, s.SEL_Fecha)), .. s.SEL_Huella]);

        /// <summary>Un solo puesto sella o verifica por vez. No toma ninguna de las tablas que usan las ventas.</summary>
        private static async Task<bool> TomarTurnoAsync(Libreria db, TimeSpan espera, CancellationToken ct)
        {
            var resultado = new SqlParameter("@r", SqlDbType.Int) { Direction = ParameterDirection.Output };
            await db.Database.ExecuteSqlRawAsync(
                "EXEC @r = sp_getapplock @Resource = N'Scriptum.SellosAuditoria', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = @espera",
                [resultado, new SqlParameter("@espera", (int)espera.TotalMilliseconds)], ct);
            return (int)resultado.Value >= 0;
        }

        /// <summary>Sella lo que falte y devuelve cuántos registros selló. Si otra PC está sellando, lo deja para la próxima.</summary>
        public static Task<int> SellarAsync(CancellationToken ct = default) => SellarAsync(TimeSpan.Zero, ct);

        private static async Task<int> SellarAsync(TimeSpan espera, CancellationToken ct)
        {
            int total = 0;
            while (true)
            {
                await using var db = new Libreria();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                if (!await TomarTurnoAsync(db, espera, ct)) return total;

                var ultimo = await db.SellosAuditoria.AsNoTracking().OrderByDescending(s => s.SEL_ID).FirstOrDefaultAsync(ct);
                bool marcaVigente = await MarcaVigenteAsync(db, ct);
                int nuevos = 0;
                foreach (var fuente in Fuentes)
                {
                    if (nuevos >= Lote) break;
                    foreach (var registro in await fuente.SinSellarAsync(db, Lote - nuevos, ct))
                    {
                        var sello = new SelloAuditoria
                        {
                            SEL_ID = (ultimo?.SEL_ID ?? 0) + 1,
                            SEL_Tabla = fuente.Tabla,
                            SEL_RegistroId = registro.Id,
                            SEL_Fecha = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified),
                            SEL_Huella = Huella(registro),
                        };
                        sello.SEL_Codigo = Codigo(ultimo?.SEL_Codigo ?? new byte[32], sello);
                        db.SellosAuditoria.Add(sello);
                        ultimo = sello;
                        nuevos++;
                    }
                }
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                if (marcaVigente && ultimo != null) GuardarMarca(ultimo);
                total += nuevos;
                if (nuevos < Lote) return total;
            }
        }

        private static int sellando;

        /// <summary>Para el reloj del menú, la salida y los resguardos. Nunca interrumpe: si falla, se sella la próxima vez.</summary>
        public static async Task SellarSinInterrumpirAsync()
        {
            if (Interlocked.Exchange(ref sellando, 1) == 1) return;
            try { await SellarAsync(); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"No se pudo sellar la auditoría: {ex.Message}"); }
            finally { Interlocked.Exchange(ref sellando, 0); }
        }

        #endregion

        #region Marca de esta PC

        /// <summary>El último sello que vio esta PC. Delata que borraron los últimos registros o que rehicieron toda la cadena.</summary>
        private sealed record Marca(int Numero, string Codigo, DateTime Fecha);

        internal static string RutaMarca { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Scriptum", $"sello-{NombreServidorYBase()}.json");

        private static string NombreServidorYBase()
        {
            var cadena = new SqlConnectionStringBuilder(ConfigurationHelper.GetConnectionString("DefaultConnection"));
            return string.Concat($"{cadena.DataSource}-{cadena.InitialCatalog}".Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        }

        private static Marca? LeerMarca()
        {
            try { return File.Exists(RutaMarca) ? JsonSerializer.Deserialize<Marca>(File.ReadAllText(RutaMarca)) : null; }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException) { return null; }
        }

        private static void GuardarMarca(SelloAuditoria sello)
        {
            var codigo = Convert.ToHexString(sello.SEL_Codigo);
            if (LeerMarca() is { } actual && actual.Numero == sello.SEL_ID && actual.Codigo == codigo) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(RutaMarca)!);
                // Se arma aparte y se reemplaza de una vez: un corte no deja el archivo por la mitad.
                var nueva = $"{RutaMarca}.{Environment.ProcessId}.tmp";
                File.WriteAllText(nueva, JsonSerializer.Serialize(new Marca(sello.SEL_ID, codigo, DateTime.Now)));
                File.Move(nueva, RutaMarca, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo guardar la marca de los sellos: {ex.Message}");
            }
        }

        /// <summary>
        /// False si el sello que vio esta PC ya no está o cambió, y ninguna restauración posterior lo explica. En ese caso la marca no se
        /// toca: es la prueba.
        /// </summary>
        private static async Task<bool> MarcaVigenteAsync(Libreria db, CancellationToken ct)
        {
            if (LeerMarca() is not { } marca) return true;
            var codigo = await db.SellosAuditoria.AsNoTracking().Where(s => s.SEL_ID == marca.Numero).Select(s => s.SEL_Codigo).FirstOrDefaultAsync(ct);
            return codigo != null && Convert.ToHexString(codigo) == marca.Codigo
                || await db.AuditoriaSeguridad.AnyAsync(e => e.AUD_Evento == BitacoraSeguridad.BaseRestaurada && e.AUD_Fecha >= marca.Fecha, ct);
        }

        #endregion

        #region Verificar

        /// <summary>Sella lo pendiente, comprueba todos los registros contra sus sellos y deja constancia del resultado.</summary>
        public static async Task<IntegridadAuditoriaDTO> VerificarAsync(CancellationToken ct = default)
        {
            PermisoService.Instancia.Exigir(AuditoriaService.PermisoVer);
            await SellarAsync(EsperaAlVerificar, ct);

            var resultado = new IntegridadAuditoriaDTO();
            await using (var db = new Libreria())
            {
                db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                if (!await TomarTurnoAsync(db, EsperaAlVerificar, ct))
                    throw new ReglaNegocioException("Otra PC está revisando la auditoría. Intente de nuevo en un momento.");

                var sellos = await db.SellosAuditoria.AsNoTracking().OrderBy(s => s.SEL_ID).ToListAsync(ct);
                resultado.Revisados = sellos.Count;
                resultado.ProtegidoDesde = sellos.FirstOrDefault()?.SEL_Fecha;

                foreach (var fuente in Fuentes)
                {
                    var pendientes = sellos.Where(s => s.SEL_Tabla == fuente.Tabla).ToDictionary(s => s.SEL_RegistroId);
                    await foreach (var registro in fuente.Todos(db).WithCancellation(ct))
                        if (pendientes.Remove(registro.Id, out var sello) && !Huella(registro).AsSpan().SequenceEqual(sello.SEL_Huella))
                            Informar(fuente.Titulo, registro.Id, "Modificado después de sellarse", $"Ahora dice: {registro.Resumen}");
                    foreach (var sello in pendientes.Values.OrderBy(s => s.SEL_ID))
                        Informar(fuente.Titulo, sello.SEL_RegistroId, "Borrado", $"Se había sellado el {sello.SEL_Fecha:dd/MM/yyyy HH:mm}");
                }

                RevisarCadena(sellos);
                if (!await MarcaVigenteAsync(db, ct))
                {
                    var marca = LeerMarca();
                    Informar("Sellos", marca?.Numero, "Falta o cambió el último sello que vio esta PC",
                        $"Lo vio el {marca?.Fecha:dd/MM/yyyy HH:mm}. Pudieron borrar los últimos registros o rehacer los sellos");
                }

                var restauracion = await db.AuditoriaSeguridad.AsNoTracking().Where(e => e.AUD_Evento == BitacoraSeguridad.BaseRestaurada)
                    .OrderByDescending(e => e.AUD_Fecha).FirstOrDefaultAsync(ct);
                if (restauracion != null)
                    resultado.Restauracion = $"La base se restauró desde un resguardo el {restauracion.AUD_Fecha:dd/MM/yyyy HH:mm} ({restauracion.AUD_Usuario ?? "—"}).";
            }

            var problemas = resultado.Problemas;
            BitacoraSeguridad.Registrar(BitacoraSeguridad.AuditoriaVerificada, $"{Cantidad(resultado.Revisados, "registro")} · " + (problemas.Count == 0
                ? "sin problemas"
                : $"{Cantidad(problemas.Count, "problema")}: " + string.Join("; ", problemas.Select(p => $"{p.Registro} n.º {p.Numero}: {char.ToLower(p.Problema[0]) + p.Problema[1..]}"))));
            return resultado;

            void Informar(string registro, int? numero, string problema, string detalle) =>
                resultado.Problemas.Add(new ProblemaIntegridadDTO { Registro = registro, Numero = numero, Problema = problema, Detalle = detalle });

            void RevisarCadena(List<SelloAuditoria> sellos)
            {
                int esperado = 1;
                var anterior = new byte[32];
                foreach (var sello in sellos)
                {
                    int faltan = sello.SEL_ID - esperado;
                    if (faltan > 0)
                        Informar("Sellos", esperado, faltan == 1 ? "Falta un sello" : $"Faltan {faltan} sellos", "Pudieron borrar un registro junto con su sello");
                    // Después de un salto no se conoce el código anterior: el sello siguiente no se puede comprobar.
                    else if (faltan < 0 || !Codigo(anterior, sello).AsSpan().SequenceEqual(sello.SEL_Codigo))
                        Informar("Sellos", sello.SEL_ID, "Sello alterado", $"{sello.SEL_Tabla} n.º {sello.SEL_RegistroId}");
                    esperado = sello.SEL_ID + 1;
                    anterior = sello.SEL_Codigo;
                }
            }
        }

        private static string Cantidad(int n, string singular) => $"{n} {singular}{(n == 1 ? "" : "s")}";

        #endregion
    }
}
