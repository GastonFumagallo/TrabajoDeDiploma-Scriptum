using Modelo;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Mail;
using System.Text;

namespace Servicios
{
    /// <summary>Datos que necesita el correo al proveedor, sea el pedido o un reclamo (independiente de EF).</summary>
    public sealed class SolicitudReposicionEmail
    {
        public string NumeroOrden { get; init; } = string.Empty;
        public string EmailProveedor { get; init; } = string.Empty;
        public string NombreProveedor { get; init; } = string.Empty;
        public string? Observaciones { get; init; }
        public IReadOnlyList<(string Titulo, string? Codigo, int Cantidad, int Recibido)> Items { get; init; } = Array.Empty<(string, string?, int, int)>();
        /// <summary>Ver <see cref="TipoEnvioOrden"/>.</summary>
        public string Tipo { get; init; } = TipoEnvioOrden.Pedido;
        /// <summary>Ya se le había mandado este pedido por correo.</summary>
        public bool EsReenvio { get; init; }
        public DateTime? FechaPrometida { get; init; }
        public int DiasAtraso { get; init; }
        public string? Nota { get; init; }
        public (string Nombre, byte[] Contenido)? Adjunto { get; init; }
    }

    public static class ServiciosOrdenReposicion
    {
        /// <summary>Cuánto se espera al servidor. SmtpClient.Timeout no sirve: sólo vale para el envío sincrónico.</summary>
        private static readonly TimeSpan LimiteEnvio = TimeSpan.FromSeconds(30);

        /// <summary>
        /// Envía al proveedor el pedido de reposición o el reclamo. Las credenciales SMTP se leen de configuración
        /// (ver <see cref="ConfiguracionSmtp"/>); nunca deben estar en el código.
        /// Devuelve null si se envió, o un mensaje de error apto para el usuario.
        /// </summary>
        public static async Task<string?> EnviarSolicitudReposicionAsync(SolicitudReposicionEmail solicitud, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(solicitud.EmailProveedor))
                return "El proveedor no tiene un email cargado.";

            using var client = ConfiguracionSmtp.CrearCliente(out string remitente, out string? errorConfig);
            if (client == null)
                return errorConfig;

            try
            {
                using var mail = new MailMessage
                {
                    From = new MailAddress(remitente, ConfiguracionSmtp.NombreRemitente),
                    Subject = Asunto(solicitud),
                    Body = ArmarCuerpo(solicitud),
                    IsBodyHtml = true,
                };
                mail.To.Add(solicitud.EmailProveedor);
                if (solicitud.Adjunto is var (nombre, contenido))
                    mail.Attachments.Add(new Attachment(new MemoryStream(contenido), nombre, "application/pdf"));

                return await EnviarConLimiteAsync(client, mail, LimiteEnvio, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                return $"No se pudo enviar el correo: {ex.GetBaseException().Message}";
            }
        }

        internal static async Task<string?> EnviarConLimiteAsync(SmtpClient client, MailMessage mail, TimeSpan limite, CancellationToken ct)
        {
            using var tope = CancellationTokenSource.CreateLinkedTokenSource(ct);
            tope.CancelAfter(limite);
            try
            {
                // Cancelar no alcanza: mientras espera la confirmación final, SmtpClient queda bloqueado en una lectura que no
                // se interrumpe. Por eso va en otro hilo y a los fines del límite se deja de esperarlo.
                await Task.Run(() => client.SendMailAsync(mail, tope.Token), tope.Token).WaitAsync(tope.Token);
                return null;
            }
            catch (Exception) when (tope.IsCancellationRequested && !ct.IsCancellationRequested)
            {
                // Si se cortó esperando la confirmación, el servidor ya tenía el mensaje: no se puede asegurar que no salió.
                return $"El servidor de correo no respondió en {limite.TotalSeconds:N0} segundo{(limite.TotalSeconds == 1 ? "" : "s")}. " +
                       "El correo pudo haber salido igual: confirme con el proveedor antes de repetirlo.";
            }
        }

        internal static string Asunto(SolicitudReposicionEmail s) => (s.Tipo, s.EsReenvio) switch
        {
            (TipoEnvioOrden.Reclamo, _) => $"Reclamo de entrega {s.NumeroOrden}",
            (_, true) => $"Reenvío: solicitud de reposición {s.NumeroOrden}",
            _ => $"Solicitud de reposición {s.NumeroOrden}",
        } + " - Librería SCRIPTUM";

        internal static string ArmarCuerpo(SolicitudReposicionEmail s)
        {
            bool reclamo = s.Tipo == TipoEnvioOrden.Reclamo;
            // Si ya llegó una parte hay que decirlo: con las cantidades del pedido solas, el proveedor mandaría todo de nuevo.
            bool conRecibido = !reclamo && s.Items.Any(i => i.Recibido > 0);

            var filas = new StringBuilder("<tr>").Append(Celda("th", "Libro")).Append(Celda("th", "ISBN"));
            foreach (string titulo in reclamo ? ["Falta"] : conRecibido ? ["Cantidad", "Recibido", "Falta"] : new[] { "Cantidad" })
                filas.Append(Celda("th", titulo));
            filas.Append("</tr>");
            foreach (var item in s.Items)
            {
                int falta = Math.Max(0, item.Cantidad - item.Recibido);
                filas.Append("<tr>").Append(Celda("td", item.Titulo)).Append(Celda("td", item.Codigo ?? "-"));
                foreach (int cantidad in reclamo ? [falta] : conRecibido ? [item.Cantidad, item.Recibido, falta] : new[] { item.Cantidad })
                    filas.Append(Celda("td", cantidad.ToString(), ";text-align:right"));
                filas.Append("</tr>");
            }

            string encabezado = reclamo ? "Reclamo de entrega" : "Solicitud de reposición";
            string introduccion = reclamo
                ? $"Todavía no recibimos los siguientes libros. La entrega estaba prometida para el {s.FechaPrometida:dd/MM/yyyy}: lleva {s.DiasAtraso} {(s.DiasAtraso == 1 ? "día" : "días")} de atraso."
                : conRecibido ? $"Les {(s.EsReenvio ? "reenviamos" : "enviamos")} el pedido. Ya recibimos una parte: sólo esperamos lo que figura como «Falta»."
                : s.EsReenvio ? "Les reenviamos el pedido de los siguientes libros:"
                : "Necesitamos reponer stock de los siguientes libros:";
            string fecha = !reclamo && s.FechaPrometida is DateTime prometida ? $"<p><b>Entrega prometida:</b> {prometida:dd/MM/yyyy}</p>" : string.Empty;
            string cierre = reclamo ? "Les pedimos que nos confirmen cuándo entregan." : "Quedamos atentos a su confirmación.";

            return $@"
<div style='font-family:Segoe UI;padding:20px'>
    <h2>{encabezado} {WebUtility.HtmlEncode(s.NumeroOrden)} - SCRIPTUM</h2>
    <p>Estimados {WebUtility.HtmlEncode(s.NombreProveedor)},</p>
    <p>{introduccion}</p>
    {Parrafo("Nota", s.Nota)}
    <table style='border-collapse:collapse'>
        {filas}
    </table>
    {fecha}
    {(reclamo ? string.Empty : Parrafo("Observaciones", s.Observaciones))}
    <p>{cierre}</p>
    <br><b>Librería SCRIPTUM</b>
</div>";
        }

        private static string Celda(string etiqueta, string texto, string estilo = "") =>
            $"<{etiqueta} style='padding:4px 12px;border:1px solid #ccc{estilo}'>{WebUtility.HtmlEncode(texto)}</{etiqueta}>";

        private static string Parrafo(string titulo, string? texto) => string.IsNullOrWhiteSpace(texto)
            ? string.Empty
            : $"<p><b>{titulo}:</b> {WebUtility.HtmlEncode(texto).ReplaceLineEndings("<br>")}</p>";
    }
}
