using Modelo.Seguridad;

namespace Controladora
{
    /// <summary>
    /// Deja en la auditoría quién sacó datos del sistema: qué listado exportó o imprimió, cuántas filas y con qué filtros.
    /// Se llama cuando ya salieron. Si la base no acepta el evento, espera en la PC: nunca frena la exportación.
    /// </summary>
    public static class RegistroSalidas
    {
        /// <summary>El archivo ya se guardó en <paramref name="ruta"/>. Se anota en segundo plano, para no trabar la pantalla.</summary>
        public static Task ExportadoAsync(string listado, int filas, string ruta, string? filtros)
        {
            string? usuario = Sesion.Instancia.Usuario?.USU_Nombre;   // el de ahora: la sesión puede cerrarse mientras se guarda
            return Task.Run(() => BitacoraSeguridad.Registrar(BitacoraSeguridad.DatosExportados, Detalle(listado, filas, ruta, filtros), usuario));
        }

        /// <summary>El listado se mandó completo a la impresora.</summary>
        public static void Impreso(string listado, int filas, string? filtros) =>
            BitacoraSeguridad.Registrar(BitacoraSeguridad.DatosImpresos, Detalle(listado, filas, null, filtros));

        /// <summary>Los filtros van al final: si el texto no entra, se recortan ellos y no lo demás.</summary>
        internal static string Detalle(string listado, int filas, string? ruta, string? filtros)
        {
            string? formato = Path.GetExtension(ruta)?.ToLowerInvariant() switch
            {
                ".csv" => "CSV",
                ".xlsx" => "Excel",
                ".pdf" => "PDF",
                _ => null,
            };
            return string.Join(" · ", new[] { listado, filas == 1 ? "1 fila" : $"{filas} filas", formato, Path.GetFileName(ruta), filtros }
                .Where(p => !string.IsNullOrWhiteSpace(p)));
        }
    }
}
