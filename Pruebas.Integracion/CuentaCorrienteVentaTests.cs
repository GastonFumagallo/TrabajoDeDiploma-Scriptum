using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Ventas fiadas a un cliente con límite de $ 50.000 y libros de $ 10.000.</summary>
    public class CuentaCorrienteVentaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private int libro, efectivo, cuenta, ana;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(0m);
            libro = await Base.CrearLibroAsync(10_000m, 20);
            efectivo = await Base.MedioAsync("Efectivo");
            cuenta = await Base.HabilitarCuentaCorrienteAsync();
            ana = await Base.CrearClienteAsync(50_000m);
        }

        private Task<ResultadoVenta> FiarAsync(int cantidad, int? cliente) => VenderAsync(cantidad, cliente, new PagoSolicitud(cuenta));

        private Task<ResultadoVenta> VenderAsync(int cantidad, int? cliente, params PagoSolicitud[] pagos) =>
            FacadeVentas.Instancia.RegistrarVentaAsync(new SolicitudVenta
            {
                ClienteId = cliente, Pagos = pagos, MontoRecibido = 9_999_999m, Items = new[] { new ItemVentaSolicitud(libro, cantidad) },
            });

        private static async Task<(decimal Saldo, decimal Disponible)> EstadoAsync(int cliente)
        {
            var estado = await CuentaCorrienteService.Instancia.ObtenerEstadoAsync(cliente);
            return (estado.Saldo, estado.Disponible);
        }

        private static async Task CambiarLimiteAsync(int cliente, decimal limite)
        {
            await using var db = new Libreria();
            await db.Clientes.Where(c => c.CLI_ID == cliente).ExecuteUpdateAsync(s => s.SetProperty(c => c.CLI_LimiteCredito, limite));
        }

        /// <summary>Se rechaza con ese mensaje y no queda venta, pago ni movimiento de stock.</summary>
        private async Task RechazaAsync(string mensaje, int cantidad, int? cliente)
        {
            await using var db = new Libreria();
            int ventas = await db.Ventas.CountAsync(), stock = await StockAsync(libro);
            var r = await FiarAsync(cantidad, cliente);
            Assert.False(r.Exito);
            Assert.Equal(mensaje, r.Mensaje);
            Assert.Equal((ventas, stock), (await db.Ventas.CountAsync(), await StockAsync(libro)));
        }

        [Fact(DisplayName = "Fiar sube la deuda, entera o sólo la parte que no se pagó con otro medio")]
        public async Task Fiar_SubeLaDeuda()
        {
            Assert.Equal((0m, 50_000m), await EstadoAsync(ana));
            Assert.True((await FiarAsync(3, ana)).Exito);
            Assert.Equal((30_000m, 20_000m), await EstadoAsync(ana));

            var r = await VenderAsync(3, ana, new(efectivo, 10_000m), new(cuenta));
            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal((50_000m, 0m), await EstadoAsync(ana));
        }

        [Fact(DisplayName = "Llega justo hasta el límite, y por un centavo ya no")]
        public async Task Limite_JustoYPorUnCentavo()
        {
            await CambiarLimiteAsync(ana, 49_999.99m);
            await RechazaAsync($"Ana Pérez tiene disponible {49_999.99m:C2} y se quieren fiar {50_000m:C2}.", 5, ana);
            await CambiarLimiteAsync(ana, 50_000m);
            Assert.True((await FiarAsync(5, ana)).Exito);
            await RechazaAsync($"Ana Pérez tiene disponible {0m:C2} y se quieren fiar {10_000m:C2}.", 1, ana);
        }

        [Fact(DisplayName = "El recargo del medio cuenta para el límite y para la deuda")]
        public async Task Recargo_CuentaParaElLimite()
        {
            await Base.HabilitarCuentaCorrienteAsync(10m);
            await RechazaAsync($"Ana Pérez tiene disponible {50_000m:C2} y se quieren fiar {55_000m:C2}.", 5, ana);
            Assert.True((await FiarAsync(4, ana)).Exito);
            Assert.Equal((44_000m, 6_000m), await EstadoAsync(ana));
        }

        [Fact(DisplayName = "Hace falta un cliente identificado y con cuenta corriente")]
        public async Task ClienteSinCuenta_SeRechaza()
        {
            await RechazaAsync("Para vender con cuenta corriente elegí un cliente.", 1, null);
            int final = (await ClienteService.Instancia.ObtenerConsumidorFinalAsync()).CLIDTO_ID;
            await CambiarLimiteAsync(final, 50_000m);
            try { await RechazaAsync("Para vender con cuenta corriente elegí un cliente.", 1, final); }
            finally { await CambiarLimiteAsync(final, 0m); }
            await RechazaAsync("Bruno no tiene cuenta corriente.", 1, await Base.CrearClienteAsync(0m, "Bruno"));
        }

        [Fact(DisplayName = "Bajar el límite por debajo de la deuda no la cambia: sólo frena nuevas compras")]
        public async Task BajarElLimite_SoloFrenaComprasNuevas()
        {
            await FiarAsync(3, ana);
            await CambiarLimiteAsync(ana, 10_000m);
            Assert.Equal((30_000m, -20_000m), await EstadoAsync(ana));
            await RechazaAsync($"Ana Pérez tiene disponible {0m:C2} y se quieren fiar {10_000m:C2}.", 1, ana);
            Assert.True((await VenderAsync(1, ana, new PagoSolicitud(efectivo))).Exito);
        }

        [Fact(DisplayName = "Sin el permiso de fiar no se ofrece el medio ni se registra la venta")]
        public async Task SinPermiso_NoSeOfreceNiSeRegistra()
        {
            Assert.Contains(await FacadeVentas.Instancia.ObtenerMediosPagoAsync(), m => m.MP_ID == cuenta);
            Base.IniciarSesion(PermisosVenta.Where(p => p != CuentaCorrienteService.PermisoVender).ToArray());

            Assert.DoesNotContain(await FacadeVentas.Instancia.ObtenerMediosPagoAsync(), m => m.MP_ID == cuenta);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => FiarAsync(1, ana));
            await using var db = new Libreria();
            Assert.False(await db.Ventas.AnyAsync());
        }

        [Fact(DisplayName = "Dos puestos que le fían al mismo cliente a la vez no pasan su límite")]
        public async Task DosVentasALaVez_NoPasanElLimite()
        {
            var resultados = await Task.WhenAll(FiarAsync(3, ana), FiarAsync(3, ana));
            Assert.Single(resultados, r => r.Exito);
            Assert.Contains("tiene disponible", resultados.Single(r => !r.Exito).Mensaje);
            Assert.Equal((30_000m, 20_000m), await EstadoAsync(ana));
        }

        [Fact(DisplayName = "No se da de baja a quien debe; sin deuda, sí")]
        public async Task Baja_ConDeuda_SeRechaza()
        {
            Base.IniciarSesion([.. PermisosVenta, "EliminarCliente"]);
            await FiarAsync(3, ana);
            var ex = await Assert.ThrowsAsync<ReglaNegocioException>(() => ClienteService.Instancia.CambiarEstadoAsync(ana, false));
            Assert.Equal($"No se puede dar de baja: debe {30_000m:C2} en su cuenta corriente.", ex.Message);

            int bruno = await Base.CrearClienteAsync(5_000m, "Bruno");
            await ClienteService.Instancia.CambiarEstadoAsync(bruno, false);
            await using var db = new Libreria();
            Assert.Equal(new[] { (ana, true), (bruno, false) }, (await db.Clientes.Where(c => c.CLI_ID == ana || c.CLI_ID == bruno)
                .OrderBy(c => c.CLI_ID).ToListAsync()).Select(c => (c.CLI_ID, c.CLI_Activo)));
        }

        [Fact(DisplayName = "Una baja durante la venta fiada nunca deja un cliente inactivo con deuda")]
        public async Task BajaDuranteLaVenta_NoDejaInactivoConDeuda()
        {
            Base.IniciarSesion([.. PermisosVenta, "EliminarCliente"]);
            for (int i = 0; i < 5; i++)
            {
                int cliente = await Base.CrearClienteAsync(10_000m, $"Cliente {i}");
                var venta = FiarAsync(1, cliente);
                var baja = Record.ExceptionAsync(() => ClienteService.Instancia.CambiarEstadoAsync(cliente, false));
                bool vendio = (await venta).Exito, dioDeBaja = await baja == null;
                Assert.True(vendio != dioDeBaja, $"venta {vendio}, baja {dioDeBaja}");
            }
        }
    }
}
