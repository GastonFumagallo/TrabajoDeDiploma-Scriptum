using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Modelo;

namespace Controladora
{
    internal sealed record EventoPendiente(Guid Codigo, DateTime Fecha, string? Usuario, string Evento, string? Detalle, string? Equipo);

    /// <summary>
    /// Eventos de seguridad que la base no aceptó y esperan en un archivo de esta PC, uno por línea. El nombre de la base va en
    /// el del archivo: lo que quedó de una base de prueba no se carga en la real.
    /// </summary>
    internal static class EventosPendientes
    {
        private static readonly TimeSpan EsperaMaxima = TimeSpan.FromSeconds(5);

        public static string Ruta { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Scriptum", $"eventos-pendientes-{NombreBase()}.jsonl");

        /// <summary>Líneas que no se pudieron leer (por ejemplo, cortadas por un apagón): se apartan para no frenar a las demás.</summary>
        public static string RutaIlegibles => Ruta + ".ilegibles";

        // El archivo lo pueden usar a la vez varios hilos y varias ventanas de SCRIPTUM. Sólo se toma para leer o escribir, nunca mientras se consulta la base.
        private static readonly string NombreCandado =
            @"Local\Scriptum-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Ruta.ToUpperInvariant())))[..32];

        /// <summary>Devuelve false si tampoco se pudo escribir el archivo.</summary>
        public static bool Agregar(EventoPendiente evento)
        {
            try
            {
                return ConCandado(() =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);
                    // Empieza con un salto de línea: si la anterior quedó cortada, no arruina a ésta.
                    Escribir(Ruta, FileMode.Append, "\n" + JsonSerializer.Serialize(evento) + "\n");
                    return true;
                });
            }
            catch (Exception ex) when (EsDeArchivo(ex))
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo dejar en espera {evento.Evento}: {ex.Message}");
                return false;
            }
        }

        public static int Contar() => Leer().Count;

        /// <summary>Los eventos en espera, en el orden en que ocurrieron. Aparta las líneas ilegibles.</summary>
        public static IReadOnlyList<EventoPendiente> Leer()
        {
            if (!File.Exists(Ruta)) return [];
            return ConCandado(() =>
            {
                var (eventos, ilegibles) = LeerArchivo();
                if (ilegibles.Count > 0)
                {
                    Escribir(RutaIlegibles, FileMode.Append, string.Join("\n", ilegibles) + "\n");
                    Reescribir(eventos);
                }
                return eventos;
            });
        }

        public static void Quitar(IReadOnlySet<Guid> codigos)
        {
            if (codigos.Count == 0) return;
            ConCandado(() =>
            {
                // Se vuelve a leer: mientras se cargaban pudo llegar otro.
                Reescribir(LeerArchivo().Eventos.Where(e => !codigos.Contains(e.Codigo)).ToList());
                return true;
            });
        }

        public static bool EsDeArchivo(Exception ex) => ex is IOException or UnauthorizedAccessException or TimeoutException;

        private static (List<EventoPendiente> Eventos, List<string> Ilegibles) LeerArchivo()
        {
            var eventos = new List<EventoPendiente>();
            var ilegibles = new List<string>();
            if (!File.Exists(Ruta)) return (eventos, ilegibles);
            foreach (var linea in File.ReadAllLines(Ruta).Where(l => !string.IsNullOrWhiteSpace(l)))
            {
                EventoPendiente? evento = null;
                try { evento = JsonSerializer.Deserialize<EventoPendiente>(linea); }
                catch (JsonException) { }
                if (evento == null || evento.Codigo == Guid.Empty || string.IsNullOrEmpty(evento.Evento)) ilegibles.Add(linea);
                else eventos.Add(evento);
            }
            return (eventos, ilegibles);
        }

        private static void Reescribir(IReadOnlyCollection<EventoPendiente> eventos)
        {
            if (eventos.Count == 0)
            {
                File.Delete(Ruta);
                return;
            }
            // Se arma aparte y se reemplaza de una vez: un corte en el medio no deja el archivo por la mitad.
            var nuevo = Ruta + ".tmp";
            Escribir(nuevo, FileMode.Create, string.Concat(eventos.Select(e => JsonSerializer.Serialize(e) + "\n")));
            File.Move(nuevo, Ruta, overwrite: true);
        }

        private static void Escribir(string ruta, FileMode modo, string texto)
        {
            using var archivo = new FileStream(ruta, modo, FileAccess.Write, FileShare.Read);
            archivo.Write(Encoding.UTF8.GetBytes(texto));
            archivo.Flush(flushToDisk: true);
        }

        private static T ConCandado<T>(Func<T> accion)
        {
            using var candado = new Mutex(false, NombreCandado);
            try
            {
                if (!candado.WaitOne(EsperaMaxima)) throw new TimeoutException("El archivo de eventos en espera está ocupado.");
            }
            catch (AbandonedMutexException) { }   // otra ventana se cerró de golpe: el candado queda para ésta
            try { return accion(); }
            finally { candado.ReleaseMutex(); }
        }

        private static string NombreBase()
        {
            var nombre = new SqlConnectionStringBuilder(ConfigurationHelper.GetConnectionString("DefaultConnection")).InitialCatalog;
            return string.Concat(nombre.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        }
    }
}
