using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Cuánto tarda el proveedor según sus órdenes recibidas, y dónde se usa.</summary>
    public class PlazoRealTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private static readonly DateTime Hoy = DateTime.Today;

        /// <summary>Emite una orden por 10 y la recibe entera, con la entrega hace esos días y pedida tantos días antes.</summary>
        private async Task<int> RecibidaAsync(int tardo, int haceDias = 1)
        {
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            Assert.True((await RecibirAsync(orden, 10)).Exito);
            await FecharAsync(orden, tardo, haceDias);
            return orden;
        }

        private static async Task FecharAsync(int orden, int tardo, int haceDias)
        {
            await using var db = new Libreria();
            // Con horas cruzadas: se cuentan días de calendario, no períodos de 24 horas.
            await db.OrdenesReposicion.Where(o => o.OR_ID == orden)
                .ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaSolicitud, Hoy.AddDays(-haceDias - tardo).AddHours(18)));
            await db.RecepcionesOrden.Where(r => r.OR_ID == orden)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.REC_Fecha, Hoy.AddDays(-haceDias).AddHours(9)));
        }

        private async Task RecibidasAsync(params int[] tardaron)
        {
            foreach (int t in tardaron) await RecibidaAsync(t);
        }

        private async Task<PlazoReal?> FichaAsync(int? proveedor = null) =>
            (await ProveedorService.Instancia.ObtenerPorIdAsync(proveedor ?? Proveedor))!.PlazoReal;

        private async Task CargarPlazoAsync(int? plazo)
        {
            await using var db = new Libreria();
            await db.Proveedores.Where(p => p.PROV_ID == Proveedor).ExecuteUpdateAsync(s => s.SetProperty(p => p.PROV_PlazoEntregaDias, plazo));
        }

        [Fact(DisplayName = "La ficha y la emisión muestran cuánto tarda; hacen falta tres órdenes y es de cada proveedor")]
        public async Task Mide()
        {
            await RecibidasAsync(9, 15);
            Assert.Null(await FichaAsync());
            await RecibidasAsync(12);
            var esperado = new PlazoReal(12, 9, 15, 3);
            Assert.Equal(esperado, await FichaAsync());

            int otro = await Base.CrearProveedorAsync("Norte", (Libro, 100m));
            Assert.Null(await FichaAsync(otro));
            var lista = await Servicio.ObtenerProveedoresAsync(true);
            Assert.Equal(esperado, lista.Single(p => p.ProveedorId == Proveedor).PlazoReal);
            Assert.Null(lista.Single(p => p.ProveedorId == otro).PlazoReal);
        }

        [Fact(DisplayName = "No cuentan las abiertas, las que no tienen fecha de pedido ni las de hace más de un año")]
        public async Task NoCuentan()
        {
            await RecibidasAsync(5, 5);
            int abierta = await CrearOrdenAsync();
            await EmitirAsync(abierta);
            Assert.True((await RecibirAsync(abierta, 4)).Exito);
            await FecharAsync(abierta, 5, 1);
            await RecibidaAsync(5, haceDias: 400);
            int sinFecha = await RecibidaAsync(5);
            await using (var db = new Libreria())
                await db.OrdenesReposicion.Where(o => o.OR_ID == sinFecha).ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaSolicitud, (DateTime?)null));
            Assert.Null(await FichaAsync());

            await RecibidaAsync(5, haceDias: 300);
            Assert.Equal(new PlazoReal(5, 5, 5, 3), await FichaAsync());
        }

        [Fact(DisplayName = "Cuenta hasta la última entrega sin anular; en una cerrada con faltante, no hasta el cierre")]
        public async Task UltimaEntrega()
        {
            await RecibidasAsync(4, 4);
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            for (int i = 0; i < 3; i++) Assert.True((await RecibirAsync(orden, 2)).Exito);
            var entregas = (await Servicio.ObtenerRecepcionesAsync(orden)).Select(r => r.RecepcionId).Order().ToList();
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden"]);
            Assert.True((await Servicio.AnularRecepcionAsync(orden, entregas[2], (await LeerAsync(orden)).Version, "Mal cargada")).Exito);
            Assert.True((await Servicio.CerrarConFaltanteAsync(orden, (await LeerAsync(orden)).Version, "Agotado")).Exito);
            await using (var db = new Libreria())
            {
                await db.OrdenesReposicion.Where(o => o.OR_ID == orden).ExecuteUpdateAsync(s => s.SetProperty(o => o.OR_FechaSolicitud, Hoy.AddDays(-20)));
                int[] hace = [18, 13, 5];   // tardó 2 y 7; la anulada, 15; el cierre es hoy
                for (int i = 0; i < 3; i++)
                {
                    int id = entregas[i], dias = hace[i];
                    await db.RecepcionesOrden.Where(r => r.REC_ID == id).ExecuteUpdateAsync(s => s.SetProperty(r => r.REC_Fecha, Hoy.AddDays(-dias)));
                }
            }
            Assert.Equal(new PlazoReal(4, 4, 7, 3), await FichaAsync());
        }

        [Fact(DisplayName = "Mira las últimas diez recibidas, no las primeras")]
        public async Task Ultimas()
        {
            for (int i = 0; i < 3; i++) await RecibidaAsync(40, haceDias: 100);
            for (int i = 0; i < 10; i++) await RecibidaAsync(6, haceDias: 10);
            Assert.Equal(new PlazoReal(6, 6, 6, 10), await FichaAsync());
        }

        [Fact(DisplayName = "Sugerir parámetros usa lo que tarda si no hay plazo cargado, y avisa si el cargado se queda corto")]
        public async Task Sugerencias()
        {
            await RecibidasAsync(7, 7, 7);
            Base.IniciarSesion([.. PermisosVenta, "AjustarStock"]);
            await CajaService.Instancia.AbrirCajaAsync(0m);
            int venta = await Base.VenderAsync(Libro, 30, await Base.MedioAsync("Efectivo"));
            await using (var db = new Libreria())
            {
                await db.Ventas.Where(v => v.VEN_ID == venta).ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, Hoy.AddDays(-10)));
                await db.MovimientosStock.ExecuteUpdateAsync(s => s.SetProperty(m => m.MOV_Fecha, Hoy.AddDays(-200)));
            }

            // 30 vendidas en 90 días: una cada tres. Con 7 de margen y 30 de cobertura.
            var s = Assert.Single(await InventarioService.Instancia.SugerirParametrosAsync(new()));
            Assert.Equal((new ParametrosStock(3, 5, 15), null, 7), (s.Sugerido, s.PlazoEntregaDias, s.PlazoUsado));
            Assert.Equal("Sin plazo cargado: tarda 7 días.", s.AvisoPlazo);
            Assert.StartsWith(s.AvisoPlazo!, s.Aviso);

            await CargarPlazoAsync(1);
            s = Assert.Single(await InventarioService.Instancia.SugerirParametrosAsync(new()));
            Assert.Equal((new ParametrosStock(3, 3, 13), 1), (s.Sugerido, s.PlazoUsado));
            Assert.Contains("Plazo cargado: 1 día; tarda 7.", s.Aviso);
        }

        [Fact(DisplayName = "Guardar la ficha no carga el plazo real por su cuenta")]
        public async Task NoSeGuardaSolo()
        {
            await RecibidasAsync(7, 7, 7);
            Base.IniciarSesion("ModificarProveedor");
            var ficha = (await ProveedorService.Instancia.ObtenerPorIdAsync(Proveedor))!;
            Assert.Null(ficha.PlazoEntregaDias);
            ficha.CUIT = "30-50000001-2";
            for (int d = 0; d < 10 && !Identificadores.EsCuitValido(Identificadores.SoloDigitos(ficha.CUIT)); d++) ficha.CUIT = $"30-50000001-{d}";
            ficha.Telefono = "341 4000000";
            await ProveedorService.Instancia.GuardarAsync(ficha);
            Assert.Null((await ProveedorService.Instancia.ObtenerPorIdAsync(Proveedor))!.PlazoEntregaDias);
        }

        [Fact(DisplayName = "Compras por proveedor muestra el plazo cargado, el real y las facturas con diferencia")]
        public async Task Reporte()
        {
            await RecibidasAsync(6, 8, 10);
            await CargarPlazoAsync(5);
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "RegistrarFacturaProveedor"]);
            var entregas = await FacturaProveedorService.Instancia.ObtenerEntregasSinFacturarAsync(Proveedor);
            for (int i = 0; i < 3; i++)   // $ 1.000 cada una: coincide, coincide con flete, y $ 50 de más
                Assert.True((await FacturaProveedorService.Instancia.RegistrarAsync(new FacturaProveedorSolicitud
                {
                    ProveedorId = Proveedor, Numero = $"A 1-{i + 1}", Fecha = Hoy, Total = i == 0 ? 1_000m : 1_050m, OtrosImportes = i == 1 ? 50m : 0m,
                    DiferenciaAceptada = i == 2 ? 50m : 0m, Recepciones = [entregas[i].RecepcionId],
                })).Exito);

            async Task<ComprasProveedorDTO> FilaDelReporteAsync() => Assert.Single((await ReporteService.Instancia.GenerarAsync(new ParametrosReporte
            {
                Tipo = TipoReporte.ComprasPorProveedor, Desde = Hoy.AddDays(-1), Hasta = Hoy,
            })).Filas.Cast<ComprasProveedorDTO>());
            var f = await FilaDelReporteAsync();
            Assert.Equal((5, 8, 1), (f.PlazoCargado, f.PlazoReal, f.FacturasConDiferencia));

            int conDiferencia = (await FacturaProveedorService.Instancia.ObtenerAsync(FiltroFacturas.ConDiferencia)).Single().FacturaId;
            Assert.True((await FacturaProveedorService.Instancia.AnularAsync(conDiferencia, "Mal cargada")).Exito);
            Assert.Equal(0, (await FilaDelReporteAsync()).FacturasConDiferencia);
        }
    }
}
