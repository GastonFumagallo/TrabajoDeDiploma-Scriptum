using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    public class MediosPagoTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static ControladoraMetodosPago Servicio => ControladoraMetodosPago.Instancia;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. PermisosVenta, ControladoraMetodosPago.PermisoGestionar]);
        }

        private static async Task<MetodoPagoListadoDTO> ObtenerAsync(string nombre) =>
            (await Servicio.ObtenerParaGestionAsync()).Single(m => m.Nombre == nombre);

        private static MetodoPagoEdicionDTO Nuevo(string nombre, decimal ajuste = 0m) =>
            new() { Nombre = nombre, Tipo = TipoMedioPago.Otro, PorcentajeAjuste = ajuste };

        private async Task<int> VenderConCreditoAsync()
        {
            await CajaService.Instancia.AbrirCajaAsync(0m);
            return await Base.VenderAsync(await Base.CrearLibroAsync(10_000m, 5), 1, await Base.MedioAsync("Tarjeta de crédito"));
        }

        [Fact(DisplayName = "Alta: guarda el nombre sin espacios sobrantes, el tipo y el porcentaje")]
        public async Task Alta_GuardaTipoYPorcentaje()
        {
            await Servicio.GuardarAsync(Nuevo("  Mercado Pago ", 6m));
            var medio = await ObtenerAsync("Mercado Pago");
            Assert.Equal((TipoMedioPago.Otro, 6m, true, false), (medio.Tipo, medio.PorcentajeAjuste, medio.Activo, medio.TieneVentas));
        }

        [Fact(DisplayName = "Sin permiso no se guarda ni se cambia el estado")]
        public async Task SinPermiso_NoGuardaNiCambiaEstado()
        {
            int efectivo = await Base.MedioAsync("Efectivo");
            Base.IniciarSesion(PermisosVenta);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.GuardarAsync(Nuevo("Mercado Pago")));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.CambiarEstadoAsync(efectivo, false));

            await using var db = new Libreria();
            Assert.Equal(4, await db.MetodosPago.CountAsync(m => m.MP_Estado));
        }

        [Theory(DisplayName = "Nombre vacío, repetido o demasiado largo")]
        [InlineData("  ")]
        [InlineData(" efectivo ")]
        [InlineData("1234567890123456789012345678901234567890123456789012345678901")]
        public async Task NombreInvalido_SeRechaza(string nombre)
        {
            var ex = await Assert.ThrowsAsync<ValidacionException>(() => Servicio.GuardarAsync(Nuevo(nombre)));
            Assert.Contains("Nombre", ex.Errores.Keys);
        }

        [Theory(DisplayName = "Porcentaje fuera de rango o con más de dos decimales")]
        [InlineData("-50.01")]
        [InlineData("50.01")]
        [InlineData("5.125")]
        public async Task PorcentajeInvalido_SeRechaza(string porcentaje)
        {
            var valor = decimal.Parse(porcentaje, System.Globalization.CultureInfo.InvariantCulture);
            var ex = await Assert.ThrowsAsync<ValidacionException>(() => Servicio.GuardarAsync(Nuevo("Mercado Pago", valor)));
            Assert.Contains("PorcentajeAjuste", ex.Errores.Keys);
        }

        [Fact(DisplayName = "No se cambia el tipo de un medio con ventas")]
        public async Task CambiarTipoConVentas_SeRechaza()
        {
            await VenderConCreditoAsync();
            var credito = await ObtenerAsync("Tarjeta de crédito");
            Assert.True(credito.TieneVentas);

            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.GuardarAsync(new MetodoPagoEdicionDTO
            {
                Id = credito.Id, Nombre = credito.Nombre, Tipo = TipoMedioPago.Efectivo, PorcentajeAjuste = credito.PorcentajeAjuste,
            }));
            Assert.Equal(TipoMedioPago.Credito, (await ObtenerAsync("Tarjeta de crédito")).Tipo);
        }

        [Fact(DisplayName = "Cambiar el porcentaje no toca las ventas registradas y queda auditado")]
        public async Task CambiarPorcentajeConVentas_NoTocaLaVentaYQuedaAuditado()
        {
            int venta = await VenderConCreditoAsync();
            var credito = await ObtenerAsync("Tarjeta de crédito");
            await Servicio.GuardarAsync(new MetodoPagoEdicionDTO
            {
                Id = credito.Id, Nombre = credito.Nombre, Tipo = credito.Tipo, PorcentajeAjuste = 12m,
            });

            Assert.Equal(12m, (await ObtenerAsync("Tarjeta de crédito")).PorcentajeAjuste);
            await using var db = new Libreria();
            var registrada = await db.Ventas.SingleAsync(v => v.VEN_ID == venta);
            Assert.Equal((1_000m, 11_000m), (registrada.VEN_AjusteMedioPago, registrada.VEN_Total));

            var auditoria = await db.AuditoriaSeguridad.SingleAsync(a => a.AUD_Evento == BitacoraSeguridad.MedioPagoModificado);
            Assert.Contains("10", auditoria.AUD_Detalle);
            Assert.Contains("12", auditoria.AUD_Detalle);
            Assert.Equal(BaseDePruebas.NombreUsuario, auditoria.AUD_Usuario);
        }

        [Fact(DisplayName = "No se puede desactivar el último medio activo")]
        public async Task DesactivarElUltimoActivo_SeRechaza()
        {
            foreach (var nombre in new[] { "Tarjeta de débito", "Tarjeta de crédito", "Transferencia" })
                await Servicio.CambiarEstadoAsync(await Base.MedioAsync(nombre), false);

            int efectivo = await Base.MedioAsync("Efectivo");
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.CambiarEstadoAsync(efectivo, false));
            Assert.True((await ObtenerAsync("Efectivo")).Activo);
        }

        [Fact(DisplayName = "Cuenta corriente: hay un único medio de ese tipo y su tipo no se cambia")]
        public async Task CuentaCorriente_UnicaYDeTipoFijo()
        {
            await Base.HabilitarCuentaCorrienteAsync();
            var cuenta = await ObtenerAsync("Cuenta corriente");
            var credito = await ObtenerAsync("Tarjeta de crédito");
            Task Guardar(int? id, string nombre, TipoMedioPago tipo) =>
                Servicio.GuardarAsync(new MetodoPagoEdicionDTO { Id = id, Nombre = nombre, Tipo = tipo });

            await Assert.ThrowsAsync<ReglaNegocioException>(() => Guardar(null, "Otra cuenta", TipoMedioPago.CuentaCorriente));
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Guardar(credito.Id, credito.Nombre, TipoMedioPago.CuentaCorriente));
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Guardar(cuenta.Id, cuenta.Nombre, TipoMedioPago.Otro));
            await Guardar(cuenta.Id, "Fiado", TipoMedioPago.CuentaCorriente);
            Assert.Equal(TipoMedioPago.CuentaCorriente, (await ObtenerAsync("Fiado")).Tipo);
        }

        [Fact(DisplayName = "Tiene que quedar activo un medio que no sea cuenta corriente")]
        public async Task DesactivarElUltimoQueNoEsCuentaCorriente_SeRechaza()
        {
            int cuenta = await Base.HabilitarCuentaCorrienteAsync();
            foreach (var nombre in new[] { "Tarjeta de débito", "Tarjeta de crédito", "Transferencia" })
                await Servicio.CambiarEstadoAsync(await Base.MedioAsync(nombre), false);

            int efectivo = await Base.MedioAsync("Efectivo");
            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.CambiarEstadoAsync(efectivo, false));
            await Servicio.CambiarEstadoAsync(cuenta, false);
            Assert.False((await ObtenerAsync("Cuenta corriente")).Activo);
        }
    }
}
