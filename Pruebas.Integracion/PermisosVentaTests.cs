using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Los permisos se exigen en la fachada, no sólo ocultando botones, y el usuario sale de la sesión.</summary>
    public class PermisosVentaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Motivo = "Error de carga";
        private int libro;
        private int efectivo;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(0m);
            libro = await Base.CrearLibroAsync(10_000m, 5);
            efectivo = await Base.MedioAsync("Efectivo");
        }

        private Task<ResultadoVenta> RegistrarAsync(decimal descuento = 0m) =>
            FacadeVentas.Instancia.RegistrarVentaAsync(BaseDePruebas.Solicitud(libro, 1, efectivo, descuento));

        private async Task AssertSinVentasAsync()
        {
            await using var db = new Libreria();
            Assert.Equal(0, await db.Ventas.CountAsync());
            Assert.Equal(5, await StockAsync(libro));
        }

        [Fact(DisplayName = "Registrar sin permiso se deniega")]
        public async Task RegistrarSinPermiso_SeDeniega()
        {
            Base.IniciarSesion("AplicarDescuento", "AnularVenta");
            var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() => RegistrarAsync());
            Assert.Equal("RealizarVenta", ex.Permiso);
            await AssertSinVentasAsync();
        }

        [Fact(DisplayName = "Aplicar descuento sin permiso se deniega")]
        public async Task DescuentoSinPermiso_SeDeniega()
        {
            Base.IniciarSesion("RealizarVenta");
            var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() => RegistrarAsync(10m));
            Assert.Equal("AplicarDescuento", ex.Permiso);
            await AssertSinVentasAsync();
        }

        [Fact(DisplayName = "Sin descuento alcanza con el permiso de venta")]
        public async Task SinDescuento_NoExigePermisoDeDescuento()
        {
            Base.IniciarSesion("RealizarVenta");
            Assert.True((await RegistrarAsync()).Exito);
        }

        [Fact(DisplayName = "Anular sin permiso se deniega")]
        public async Task AnularSinPermiso_SeDeniega()
        {
            int venta = await Base.VenderAsync(libro, 1, efectivo);
            Base.IniciarSesion("RealizarVenta");
            var ex = await Assert.ThrowsAsync<AccesoDenegadoException>(() => FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo));
            Assert.Equal("AnularVenta", ex.Permiso);

            await using var db = new Libreria();
            Assert.False((await db.Ventas.SingleAsync()).VEN_Anulada);
            Assert.Equal(4, await StockAsync(libro));
        }

        [Fact(DisplayName = "Con la sesión vencida se deniega registrar y anular")]
        public async Task SesionVencida_SeDeniega()
        {
            int venta = await Base.VenderAsync(libro, 1, efectivo);
            Base.CerrarSesion();
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => RegistrarAsync());
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo));
        }

        [Fact(DisplayName = "La venta, la anulación y los movimientos guardan el usuario de la sesión")]
        public async Task ElUsuarioSaleDeLaSesion()
        {
            int id = await Base.VenderAsync(libro, 1, efectivo);
            Assert.True((await FacadeVentas.Instancia.AnularVentaAsync(id, Motivo)).Exito);

            await using var db = new Libreria();
            var venta = await db.Ventas.SingleAsync();
            Assert.Equal(BaseDePruebas.NombreUsuario, venta.VEN_Usuario);
            Assert.Equal(BaseDePruebas.NombreUsuario, venta.VEN_UsuarioAnulacion);
            var usuarios = await db.MovimientosStock.Select(m => m.MOV_Usuario).ToListAsync();
            Assert.Equal(new[] { BaseDePruebas.NombreUsuario, BaseDePruebas.NombreUsuario }, usuarios);
        }
    }
}
