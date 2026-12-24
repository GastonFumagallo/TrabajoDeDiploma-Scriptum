using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Fecha prometida por el proveedor: se define al emitir, se reprograma con motivo y dice qué órdenes están atrasadas.</summary>
    public class OrdenesFechaPrometidaTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private static readonly DateTime Hoy = DateTime.Today;
        private readonly Func<Servicios.SolicitudReposicionEmail, CancellationToken, Task<string?>> original = Servicio.EnviarCorreo;

        public override async Task DisposeAsync()
        {
            Servicio.EnviarCorreo = original;
            await base.DisposeAsync();
        }

        private async Task<int> EmitidaAsync(DateTime? fecha)
        {
            int orden = await CrearOrdenAsync();
            var r = await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: false, fecha);
            Assert.True(r.Exito, r.Mensaje);
            return orden;
        }

        /// <summary>Orden emitida que se prometió para hace (o dentro de) esos días. El servicio no deja emitir con fecha pasada.</summary>
        private async Task<int> PrometidaAsync(int dias)
        {
            int orden = await EmitidaAsync(Hoy);
            await using var db = new Libreria();
            DateTime fecha = Hoy.AddDays(dias);
            await db.OrdenesReposicion.Where(o => o.OR_ID == orden).ExecuteUpdateAsync(s => s
                .SetProperty(o => o.OR_FechaPrometida, fecha).SetProperty(o => o.OR_FechaPrometidaOriginal, fecha));
            return orden;
        }

        private static async Task<ResultadoOperacion> CambiarAsync(int orden, DateTime fecha, string? motivo, int? version = null) =>
            await Servicio.CambiarFechaPrometidaAsync(orden, version ?? (await LeerAsync(orden)).Version, fecha, motivo);

        private static Task<List<OrdenReposicionDTO>> AtrasadasAsync() => Servicio.ObtenerOrdenesAsync(new FiltroOrdenes { Estado = "ATRASADAS" });

        [Theory(DisplayName = "Emitir guarda la fecha elegida, o ninguna")]
        [InlineData(7)]
        [InlineData(null)]
        public async Task Emitir(int? dias)
        {
            DateTime? fecha = dias is int d ? Hoy.AddDays(d) : null;
            var o = await LeerAsync(await EmitidaAsync(fecha));
            Assert.Equal((EstadoOrden.Solicitada, fecha, fecha, 0), (o.EstadoCodigo, o.FechaPrometida, o.FechaPrometidaOriginal, o.DiasAtraso));
        }

        [Fact(DisplayName = "Con una fecha pasada no se emite ni sale el correo")]
        public async Task EmitirConFechaPasada()
        {
            bool enviado = false;
            Servicio.EnviarCorreo = (_, _) => { enviado = true; return Task.FromResult<string?>(null); };
            int orden = await CrearOrdenAsync();
            var r = await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: true, Hoy.AddDays(-1));
            Assert.Equal((false, "La fecha prometida no puede ser anterior a hoy."), (r.Exito, r.Mensaje));
            Assert.False(enviado);
            Assert.Equal(EstadoOrden.Pendiente, (await LeerAsync(orden)).EstadoCodigo);
        }

        [Fact(DisplayName = "Si el correo falla, la orden vuelve a borrador sin fecha")]
        public async Task FallaElCorreo()
        {
            Servicio.EnviarCorreo = (_, _) => Task.FromResult<string?>("Sin conexión");
            int orden = await CrearOrdenAsync();
            Assert.False((await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: true, Hoy.AddDays(7))).Exito);
            var fila = await FilaAsync(orden);
            Assert.Equal((EstadoOrden.Pendiente, null, null), (fila.OR_Estado, fila.OR_FechaPrometida, fila.OR_FechaPrometidaOriginal));

            // Se marca igual como solicitada, con la misma fecha: es lo que hace la pantalla.
            Assert.True((await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: false, Hoy.AddDays(7))).Exito);
            fila = await FilaAsync(orden);
            Assert.Equal((EstadoOrden.Solicitada, Hoy.AddDays(7), Hoy.AddDays(7)), (fila.OR_Estado, fila.OR_FechaPrometida, fila.OR_FechaPrometidaOriginal));
        }

        [Fact(DisplayName = "Si el correo falla y mientras tanto otro cambió la fecha, avisa que la orden no volvió a borrador")]
        public async Task FallaElCorreo_ConLaFechaCambiada()
        {
            int orden = await CrearOrdenAsync();
            Servicio.EnviarCorreo = async (_, _) =>
            {
                Assert.True((await CambiarAsync(orden, Hoy.AddDays(9), "Sin transporte")).Exito);
                return "Sin conexión";
            };
            var r = await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: true, Hoy.AddDays(7));
            Assert.False(r.Exito);
            Assert.Contains("Sin conexión", r.Mensaje);
            Assert.Contains("Otro usuario cambió la orden", r.Mensaje);
            var fila = await FilaAsync(orden);
            Assert.Equal((EstadoOrden.Solicitada, Hoy.AddDays(9)), (fila.OR_Estado, fila.OR_FechaPrometida));
        }

        [Fact(DisplayName = "Reprogramar una atrasada: deja de estarlo y conserva la fecha original, el motivo y el usuario")]
        public async Task Reprogramar()
        {
            int orden = await PrometidaAsync(-3);
            var r = await CambiarAsync(orden, Hoy.AddDays(4), "Sin transporte");
            Assert.True(r.Exito, r.Mensaje);
            var o = await LeerAsync(orden);
            Assert.Equal((Hoy.AddDays(4), Hoy.AddDays(-3), "Sin transporte", BaseDePruebas.NombreUsuario, 0),
                (o.FechaPrometida!.Value, o.FechaPrometidaOriginal!.Value, o.MotivoCambioFecha, o.UsuarioCambioFecha, o.DiasAtraso));
            Assert.Empty(await AtrasadasAsync());
        }

        [Fact(DisplayName = "Cargar la fecha de una orden vieja puede dejarla atrasada")]
        public async Task PrimeraFecha()
        {
            int orden = await EmitidaAsync(null);
            await using (var db = new Libreria())
                await db.OrdenesReposicion.ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaSolicitud, Hoy.AddDays(-10)));
            // El calendario arranca en el día del pedido, que es lo que acepta el servicio.
            Assert.Equal(Hoy.AddDays(-10), (await LeerAsync(orden)).FechaPedido.Date);
            Assert.Equal("La fecha prometida no puede ser anterior al pedido.", (await CambiarAsync(orden, Hoy.AddDays(-11), null)).Mensaje);
            Assert.True((await CambiarAsync(orden, Hoy.AddDays(-2), null)).Exito);
            Assert.Equal(2, Assert.Single(await AtrasadasAsync()).DiasAtraso);
        }

        [Fact(DisplayName = "No se cambia la fecha con una versión vieja, en un borrador ni sin permiso")]
        public async Task CambioRechazado()
        {
            int orden = await EmitidaAsync(Hoy.AddDays(3)), borrador = await CrearOrdenAsync();
            int version = (await LeerAsync(orden)).Version;
            Assert.True((await CambiarAsync(orden, Hoy.AddDays(5), "Sin transporte")).Exito);
            Assert.True((await CambiarAsync(orden, Hoy.AddDays(9), "Sin transporte", version)).Desactualizada);
            Assert.False((await CambiarAsync(borrador, Hoy.AddDays(9), null)).Exito);

            Base.IniciarSesion(Recibir, Cancelar);
            var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() => CambiarAsync(orden, Hoy.AddDays(9), "Sin transporte"));
            Assert.Equal(Generar, ex.Permiso);
            Assert.Equal(Hoy.AddDays(5), (await LeerAsync(orden)).FechaPrometida);
        }

        [Fact(DisplayName = "Atrasadas: sólo las emitidas cuyo día ya pasó, la más vieja primero")]
        public async Task FiltroYCantidad()
        {
            int ayer = await PrometidaAsync(-1), parcial = await PrometidaAsync(-8), recibida = await PrometidaAsync(-5);
            Assert.True((await RecibirAsync(parcial, 4)).Exito);
            Assert.True((await RecibirAsync(recibida, 10)).Exito);
            await PrometidaAsync(0);
            await PrometidaAsync(1);
            await EmitidaAsync(null);
            await CrearOrdenAsync();

            Assert.Equal(new[] { (parcial, 8), (ayer, 1) }, (await AtrasadasAsync()).Select(o => (o.OrdenId, o.DiasAtraso)));
            Assert.Equal((6, 2), await Servicio.ContarActivasAsync());   // la recibida no; el borrador es activo
            Assert.Equal(new[] { 0, 0, 0, 0, 0, 1, 8 }, (await Servicio.ObtenerOrdenesAsync(new FiltroOrdenes { Estado = null })).Select(o => o.DiasAtraso).Order());
        }

        [Fact(DisplayName = "Si se anula una entrega y la orden se reabre, vuelve a figurar atrasada")]
        public async Task AnularReabreAtrasada()
        {
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden"]);
            int orden = await PrometidaAsync(-2);
            Assert.True((await RecibirAsync(orden, 10)).Exito);
            Assert.Equal((0, 0), await Servicio.ContarActivasAsync());
            var recepcion = (await Servicio.ObtenerRecepcionesAsync(orden)).Single();
            Assert.True((await Servicio.AnularRecepcionAsync(orden, recepcion.RecepcionId, (await LeerAsync(orden)).Version, "Mal cargada")).Exito);
            Assert.Equal((1, 1), await Servicio.ContarActivasAsync());
        }

        private static async Task<ComprasProveedorDTO> CumplimientoAsync() => Assert.Single((await ReporteService.Instancia.GenerarAsync(
            new ParametrosReporte { Tipo = TipoReporte.ComprasPorProveedor, Desde = Hoy.AddDays(-1), Hasta = Hoy })).Filas.Cast<ComprasProveedorDTO>());

        [Fact(DisplayName = "A tiempo: órdenes completas hasta la fecha original, sobre las recibidas que tenían fecha")]
        public async Task ATiempo()
        {
            int sinFecha = await EmitidaAsync(null);
            await RecibirAsync(sinFecha, 10);
            Assert.Null((await CumplimientoAsync()).ATiempo);

            int enFecha = await PrometidaAsync(0), tarde = await PrometidaAsync(-1), reprogramada = await PrometidaAsync(-1), cerrada = await PrometidaAsync(2);
            Assert.True((await CambiarAsync(reprogramada, Hoy, "Sin transporte")).Exito);
            foreach (int orden in new[] { enFecha, tarde, reprogramada })
                Assert.True((await RecibirAsync(orden, 10)).Exito);
            Assert.True((await RecibirAsync(cerrada, 4)).Exito);
            Assert.True((await Servicio.CerrarConFaltanteAsync(cerrada, (await LeerAsync(cerrada)).Version, "Agotado")).Exito);
            await PrometidaAsync(-3);   // sigue abierta: todavía no cuenta

            Assert.Equal(0.25m, (await CumplimientoAsync()).ATiempo);
        }

        [Theory(DisplayName = "El plazo del proveedor es opcional y va de 1 a 365 días")]
        [InlineData(null, true)]
        [InlineData(1, true)]
        [InlineData(365, true)]
        [InlineData(0, false)]
        [InlineData(366, false)]
        public async Task PlazoDelProveedor(int? plazo, bool valido)
        {
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AgregarProveedor"]);
            var ficha = new ProveedorEdicionDTO
            {
                CUIT = "30712345612", RazonSocial = "Norte", Contacto = "Beto", Telefono = "341 4000000", PlazoEntregaDias = plazo,
            };
            if (!valido)
            {
                var ex = await Assert.ThrowsAsync<ValidacionException>(() => ProveedorService.Instancia.GuardarAsync(ficha));
                Assert.Contains("El plazo de entrega debe estar entre 1 y 365 días.", ex.Errores.Values);
                return;
            }
            int id = await ProveedorService.Instancia.GuardarAsync(ficha);
            Assert.Equal(plazo, (await ProveedorService.Instancia.ObtenerPorIdAsync(id))!.PlazoEntregaDias);
            Assert.Equal(plazo, (await Servicio.ObtenerProveedoresAsync(false)).Single(p => p.ProveedorId == id).PlazoEntregaDias);
        }
    }
}
