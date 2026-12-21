using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    public class MovimientosCajaServiceTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static readonly CajaService Caja = CajaService.Instancia;
        private static readonly MovimientosCajaService Servicio = MovimientosCajaService.Instancia;

        private const ConceptoMovimientoCaja Aporte = ConceptoMovimientoCaja.Aporte, Retiro = ConceptoMovimientoCaja.Retiro,
            Gasto = ConceptoMovimientoCaja.Gasto;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. PermisosVenta, MovimientosCajaService.Permiso]);
        }

        private static Task<int> RegistrarAsync(int caja, ConceptoMovimientoCaja concepto, decimal importe, string? detalle = "Detalle") =>
            Servicio.RegistrarAsync(new NuevoMovimientoCaja(caja, concepto, importe, detalle));

        private static async Task<decimal> DisponibleAsync(int caja) => (await Servicio.ObtenerAsync(caja)).EfectivoDisponible;

        private static async Task<int> CantidadAsync()
        {
            await using var db = new Libreria();
            return await db.MovimientosCaja.CountAsync();
        }

        /// <summary>true si la operación se hizo; false si la rechazó una regla. Cualquier otro error falla la prueba.</summary>
        private static async Task<bool> IntentarAsync(Func<Task> operacion)
        {
            try { await operacion(); return true; }
            catch (ReglaNegocioException) { return false; }
        }

        [Fact(DisplayName = "Registra con el usuario de la sesión y el tipo que corresponde al concepto")]
        public async Task Registrar_GuardaUsuarioDeLaSesionYTipoDelConcepto()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            await RegistrarAsync(caja, Aporte, 500.50m, "  Fondo extra  ");
            await RegistrarAsync(caja, Retiro, 200m, "   ");

            var datos = await Servicio.ObtenerAsync(caja);
            Assert.True(datos.Abierta);
            Assert.Equal(1_300.50m, datos.EfectivoDisponible);
            Assert.Equal(new[] { TipoMovimientoCaja.Ingreso, TipoMovimientoCaja.Egreso }, datos.Movimientos.Select(m => m.Tipo));
            Assert.Equal(new[] { "Fondo extra", null }, datos.Movimientos.Select(m => m.Detalle));
            Assert.All(datos.Movimientos, m => Assert.Equal(BaseDePruebas.NombreUsuario, m.Usuario));
        }

        [Fact(DisplayName = "Sin permiso o sin sesión no se registra, no se anula y no se ve")]
        public async Task SinPermisoOSinSesion_SeDeniega()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            int movimiento = await RegistrarAsync(caja, Aporte, 100m);

            async Task DeniegaAsync()
            {
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => RegistrarAsync(caja, Aporte, 100m));
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.AnularAsync(movimiento, "Error de carga"));
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.ObtenerAsync(caja));
            }
            Base.IniciarSesion(PermisosVenta);
            await DeniegaAsync();
            Base.CerrarSesion();
            await DeniegaAsync();

            await using var db = new Libreria();
            Assert.False((await db.MovimientosCaja.SingleAsync()).MCJ_Anulado);
        }

        [Fact(DisplayName = "Rechaza importes en cero, negativos, con más de dos decimales o desmedidos")]
        public async Task ImporteInvalido_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            foreach (var importe in new[] { 0m, -1m, 1.005m, CajaService.MontoMaximo + 1m })
            {
                var error = await Assert.ThrowsAsync<ValidacionException>(() => RegistrarAsync(caja, Aporte, importe));
                Assert.Contains("Importe", error.Errores.Keys);
            }
            Assert.Equal(0, await CantidadAsync());
        }

        [Fact(DisplayName = "Exige el detalle cuando el concepto no se explica solo, y limita su largo")]
        public async Task DetalleFaltanteOLargo_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            foreach (var detalle in new[] { null, "  ", new string('x', 201) })
            {
                var error = await Assert.ThrowsAsync<ValidacionException>(() => RegistrarAsync(caja, Gasto, 1m, detalle));
                Assert.Contains("Detalle", error.Errores.Keys);
            }
            await RegistrarAsync(caja, Gasto, 1m, new string('x', 200));
            Assert.Equal(1, await CantidadAsync());
        }

        [Fact(DisplayName = "Un egreso no puede superar el efectivo de la caja")]
        public async Task EgresoMayorAlEfectivo_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            var error = await Assert.ThrowsAsync<ReglaNegocioException>(() => RegistrarAsync(caja, Retiro, 1_000.01m));
            Assert.Contains("No se puede registrar un egreso mayor", error.Message);

            await RegistrarAsync(caja, Retiro, 1_000m);
            Assert.Equal(0m, await DisponibleAsync(caja));
        }

        [Fact(DisplayName = "Una venta con tarjeta no aumenta lo que se puede retirar")]
        public async Task VentaConTarjeta_NoSumaEfectivo()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            await Base.VenderAsync(await Base.CrearLibroAsync(10_000m, 5), 1, await Base.MedioAsync("Tarjeta de débito"));
            await Assert.ThrowsAsync<ReglaNegocioException>(() => RegistrarAsync(caja, Retiro, 1m));
        }

        [Fact(DisplayName = "Si la caja de la pantalla se cerró, no se carga en la que esté abierta")]
        public async Task CajaCerradaUOtraCajaAbierta_SeRechaza()
        {
            int vieja = await Caja.AbrirCajaAsync(1_000m);
            await Caja.CerrarCajaAsync(vieja, 1_000m, null);
            await Assert.ThrowsAsync<ReglaNegocioException>(() => RegistrarAsync(vieja, Aporte, 100m));

            await Caja.AbrirCajaAsync(1_000m);
            var error = await Assert.ThrowsAsync<ReglaNegocioException>(() => RegistrarAsync(vieja, Aporte, 100m));
            Assert.Contains($"#{vieja} ya no está abierta", error.Message);
            Assert.Equal(0, await CantidadAsync());
        }

        [Fact(DisplayName = "Anular conserva el movimiento con motivo y usuario, y devuelve el saldo")]
        public async Task Anular_ConservaElMovimientoYDevuelveElSaldo()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            int retiro = await RegistrarAsync(caja, Retiro, 400m);
            await Assert.ThrowsAsync<ValidacionException>(() => Servicio.AnularAsync(retiro, "  no  "));
            await Assert.ThrowsAsync<ValidacionException>(() => Servicio.AnularAsync(retiro, new string('x', 251)));
            await Servicio.AnularAsync(retiro, " Importe mal cargado ");

            var datos = await Servicio.ObtenerAsync(caja);
            var movimiento = Assert.Single(datos.Movimientos);
            Assert.Equal((true, "Importe mal cargado", BaseDePruebas.NombreUsuario, 400m),
                (movimiento.Anulado, movimiento.MotivoAnulacion, movimiento.UsuarioAnulacion, movimiento.Importe));
            Assert.Equal(1_000m, datos.EfectivoDisponible);
        }

        [Fact(DisplayName = "Un movimiento se anula una sola vez")]
        public async Task AnularDosVeces_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            int retiro = await RegistrarAsync(caja, Retiro, 400m);
            var intentos = await Task.WhenAll(
                Task.Run(() => IntentarAsync(() => Servicio.AnularAsync(retiro, "Error de carga"))),
                Task.Run(() => IntentarAsync(() => Servicio.AnularAsync(retiro, "Error de carga"))));
            Assert.Single(intentos, exito => exito);
            Assert.Equal(1_000m, await DisponibleAsync(caja));
        }

        [Fact(DisplayName = "No se anula un ingreso cuyo efectivo ya salió")]
        public async Task AnularIngresoYaGastado_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int ingreso = await RegistrarAsync(caja, Aporte, 1_000m);
            await RegistrarAsync(caja, Retiro, 1_000m);

            var error = await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.AnularAsync(ingreso, "Error de carga"));
            Assert.Contains("ya salió de la caja", error.Message);
            Assert.Equal(0m, await DisponibleAsync(caja));
        }

        [Fact(DisplayName = "No se anulan movimientos de una caja cerrada; se consultan con permiso de historial")]
        public async Task AnularDeCajaCerrada_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            int retiro = await RegistrarAsync(caja, Retiro, 400m);
            await Caja.CerrarCajaAsync(caja, 600m, null);
            await Caja.AbrirCajaAsync(5_000m);

            await Assert.ThrowsAsync<ReglaNegocioException>(() => Servicio.AnularAsync(retiro, "Error de carga"));

            Base.IniciarSesion(CajaService.PermisoHistorial);
            var datos = await Servicio.ObtenerAsync(caja);
            Assert.Equal((false, 600m, 1), (datos.Abierta, datos.EfectivoDisponible, datos.Movimientos.Count));
            Base.IniciarSesion(MovimientosCajaService.Permiso);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.ObtenerAsync(caja));
        }

        [Fact(DisplayName = "Dos egresos a la vez por el mismo efectivo: sólo uno se registra")]
        public async Task DosEgresosALaVez_SoloUnoGana()
        {
            int caja = await Caja.AbrirCajaAsync(1_000m);
            var intentos = await Task.WhenAll(
                Task.Run(() => IntentarAsync(() => RegistrarAsync(caja, Retiro, 1_000m))),
                Task.Run(() => IntentarAsync(() => RegistrarAsync(caja, Retiro, 1_000m))));
            Assert.Single(intentos, exito => exito);
            Assert.Equal(0m, await DisponibleAsync(caja));
        }

        [Fact(DisplayName = "Egreso y anulación de venta a la vez: el efectivo nunca queda negativo")]
        public async Task EgresoYAnulacionDeVentaALaVez_NuncaQuedaNegativo()
        {
            int libro = await Base.CrearLibroAsync(10_000m, 50), efectivo = await Base.MedioAsync("Efectivo");
            for (int i = 0; i < 5; i++)
            {
                int caja = await Caja.AbrirCajaAsync(0m);
                int venta = await Base.VenderAsync(libro, 1, efectivo);
                var egreso = Task.Run(() => IntentarAsync(() => RegistrarAsync(caja, Retiro, 10_000m)));
                var anulacion = Task.Run(() => FacadeVentas.Instancia.AnularVentaAsync(venta, "Devolución"));
                await Task.WhenAll(egreso, anulacion);

                Assert.NotEqual(await egreso, (await anulacion).Exito);
                Assert.Equal(0m, await DisponibleAsync(caja));
                await Caja.CerrarCajaAsync(caja, 0m, null);
            }
        }

        [Fact(DisplayName = "Cerrar la caja durante un movimiento: entra en el arqueo o se rechaza")]
        public async Task CerrarDuranteUnMovimiento_NoQuedaAfuera()
        {
            for (int i = 0; i < 5; i++)
            {
                int caja = await Caja.AbrirCajaAsync(0m);
                var ingreso = Task.Run(() => IntentarAsync(() => RegistrarAsync(caja, Aporte, 500m)));
                var cierre = Task.Run(() => Caja.CerrarCajaAsync(caja, 0m, "Cierre simultáneo"));
                await Task.WhenAll(ingreso, cierre);
                Assert.Equal(await ingreso ? 500m : 0m, (await cierre).IngresosEfectivo);
            }
        }
    }
}
