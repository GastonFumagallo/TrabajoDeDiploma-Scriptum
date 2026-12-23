using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Emisión por correo (con el envío reemplazado: ninguna prueba manda correos) y borradores automáticos.</summary>
    public class OrdenesCorreoTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private readonly Func<SolicitudReposicionEmail, CancellationToken, Task<string?>> original = Servicio.EnviarCorreo;
        private int envios;

        public override async Task DisposeAsync()
        {
            Servicio.EnviarCorreo = original;
            await base.DisposeAsync();
        }

        private void AlEnviar(Func<SolicitudReposicionEmail, Task<string?>> envio) =>
            Servicio.EnviarCorreo = (datos, _) => { envios++; return envio(datos); };

        private static async Task<ResultadoOperacion> EnviarAsync(int orden) =>
            await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: true);

        [Fact(DisplayName = "La orden ya figura Solicitada cuando sale el correo, y después guarda la fecha de envío")]
        public async Task EnvioCorrecto()
        {
            int orden = await CrearOrdenAsync();
            string? estadoAlEnviar = null;
            SolicitudReposicionEmail? correo = null;
            AlEnviar(async datos => { correo = datos; estadoAlEnviar = (await FilaAsync(orden)).OR_Estado; return null; });

            Assert.True((await EnviarAsync(orden)).Exito);

            Assert.Equal(EstadoOrden.Solicitada, estadoAlEnviar);
            Assert.Equal((OrdenReposicion.FormatearNumero(orden), "proveedor@pruebas.local", ("Rayuela", (string?)null, 10, 0)),
                (correo!.NumeroOrden, correo.EmailProveedor, correo.Items.Single()));
            var fila = await FilaAsync(orden);
            Assert.Equal(EstadoOrden.Solicitada, fila.OR_Estado);
            Assert.NotNull(fila.OR_FechaSolicitud);
            var envio = Assert.Single(await Servicio.ObtenerEnviosAsync(orden));
            Assert.Equal((TipoEnvioOrden.Pedido, BaseDePruebas.NombreUsuario, "proveedor@pruebas.local", null), (envio.Tipo, envio.Usuario, envio.Email, envio.Nota));
            Assert.InRange(envio.Fecha, DateTime.Now.AddMinutes(-1), DateTime.Now);
            Assert.Equal(envio.Fecha, (await LeerAsync(orden)).UltimoEnvio!.Fecha);
        }

        [Fact(DisplayName = "Si el correo falla, la orden vuelve a borrador y se puede marcar igual")]
        public async Task EnvioFallido()
        {
            int orden = await CrearOrdenAsync();
            AlEnviar(_ => Task.FromResult<string?>("Sin conexión"));
            var r = await EnviarAsync(orden);
            Assert.False(r.Exito);
            Assert.Contains("Sin conexión", r.Mensaje);
            var fila = await FilaAsync(orden);
            Assert.Equal((EstadoOrden.Pendiente, (DateTime?)null), (fila.OR_Estado, fila.OR_FechaSolicitud));
            Assert.Empty(await Servicio.ObtenerEnviosAsync(orden));

            await EmitirAsync(orden);
            Assert.Equal(EstadoOrden.Solicitada, (await FilaAsync(orden)).OR_Estado);
        }

        [Fact(DisplayName = "Si el envío se corta con un error inesperado, también vuelve a borrador")]
        public async Task EnvioConExcepcion()
        {
            int orden = await CrearOrdenAsync();
            AlEnviar(_ => throw new TimeoutException("cortado"));
            await Assert.ThrowsAsync<TimeoutException>(() => EnviarAsync(orden));
            Assert.Equal(EstadoOrden.Pendiente, (await FilaAsync(orden)).OR_Estado);
        }

        [Fact(DisplayName = "Si el correo falla y mientras tanto otro canceló la orden, sigue cancelada")]
        public async Task EnvioFallido_ConLaOrdenCancelada()
        {
            int orden = await CrearOrdenAsync();
            AlEnviar(async _ =>
            {
                Assert.True((await Servicio.CancelarAsync(orden, (await LeerAsync(orden)).Version, Motivo)).Exito);
                return "Sin conexión";
            });
            Assert.False((await EnviarAsync(orden)).Exito);
            Assert.Equal(EstadoOrden.Cancelada, (await FilaAsync(orden)).OR_Estado);
        }

        /// <summary>Desde que sale el correo, la base rechaza todo cambio en las órdenes (como si se cortara la conexión).</summary>
        private async Task ConLaBaseCaidaAlEnviarAsync(Func<string?> envio, Func<Task> prueba)
        {
            AlEnviar(async _ =>
            {
                await using var db = new Libreria();
                await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER TR_Caida ON OrdenesReposicion AFTER UPDATE AS THROW 50000, 'base caída', 1;");
                await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER TR_CaidaEnvios ON EnviosOrden AFTER INSERT AS THROW 50000, 'base caída', 1;");
                return envio();
            });
            try { await prueba(); }
            finally
            {
                await using var db = new Libreria();
                await db.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS TR_Caida, TR_CaidaEnvios;");
            }
        }

        [Fact(DisplayName = "Si el correo salió pero no se pudo guardar la fecha, avisa que salió: no hay que repetir el pedido")]
        public async Task CorreoEnviado_SinGuardarLaFecha()
        {
            int orden = await CrearOrdenAsync();
            await ConLaBaseCaidaAlEnviarAsync(() => null, async () =>
            {
                var r = await EnviarAsync(orden);
                Assert.True(r.Exito);
                Assert.Contains("no hace falta repetir el pedido", r.Mensaje);
            });
            Assert.Equal(EstadoOrden.Solicitada, (await FilaAsync(orden)).OR_Estado);
        }

        [Fact(DisplayName = "Si el correo falla y no se pudo volver a borrador, conserva el motivo y dice cómo quedó")]
        public async Task CorreoFallido_SinPoderRevertir()
        {
            int orden = await CrearOrdenAsync();
            await ConLaBaseCaidaAlEnviarAsync(() => "Sin conexión", async () =>
            {
                var r = await EnviarAsync(orden);
                Assert.False(r.Exito);
                Assert.Contains("Sin conexión", r.Mensaje);
                Assert.Contains("quedó como solicitada", r.Mensaje);
            });
            await ConLaBaseCaidaAlEnviarAsync(() => throw new TimeoutException("cortado"), async () =>
            {
                int otra = await CrearOrdenAsync();
                await Assert.ThrowsAsync<TimeoutException>(() => EnviarAsync(otra));
            });
        }

        [Fact(DisplayName = "Marcarla como solicitada no envía nada")]
        public async Task EmitirSinCorreo()
        {
            int orden = await CrearOrdenAsync();
            AlEnviar(_ => Task.FromResult<string?>(null));
            await EmitirAsync(orden);
            Assert.Equal(0, envios);
            Assert.Null((await LeerAsync(orden)).UltimoEnvio);
        }

        [Fact(DisplayName = "El PDF sale de los datos guardados y lleva el número de la orden")]
        public async Task GenerarPdf()
        {
            int orden = await CrearOrdenAsync();
            var (nombre, contenido) = (await Servicio.GenerarPdfAsync(orden))!.Value;
            Assert.Equal($"{OrdenReposicion.FormatearNumero(orden)}.pdf", nombre);
            var lector = new iTextSharp.text.pdf.PdfReader(contenido);
            string texto = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(lector, 1);
            foreach (string esperado in new[] { "Distribuidora Sur", "Rayuela", "Total: 10 unidades", "BORRADOR" })
                Assert.Contains(esperado, texto);
            Assert.Null(await Servicio.GenerarPdfAsync(orden + 1000));
        }

        [Fact(DisplayName = "Sin correo del proveedor no se envía ni cambia el estado")]
        public async Task ProveedorSinCorreo()
        {
            int orden = await CrearOrdenAsync();
            await using (var db = new Libreria())
                await db.Personas.Where(p => p.PER_Mail == "proveedor@pruebas.local").ExecuteUpdateAsync(s => s.SetProperty(p => p.PER_Mail, ""));
            AlEnviar(_ => Task.FromResult<string?>(null));
            var r = await EnviarAsync(orden);
            Assert.Equal((false, "El proveedor no tiene un email cargado."), (r.Exito, r.Mensaje));
            Assert.Equal((0, EstadoOrden.Pendiente), (envios, (await FilaAsync(orden)).OR_Estado));
        }

        [Fact(DisplayName = "Borradores: uno por proveedor, y se informan los libros sin proveedor")]
        public async Task Borradores()
        {
            int otro = await Base.CrearLibroAsync(300m, 0), huerfano = await Base.CrearLibroAsync(400m, 0);
            int norte = await Base.CrearProveedorAsync("Editorial Norte", (otro, 150m));
            var r = await Servicio.GenerarBorradoresAsync(new[] { Libro, otro, huerfano });
            Assert.Null(r.Error);
            Assert.Single(r.SinProveedor);
            var ordenes = await Task.WhenAll(r.Ordenes.Select(LeerAsync));
            Assert.Equal(new[] { (Proveedor, Libro, 10, 100m), (norte, otro, 10, 150m) }.Order(),
                ordenes.Select(o => (o.ProveedorId, o.Items.Single().LibroId, o.Items.Single().CantidadPedida, o.Items.Single().CostoUnitario)).Order());
        }

        [Fact(DisplayName = "Borradores: si uno falla no se crea ninguno y se dice cuál")]
        public async Task Borradores_TodosONinguno()
        {
            int otro = await Base.CrearLibroAsync(300m, 0);
            await Base.CrearProveedorAsync("Editorial Norte", (otro, -5m));
            var r = await Servicio.GenerarBorradoresAsync(new[] { Libro, otro });
            Assert.Equal("Editorial Norte: Los costos no pueden ser negativos.", r.Error);
            Assert.Empty(r.Ordenes);
            await using var db = new Libreria();
            Assert.False(await db.OrdenesReposicion.AnyAsync());
        }
    }
}
