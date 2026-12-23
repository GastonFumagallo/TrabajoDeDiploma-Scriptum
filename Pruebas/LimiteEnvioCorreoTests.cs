using System.Diagnostics;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using Servicios;
using Xunit;

namespace Pruebas
{
    /// <summary>Un servidor de correo local que deja de contestar. No sale ningún correo de la máquina.</summary>
    public class LimiteEnvioCorreoTests
    {
        /// <summary>Atiende una conexión SMTP. Se calla desde el principio, después de recibir el mensaje o nunca.</summary>
        private static async Task AtenderAsync(TcpListener servidor, string seCallaEn)
        {
            using var cliente = await servidor.AcceptTcpClientAsync();
            var flujo = cliente.GetStream();
            using var lector = new StreamReader(flujo);
            using var escritor = new StreamWriter(flujo) { AutoFlush = true, NewLine = "\r\n" };
            if (seCallaEn != "conexión")
            {
                await escritor.WriteLineAsync("220 prueba");
                while (await lector.ReadLineAsync() is string linea)
                {
                    if (linea == "DATA")
                    {
                        await escritor.WriteLineAsync("354 adelante");
                        while (await lector.ReadLineAsync() is string cuerpo && cuerpo != ".") { }
                        if (seCallaEn == "mensaje") break;
                    }
                    await escritor.WriteLineAsync("250 ok");
                }
            }
            await lector.ReadToEndAsync();   // sigue conectado, sin contestar, hasta que el programa corta
        }

        private static async Task<string?> EnviarAsync(string seCallaEn, TimeSpan limite, CancellationToken ct = default)
        {
            var servidor = new TcpListener(IPAddress.Loopback, 0);
            servidor.Start();
            try
            {
                _ = AtenderAsync(servidor, seCallaEn).ContinueWith(t => t.Exception, TaskScheduler.Default);
                using var smtp = new SmtpClient("127.0.0.1", ((IPEndPoint)servidor.LocalEndpoint).Port);
                using var correo = new MailMessage("a@prueba.local", "b@prueba.local", "Asunto", "Cuerpo");
                return await ServiciosOrdenReposicion.EnviarConLimiteAsync(smtp, correo, limite, ct);
            }
            finally { servidor.Stop(); }
        }

        [Theory(DisplayName = "Si el servidor no contesta, corta al límite y avisa que el correo pudo haber salido")]
        [InlineData("conexión")]
        [InlineData("mensaje")]
        public async Task ServidorQueNoContesta(string seCallaEn)
        {
            var reloj = Stopwatch.StartNew();   // incluye liberar el cliente, que tampoco puede quedar esperando
            string? error = await EnviarAsync(seCallaEn, TimeSpan.FromSeconds(1)).WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Contains("no respondió en 1 segundo", error);
            Assert.Contains("pudo haber salido", error);
            Assert.InRange(reloj.Elapsed.TotalSeconds, 0.9, 8);
        }

        [Fact(DisplayName = "Si contesta a tiempo no hay error")]
        public async Task ServidorQueContesta() =>
            Assert.Null(await EnviarAsync("nunca", TimeSpan.FromSeconds(20)));

        [Fact(DisplayName = "Cancelar no se confunde con que se agotó el tiempo")]
        public async Task Cancelar()
        {
            using var cts = new CancellationTokenSource(300);
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                EnviarAsync("conexión", TimeSpan.FromSeconds(20), cts.Token).WaitAsync(TimeSpan.FromSeconds(15)));
        }
    }
}
