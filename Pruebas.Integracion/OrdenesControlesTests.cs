using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Permisos exigidos en el servicio, usuario de la sesión y aviso cuando otro modificó la orden.</summary>
    public class OrdenesControlesTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private const string Conflicto = "Otro usuario modificó la orden. Se cargaron los datos actuales.";

        private static GuardarOrdenSolicitud Edicion(OrdenReposicionDetalleDTO o, int cantidad) => new()
        {
            OrdenId = o.OrdenId,
            Version = o.Version,
            ProveedorId = o.ProveedorId,
            Items = o.Items.Select(i => (i.LibroId, cantidad, i.CostoUnitario)).ToList(),
        };

        private Func<Task> Operacion(string nombre, OrdenReposicionDetalleDTO o) => nombre switch
        {
            "crear" => () => CrearOrdenAsync(),
            "editar" => () => Servicio.GuardarAsync(Edicion(o, 5)),
            "generar" => () => Servicio.GenerarBorradoresAsync(new[] { Libro }),
            "emitir" => () => Servicio.EmitirAsync(o.OrdenId, o.Version, enviarEmail: false),
            "recibir" => () => RecibirAsync(o.OrdenId, 10),
            _ => () => Servicio.CancelarAsync(o.OrdenId, o.Version, Motivo),
        };

        private async Task AssertSinCambiosAsync(OrdenReposicionDetalleDTO antes)
        {
            await using var db = new Libreria();
            var fila = await db.OrdenesReposicion.Include(x => x.OR_Detalles).SingleAsync();
            Assert.Equal((antes.EstadoCodigo, antes.Version, 10), (fila.OR_Estado, fila.OR_Version, fila.OR_Detalles.Single().DOR_CantidadPedida));
            Assert.Equal(0, await StockAsync(Libro));
        }

        [Theory(DisplayName = "Cada operación exige su permiso, aunque se tengan los otros")]
        [InlineData("crear", Generar)]
        [InlineData("editar", Generar)]
        [InlineData("generar", Generar)]
        [InlineData("emitir", Generar)]
        [InlineData("recibir", Recibir)]
        [InlineData("cancelar", Cancelar)]
        public async Task SinPermiso_SeDeniega(string operacion, string permiso)
        {
            var orden = await LeerAsync(await CrearOrdenAsync());
            Base.IniciarSesion(BaseDePruebas.PermisosOrden.Where(p => p != permiso).ToArray());
            var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(Operacion(operacion, orden));
            Assert.Equal(permiso, ex.Permiso);
            await AssertSinCambiosAsync(orden);
        }

        [Theory(DisplayName = "Con la sesión cerrada se deniega todo")]
        [InlineData("crear")]
        [InlineData("editar")]
        [InlineData("generar")]
        [InlineData("emitir")]
        [InlineData("recibir")]
        [InlineData("cancelar")]
        public async Task SesionCerrada_SeDeniega(string operacion)
        {
            var orden = await LeerAsync(await CrearOrdenAsync());
            Base.CerrarSesion();
            await Assert.ThrowsAsync<AccesoDenegadoException>(Operacion(operacion, orden));
            await AssertSinCambiosAsync(orden);
        }

        [Fact(DisplayName = "Para recibir un borrador alcanza con el permiso de recepción")]
        public async Task RecibirBorrador_SoloConPermisoDeRecepcion()
        {
            int orden = await CrearOrdenAsync();
            Base.IniciarSesion(Recibir);
            Assert.True((await RecibirAsync(orden, 10)).Exito);
            Assert.Equal(10, await StockAsync(Libro));
        }

        [Fact(DisplayName = "El usuario sale de la sesión: orden, recepción, cancelación y stock")]
        public async Task ElUsuarioSaleDeLaSesion()
        {
            int recibida = await CrearOrdenAsync(), cancelada = await CrearOrdenAsync();
            Assert.True((await RecibirAsync(recibida, 10)).Exito);
            Assert.True((await Servicio.CancelarAsync(cancelada, (await LeerAsync(cancelada)).Version, Motivo)).Exito);

            var (r, c) = (await FilaAsync(recibida), await FilaAsync(cancelada));
            await using var db = new Libreria();
            Assert.All(new[] { r.OR_Usuario, r.OR_UsuarioRecepcion, c.OR_UsuarioCancelacion, (await db.MovimientosStock.SingleAsync()).MOV_Usuario },
                u => Assert.Equal(BaseDePruebas.NombreUsuario, u));
        }

        [Fact(DisplayName = "Dos personas editan el mismo borrador: gana la primera y la segunda se entera")]
        public async Task DosEdiciones_GanaLaPrimera()
        {
            var orden = await LeerAsync(await CrearOrdenAsync());
            Assert.True((await Servicio.GuardarAsync(Edicion(orden, 7))).Exito);
            var segunda = await Servicio.GuardarAsync(Edicion(orden, 9));
            Assert.Equal((false, true, Conflicto), (segunda.Exito, segunda.Desactualizada, segunda.Mensaje));
            Assert.Equal(7, (await LeerAsync(orden.OrdenId)).Items.Single().CantidadPedida);
        }

        [Theory(DisplayName = "Emitir, recibir o cancelar lo que otro ya modificó se rechaza")]
        [InlineData("emitir")]
        [InlineData("recibir")]
        [InlineData("cancelar")]
        public async Task VersionVieja_SeRechaza(string operacion)
        {
            var vieja = await LeerAsync(await CrearOrdenAsync());
            Assert.True((await Servicio.GuardarAsync(Edicion(vieja, 7))).Exito);
            var r = operacion switch
            {
                "emitir" => await Servicio.EmitirAsync(vieja.OrdenId, vieja.Version, enviarEmail: false),
                "recibir" => await RecibirAsync(vieja.OrdenId, 7, version: vieja.Version),
                _ => await Servicio.CancelarAsync(vieja.OrdenId, vieja.Version, Motivo),
            };
            Assert.True(r.Desactualizada, r.Mensaje);
            Assert.Equal((EstadoOrden.Pendiente, 0), ((await FilaAsync(vieja.OrdenId)).OR_Estado, await StockAsync(Libro)));
        }

        [Fact(DisplayName = "Recibir y cancelar a la vez: una sola gana y el stock coincide con el estado")]
        public async Task RecibirYCancelarALaVez()
        {
            for (int i = 0; i < 5; i++)
            {
                int antes = await StockAsync(Libro);
                var o = await LeerAsync(await CrearOrdenAsync());
                var r = await Task.WhenAll(
                    Task.Run(() => RecibirAsync(o.OrdenId, 10, version: o.Version)),
                    Task.Run(() => Servicio.CancelarAsync(o.OrdenId, o.Version, Motivo)));
                Assert.Single(r, x => x.Exito);
                Assert.Single(r, x => x.Desactualizada);
                bool recibida = (await FilaAsync(o.OrdenId)).OR_Estado == EstadoOrden.Recibida;
                Assert.Equal(recibida ? antes + 10 : antes, await StockAsync(Libro));
            }
        }

        [Fact(DisplayName = "Editar una orden ya emitida se rechaza y explica por qué")]
        public async Task EditarEmitida_SeRechaza()
        {
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            var r = await Servicio.GuardarAsync(Edicion(await LeerAsync(orden), 5));
            Assert.Equal((false, false, "La orden está solicitada y no se puede modificar."), (r.Exito, r.Desactualizada, r.Mensaje));
        }
    }
}
