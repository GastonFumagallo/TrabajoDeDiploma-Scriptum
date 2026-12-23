using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Reenvío del pedido y reclamo de lo atrasado, con el envío reemplazado: ninguna prueba manda correos.</summary>
    public class OrdenesReenvioTests : PruebaOrdenes
    {
        private const string Pedido = TipoEnvioOrden.Pedido, Reclamo = TipoEnvioOrden.Reclamo;
        private readonly Func<SolicitudReposicionEmail, CancellationToken, Task<string?>> original = Servicio.EnviarCorreo;
        private readonly List<SolicitudReposicionEmail> enviados = new();

        public OrdenesReenvioTests(BaseDePruebas b) : base(b) => AlEnviar(() => null);

        public override async Task DisposeAsync()
        {
            Servicio.EnviarCorreo = original;
            await base.DisposeAsync();
        }

        private void AlEnviar(Func<string?> respuesta) =>
            Servicio.EnviarCorreo = (datos, _) => { enviados.Add(datos); return Task.FromResult(respuesta()); };

        /// <summary>Orden solicitada por 10 unidades y, si se indica, prometida para hace esos días.</summary>
        private async Task<int> SolicitadaAsync(int? atraso = null)
        {
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            if (atraso is int dias)
            {
                await using var db = new Libreria();
                await db.OrdenesReposicion.Where(o => o.OR_ID == orden)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaPrometida, DateTime.Today.AddDays(-dias)));
            }
            return orden;
        }

        private static async Task<ResultadoOperacion> EnviarAsync(int orden, string tipo, string? nota = null, int? version = null) =>
            await Servicio.EnviarCorreoAsync(orden, version ?? (await LeerAsync(orden)).Version, tipo, nota);

        private async Task RechazaAsync(int orden, string tipo, string mensaje, string? nota = null)
        {
            var r = await EnviarAsync(orden, tipo, nota);
            Assert.Equal((false, mensaje), (r.Exito, r.Mensaje));
            Assert.Empty(enviados);
            Assert.Empty(await Servicio.ObtenerEnviosAsync(orden));
        }

        private static string TextoPdf(byte[] pdf) =>
            iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(new iTextSharp.text.pdf.PdfReader(pdf), 1);

        [Fact(DisplayName = "Emitir por correo adjunta el PDF definitivo, con la fecha prometida")]
        public async Task Emitir()
        {
            int orden = await CrearOrdenAsync();
            var fecha = DateTime.Today.AddDays(7);
            Assert.True((await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: true, fecha)).Exito);
            var correo = Assert.Single(enviados);
            Assert.Equal((Pedido, false, fecha), (correo.Tipo, correo.EsReenvio, correo.FechaPrometida));
            Assert.Equal($"{OrdenReposicion.FormatearNumero(orden)}.pdf", correo.Adjunto!.Value.Nombre);
            string texto = TextoPdf(correo.Adjunto.Value.Contenido);
            Assert.DoesNotContain("BORRADOR", texto);
            Assert.Contains($"Entrega prometida: {fecha:dd/MM/yyyy}", texto);
        }

        [Fact(DisplayName = "Reenviar manda el pedido con el PDF y lo suma al historial, sin cambiar la orden")]
        public async Task Reenviar()
        {
            int orden = await CrearOrdenAsync();
            Assert.True((await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: true)).Exito);
            var antes = await FilaAsync(orden);

            var r = await EnviarAsync(orden, Pedido, "  Confirmar recepción  ");

            Assert.True(r.Exito, r.Mensaje);
            var correo = enviados[1];
            Assert.Equal((Pedido, true, "Confirmar recepción"), (correo.Tipo, correo.EsReenvio, correo.Nota));
            Assert.NotNull(correo.Adjunto);
            var envios = await Servicio.ObtenerEnviosAsync(orden);
            Assert.Equal(new[] { (Pedido, (string?)"Confirmar recepción"), (Pedido, null) }, envios.Select(e => (e.Tipo, e.Nota)));
            Assert.Equal((BaseDePruebas.NombreUsuario, "proveedor@pruebas.local"), (envios[0].Usuario, envios[0].Email));
            var despues = await FilaAsync(orden);
            Assert.Equal((antes.OR_Estado, antes.OR_Version), (despues.OR_Estado, despues.OR_Version));
        }

        [Fact(DisplayName = "El primer correo de una orden pedida por otro medio no dice que es un reenvío")]
        public async Task PrimerCorreo()
        {
            Assert.True((await EnviarAsync(await SolicitadaAsync(), Pedido, "   ")).Exito);
            Assert.Equal((false, null), (enviados.Single().EsReenvio, enviados.Single().Nota));
        }

        [Fact(DisplayName = "Reclamar pide sólo lo que falta, sin PDF; lo que llegó completo no va")]
        public async Task Reclamar()
        {
            int otro = await Base.CrearLibroAsync(300m, 0);
            int orden = await Base.CrearOrdenAsync(Proveedor, (Libro, 10, 100m), (otro, 6, 100m));
            await EmitirAsync(orden);
            Assert.True((await RecibirAsync(orden, 6)).Exito);
            await using (var db = new Libreria())
                await db.OrdenesReposicion.Where(o => o.OR_ID == orden)
                    .ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaPrometida, DateTime.Today.AddDays(-3)));

            Assert.True((await EnviarAsync(orden, Reclamo)).Exito);

            var correo = Assert.Single(enviados);
            var item = Assert.Single(correo.Items);
            Assert.Equal((10, 6), (item.Cantidad, item.Recibido));
            Assert.Equal((Reclamo, 3, DateTime.Today.AddDays(-3)), (correo.Tipo, correo.DiasAtraso, correo.FechaPrometida));
            Assert.Null(correo.Adjunto);
            Assert.Equal(Reclamo, Assert.Single(await Servicio.ObtenerEnviosAsync(orden)).Tipo);
        }

        [Fact(DisplayName = "Reenviar una orden recibida en parte: el PDF adjunto también dice lo que falta")]
        public async Task ReenviarRecibidaEnParte()
        {
            int orden = await SolicitadaAsync(atraso: 1);
            Assert.True((await RecibirAsync(orden, 6)).Exito);
            Assert.True((await EnviarAsync(orden, Reclamo)).Exito);
            Assert.False((await LeerAsync(orden)).PedidoEnviado);   // un reclamo no es el pedido
            Assert.True((await EnviarAsync(orden, Pedido)).Exito);
            Assert.True((await LeerAsync(orden)).PedidoEnviado);
            Assert.Contains("Falta entregar: 4 unidades", TextoPdf(enviados[1].Adjunto!.Value.Contenido));
        }

        [Fact(DisplayName = "Lo de una recepción anulada vuelve a faltar")]
        public async Task ReclamarConRecepcionAnulada()
        {
            int orden = await SolicitadaAsync(atraso: 1);
            Assert.True((await RecibirAsync(orden, 6)).Exito);
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden"]);
            int recepcion = (await Servicio.ObtenerRecepcionesAsync(orden)).Single().RecepcionId;
            var r = await Servicio.AnularRecepcionAsync(orden, recepcion, (await LeerAsync(orden)).Version, Motivo);
            Assert.True(r.Exito, r.Mensaje);
            Assert.True((await EnviarAsync(orden, Reclamo)).Exito);
            Assert.Equal(0, enviados.Single().Items.Single().Recibido);
        }

        [Theory(DisplayName = "Si la orden no espera mercadería no se manda nada")]
        [InlineData(EstadoOrden.Pendiente, "pendiente (borrador)")]
        [InlineData(EstadoOrden.Recibida, "recibida")]
        [InlineData(EstadoOrden.Cancelada, "cancelada")]
        public async Task EstadoQueNoEspera(string estado, string descripcion)
        {
            int orden = estado == EstadoOrden.Pendiente ? await CrearOrdenAsync() : await SolicitadaAsync(atraso: 2);
            if (estado == EstadoOrden.Recibida) await RecibirAsync(orden, 10);
            if (estado == EstadoOrden.Cancelada) await Servicio.CancelarAsync(orden, (await LeerAsync(orden)).Version, Motivo);
            foreach (string tipo in new[] { Pedido, Reclamo })
                await RechazaAsync(orden, tipo, $"La orden está {descripcion} y no espera mercadería.");
        }

        [Fact(DisplayName = "No se reclama lo que no está atrasado, ni se acepta una nota de más de 500 caracteres")]
        public async Task Rechazos()
        {
            int orden = await SolicitadaAsync();
            await RechazaAsync(orden, Reclamo, "La orden no está atrasada.");
            await RechazaAsync(await SolicitadaAsync(atraso: 0), Reclamo, "La orden no está atrasada.");
            await RechazaAsync(orden, Pedido, "La nota puede tener hasta 500 caracteres.", new string('x', 501));
            await using (var db = new Libreria())
                await db.Personas.Where(p => p.PER_Mail == "proveedor@pruebas.local").ExecuteUpdateAsync(s => s.SetProperty(p => p.PER_Mail, " "));
            await RechazaAsync(orden, Pedido, "El proveedor no tiene un email cargado.");
        }

        [Fact(DisplayName = "Con una versión vieja o sin permiso no se manda nada")]
        public async Task VersionViejaYSinPermiso()
        {
            int orden = await SolicitadaAsync();
            int version = (await LeerAsync(orden)).Version;
            Assert.True((await RecibirAsync(orden, 6)).Exito);
            Assert.True((await EnviarAsync(orden, Pedido, version: version)).Desactualizada);
            Assert.Equal("La orden ya no existe.", (await EnviarAsync(orden + 1000, Pedido, version: 0)).Mensaje);
            Base.IniciarSesion(Recibir, Cancelar);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => EnviarAsync(orden, Pedido));
            Assert.Empty(enviados);
        }

        [Fact(DisplayName = "Si el correo falla dice el motivo y no queda en el historial")]
        public async Task Falla()
        {
            int orden = await SolicitadaAsync();
            AlEnviar(() => "Sin conexión");
            var r = await EnviarAsync(orden, Pedido);
            Assert.Equal((false, "Sin conexión"), (r.Exito, r.Mensaje));
            Assert.Empty(await Servicio.ObtenerEnviosAsync(orden));
            Assert.Equal(EstadoOrden.Solicitada, (await FilaAsync(orden)).OR_Estado);
        }

        [Fact(DisplayName = "Si salió pero no se pudo guardar, avisa que salió y que no hace falta repetirlo")]
        public async Task SalioSinGuardar()
        {
            int orden = await SolicitadaAsync();
            await using var db = new Libreria();
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER TR_CaidaEnvios ON EnviosOrden AFTER INSERT AS THROW 50000, 'base caída', 1;");
            try
            {
                var r = await EnviarAsync(orden, Pedido);
                Assert.True(r.Exito);
                Assert.Contains("no hace falta repetirlo", r.Mensaje);
            }
            finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER IF EXISTS TR_CaidaEnvios;"); }
        }
    }
}
