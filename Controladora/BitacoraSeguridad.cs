using Microsoft.EntityFrameworkCore;
using Modelo.Contexto;
using Modelo.Seguridad;

namespace Controladora
{
    /// <summary>
    /// Escribe en la tabla AuditoriaSeguridad sin perder eventos. Hay dos formas, según la operación:
    /// <see cref="Crear"/> cuando se cambian datos (el evento se guarda con el cambio, los dos o ninguno) y
    /// <see cref="Registrar"/> cuando no hay cambio o la auditoría no puede impedirlo (entrar al sistema, un resguardo).
    /// </summary>
    public static class BitacoraSeguridad
    {
        public const string LoginOk = "LOGIN_OK";
        public const string LoginFallido = "LOGIN_FALLIDO";
        public const string LoginRechazado = "LOGIN_RECHAZADO";
        public const string UsuarioBloqueado = "USUARIO_BLOQUEADO";
        public const string RecuperacionSolicitada = "RECUPERACION_SOLICITADA";
        public const string ClaveReseteada = "CLAVE_RESETEADA";
        public const string ClaveCambiada = "CLAVE_CAMBIADA";
        public const string UsuarioCreado = "USUARIO_CREADO";
        public const string UsuarioModificado = "USUARIO_MODIFICADO";
        public const string UsuarioDadoDeBaja = "USUARIO_BAJA";
        public const string UsuarioReactivado = "USUARIO_REACTIVADO";
        public const string UsuarioDesbloqueado = "USUARIO_DESBLOQUEADO";
        public const string GrupoCreado = "GRUPO_CREADO";
        public const string GrupoModificado = "GRUPO_MODIFICADO";
        public const string GrupoEliminado = "GRUPO_ELIMINADO";
        public const string ResguardoRealizado = "RESGUARDO_REALIZADO";
        public const string ResguardoVerificado = "RESGUARDO_VERIFICADO";
        public const string BaseRestaurada = "BASE_RESTAURADA";
        public const string MedioPagoCreado = "MEDIO_PAGO_CREADO";
        public const string MedioPagoModificado = "MEDIO_PAGO_MODIFICADO";
        public const string DatosExportados = "DATOS_EXPORTADOS";
        public const string DatosImpresos = "DATOS_IMPRESOS";
        public const string AuditoriaVerificada = "AUDITORIA_VERIFICADA";

        /// <summary>Evento para agregar al mismo contexto que el cambio, antes de guardar.</summary>
        /// <param name="usuario">Por defecto, el usuario logueado. En el login, el nombre que se tipeó.</param>
        public static AuditoriaSeguridad Crear(string evento, string? detalle = null, string? usuario = null) => new()
        {
            AUD_Fecha = DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified),   // la hora de esta PC, sin zona: así vuelve igual del archivo de espera
            AUD_Usuario = Recortar(usuario ?? Sesion.Instancia.Usuario?.USU_Nombre, 60),
            AUD_Evento = evento,
            AUD_Detalle = Recortar(detalle, 400),
            AUD_Equipo = Recortar(Environment.MachineName, 100),
        };

        /// <summary>Guarda el evento por separado. Si la base no lo acepta, espera en esta PC. Nunca interrumpe la operación.</summary>
        /// <param name="usuario">Por defecto, el usuario logueado. En el login, el nombre que se tipeó.</param>
        public static void Registrar(string evento, string? detalle = null, string? usuario = null)
        {
            var fila = Crear(evento, detalle, usuario);
            try
            {
                using var db = new Libreria();
                db.AuditoriaSeguridad.Add(fila);
                db.SaveChanges();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo auditar {evento}: {ex.Message}");
                EventosPendientes.Agregar(new(Guid.NewGuid(), fila.AUD_Fecha, fila.AUD_Usuario, fila.AUD_Evento, fila.AUD_Detalle, fila.AUD_Equipo));
                return;
            }
            CargarPendientes();   // la base volvió a aceptar eventos
        }

        /// <summary>
        /// Pasa a la base los eventos que esperan en esta PC, con su fecha, usuario y equipo originales. Devuelve cuántos siguen
        /// esperando. Se puede repetir o cortar en cualquier punto sin duplicar ninguno. Nunca interrumpe la operación.
        /// </summary>
        public static int CargarPendientes()
        {
            try
            {
                var pendientes = EventosPendientes.Leer();
                if (pendientes.Count == 0) return 0;

                var cargados = new HashSet<Guid>();
                try
                {
                    foreach (var p in pendientes)
                    {
                        Cargar(p);
                        cargados.Add(p.Codigo);
                    }
                }
                catch (Exception ex)
                {
                    // Si uno falla, fallarían todos: los que quedan esperan al próximo intento.
                    System.Diagnostics.Debug.WriteLine($"No se pudieron cargar los eventos en espera: {ex.Message}");
                }
                EventosPendientes.Quitar(cargados);
                return EventosPendientes.Contar();
            }
            catch (Exception ex) when (EventosPendientes.EsDeArchivo(ex))
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo leer el archivo de eventos en espera: {ex.Message}");
                return 0;
            }
        }

        private static void Cargar(EventoPendiente p)
        {
            using var db = new Libreria();
            // Puede estar ya: se cortó la carga antes de vaciar el archivo, o la base lo guardó en su momento y la respuesta no llegó.
            if (db.AuditoriaSeguridad.AsNoTracking().Any(a => a.AUD_Codigo == p.Codigo ||
                    (a.AUD_Codigo == null && a.AUD_Fecha == p.Fecha && a.AUD_Evento == p.Evento && a.AUD_Usuario == p.Usuario &&
                     a.AUD_Detalle == p.Detalle && a.AUD_Equipo == p.Equipo)))
                return;

            db.AuditoriaSeguridad.Add(new AuditoriaSeguridad
            {
                AUD_Codigo = p.Codigo,
                AUD_Fecha = p.Fecha,
                AUD_Usuario = Recortar(p.Usuario, 60),
                AUD_Evento = Recortar(p.Evento, 40)!,
                AUD_Detalle = Recortar(p.Detalle, 400),
                AUD_Equipo = Recortar(p.Equipo, 100),
            });
            db.SaveChanges();
        }

        private static string? Recortar(string? texto, int largo) =>
            texto == null || texto.Length <= largo ? texto : texto[..largo];
    }
}
