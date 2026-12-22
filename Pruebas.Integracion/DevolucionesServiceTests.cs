using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Registrar y anular devoluciones. Escenario habitual: libro de $ 10.000 con 5 en stock.</summary>
    public class DevolucionesServiceTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Motivo = "Ya lo tenía";
        private static readonly CajaService Caja = CajaService.Instancia;
        private static readonly DevolucionesService Servicio = DevolucionesService.Instancia;
        private int libro;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            libro = await Base.CrearLibroAsync(10_000m, 5);
        }

        private async Task<int> VenderAsync(int cantidad, string medio = "Efectivo", decimal descuento = 0m)
        {
            var r = await FacadeVentas.Instancia.RegistrarVentaAsync(
                BaseDePruebas.Solicitud(libro, cantidad, await Base.MedioAsync(medio), descuento));
            Assert.True(r.Exito, r.Mensaje);
            return r.VentaId;
        }

        /// <summary>Arma la solicitud como la pantalla: con el importe que calculó con los datos preparados.</summary>
        private static async Task<SolicitudDevolucion> SolicitudAsync(int venta, int cantidad, int danados = 0, string motivo = Motivo)
        {
            var datos = await Servicio.PrepararAsync(venta);
            var items = new[] { new ItemDevolucion(datos.Lineas.Single().DetalleId, cantidad, danados) };
            return new(venta, datos.CajaId ?? 0, items, motivo, Servicio.Calcular(datos, items).Total);
        }

        private static async Task<ResultadoDevolucion> DevolverAsync(int venta, int cantidad, int danados = 0) =>
            await Servicio.RegistrarAsync(await SolicitudAsync(venta, cantidad, danados));

        private static async Task<bool> IntentarAsync(Func<Task> operacion)
        {
            try { await operacion(); return true; }
            catch (ReglaNegocioException) { return false; }
        }

        private static async Task RechazaAsync(string mensaje, Func<Task> operacion) =>
            Assert.Contains(mensaje, (await Assert.ThrowsAsync<ReglaNegocioException>(operacion)).Message);

        private static async Task<int> VigentesAsync()
        {
            await using var db = new Libreria();
            return await db.Devoluciones.CountAsync(d => !d.DEV_Anulada);
        }

        private static async Task<decimal> EsperadoAsync(int caja) => (await Caja.ObtenerArqueoAsync(caja)).EfectivoEsperado;

        [Fact(DisplayName = "Registrar guarda la devolución, el reintegro contra el pago original y repone el stock")]
        public async Task Registrar_GuardaTodoYReponeStock()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2, descuento: 10m);
            var r = await DevolverAsync(venta, 1);
            Assert.Equal((9_000m, true, caja), (r.Total, r.Reintegros.Single().EsEfectivo, r.CajaId));

            await using var db = new Libreria();
            var d = await db.Devoluciones.Include(x => x.DEV_Detalles).Include(x => x.DEV_Reintegros).SingleAsync();
            Assert.Equal((r.DevolucionId, venta, caja, BaseDePruebas.NombreUsuario, Motivo),
                (d.DEV_ID, d.VEN_ID, d.CAJ_ID, d.DEV_Usuario, d.DEV_Motivo));
            Assert.Equal((10_000m, 9_000m, 0m), (d.DEV_Subtotal, d.DEV_Total, d.DEV_IVA));
            Assert.Equal((1, 0, 9_000m), (d.DEV_Detalles.Single().DDV_Cantidad, d.DEV_Detalles.Single().DDV_Danados, d.DEV_Detalles.Single().DDV_Importe));
            int pago = await db.PagosVenta.Where(p => p.VEN_ID == venta).Select(p => p.PAG_ID).SingleAsync();
            Assert.Equal((pago, 9_000m), (d.DEV_Reintegros.Single().PAG_ID, d.DEV_Reintegros.Single().RDV_Monto));

            var mov = await db.MovimientosStock.SingleAsync(m => m.MOV_Tipo == TipoMovimientoStock.Devolucion);
            Assert.Equal((1, 4, Devolucion.FormatearComprobante(d.DEV_ID)), (mov.MOV_Cantidad, mov.MOV_StockResultante, mov.MOV_Referencia));
            Assert.Equal(4, await StockAsync(libro));
            Assert.Equal(9_000m, await EsperadoAsync(caja));
        }

        [Fact(DisplayName = "Sin permiso o sin sesión no se prepara, no se registra y no se anula")]
        public async Task SinPermisoOSinSesion_SeDeniega()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2);
            int devolucion = (await DevolverAsync(venta, 1)).DevolucionId;
            var solicitud = await SolicitudAsync(venta, 1);

            async Task DeniegaAsync()
            {
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.PrepararAsync(venta));
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.RegistrarAsync(solicitud));
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.AnularAsync(devolucion, Motivo));
                await Assert.ThrowsAsync<AccesoDenegadoException>(() => Servicio.ListarAsync(venta));
            }
            Base.IniciarSesion("RealizarVenta", "AnularVenta");
            await DeniegaAsync();
            Base.CerrarSesion();
            await DeniegaAsync();
            Assert.Equal(1, await VigentesAsync());

            Base.IniciarSesion("VerDetalles");
            Assert.Single(await Servicio.ListarAsync(venta));
        }

        [Fact(DisplayName = "Rechaza solicitudes vacías, con cantidades inválidas, libros ajenos o repetidos")]
        public async Task SolicitudInvalida_SeRechaza()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2);
            int ajeno = (await SolicitudAsync(await VenderAsync(1), 1)).Items[0].DetalleId;
            var buena = await SolicitudAsync(venta, 1);
            int propio = buena.Items[0].DetalleId;

            foreach (var items in new ItemDevolucion[][]
            {
                [], [new(propio, 0, 0)], [new(propio, -1, 0)], [new(propio, 1, 2)], [new(propio, 1, -1)],
                [new(ajeno, 1, 0)], [new(propio, 1, 0), new(propio, 1, 0)],
            })
            {
                var error = await Assert.ThrowsAsync<ValidacionException>(() => Servicio.RegistrarAsync(buena with { Items = items }));
                Assert.Contains("Items", error.Errores.Keys);
            }
            Assert.Equal(0, await VigentesAsync());
        }

        [Fact(DisplayName = "El motivo es obligatorio, de 5 a 250 caracteres")]
        public async Task MotivoInvalido_SeRechaza()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2);
            var buena = await SolicitudAsync(venta, 1);
            int devolucion = (await DevolverAsync(venta, 1)).DevolucionId;
            foreach (var motivo in new[] { "", " abcd ", new string('x', 251) })
            {
                Assert.Contains("Motivo", (await Assert.ThrowsAsync<ValidacionException>(() => Servicio.RegistrarAsync(buena with { Motivo = motivo }))).Errores.Keys);
                Assert.Contains("Motivo", (await Assert.ThrowsAsync<ValidacionException>(() => Servicio.AnularAsync(devolucion, motivo))).Errores.Keys);
            }
            await Servicio.RegistrarAsync(buena with { Motivo = new string('x', 250) });
            Assert.Equal(2, await VigentesAsync());
        }

        [Fact(DisplayName = "No se puede devolver más de lo vendido, contando lo ya devuelto")]
        public async Task MasDeLoVendido_SeRechaza()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2);
            await DevolverAsync(venta, 1);
            var solicitud = await SolicitudAsync(venta, 1);
            await RechazaAsync("De 'Rayuela' se pueden devolver 1 como máximo",
                () => Servicio.RegistrarAsync(solicitud with { Items = [solicitud.Items[0] with { Cantidad = 2 }] }));

            await Servicio.RegistrarAsync(solicitud);
            Assert.Equal("La venta ya se devolvió completa.", (await Servicio.PrepararAsync(venta)).Impedimento);
            await RechazaAsync("ya se devolvió completa", () => Servicio.RegistrarAsync(solicitud));
        }

        [Fact(DisplayName = "Tres devoluciones de a un libro suman lo cobrado")]
        public async Task VariasDevoluciones_SumanElTotal()
        {
            libro = await Base.CrearLibroAsync(33.35m, 5);
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(3, descuento: 7m);   // 100,05 − 7,00 = 93,05
            var importes = new List<decimal>();
            for (int i = 0; i < 3; i++) importes.Add((await DevolverAsync(venta, 1)).Total);
            Assert.Equal(new[] { 31.02m, 31.01m, 31.02m }, importes);
            Assert.Equal(0m, await EsperadoAsync(caja));
            Assert.Equal(5, await StockAsync(libro));
        }

        [Fact(DisplayName = "Con varios libros, cada línea guarda su importe y todas suman el total")]
        public async Task VariosLibros_CadaLineaConSuImporte()
        {
            int otro = await Base.CrearLibroAsync(3_333m, 5);
            await Caja.AbrirCajaAsync(0m);
            var venta = await FacadeVentas.Instancia.RegistrarVentaAsync(new SolicitudVenta
            {
                Pagos = [new(await Base.MedioAsync("Tarjeta de crédito"))],
                Items = [new(libro, 2), new(otro, 1)],
            });
            var datos = await Servicio.PrepararAsync(venta.VentaId);
            var items = datos.Lineas.Select(l => new ItemDevolucion(l.DetalleId, 1, 0)).ToArray();
            decimal total = Servicio.Calcular(datos, items).Total;
            Assert.Equal(14_666.30m, total);   // (10.000 + 3.333) × 1,10
            await Servicio.RegistrarAsync(new(venta.VentaId, datos.CajaId!.Value, items, Motivo, total));

            await using var db = new Libreria();
            Assert.Equal(total, await db.DetallesDevolucion.SumAsync(d => d.DDV_Importe));
            Assert.Equal((4, 5), (await StockAsync(libro), await StockAsync(otro)));
        }

        [Fact(DisplayName = "Los libros dañados se reintegran pero no vuelven al stock")]
        public async Task Danados_NoEntranAlStock()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(3);
            Assert.Equal(20_000m, (await DevolverAsync(venta, 2, danados: 1)).Total);
            Assert.Equal(3, await StockAsync(libro));
            Assert.Equal(10_000m, (await DevolverAsync(venta, 1, danados: 1)).Total);
            Assert.Equal(3, await StockAsync(libro));
            await using var db = new Libreria();
            Assert.Equal(1, await db.MovimientosStock.CountAsync(m => m.MOV_Tipo == TipoMovimientoStock.Devolucion));
        }

        [Theory(DisplayName = "El plazo se cuenta en días de calendario: el día 30 se acepta y el 31 no")]
        [InlineData(30, true)]
        [InlineData(31, false)]
        public async Task Plazo(int dias, bool acepta)
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(1);
            var solicitud = await SolicitudAsync(venta, 1);
            var fecha = DateTime.Today.AddDays(-dias);
            await using (var db = new Libreria())
                await db.Ventas.ExecuteUpdateAsync(s => s.SetProperty(v => v.VEN_Fecha, fecha));

            Assert.Equal(acepta, (await Servicio.PrepararAsync(venta)).Impedimento == null);
            Assert.Equal(acepta, await IntentarAsync(() => Servicio.RegistrarAsync(solicitud)));
            if (!acepta)
                await RechazaAsync($"venció el {DateTime.Today.AddDays(-1):dd/MM/yyyy}", () => Servicio.RegistrarAsync(solicitud));
        }

        [Fact(DisplayName = "Se puede devolver aunque el medio esté inactivo y el libro y el cliente dados de baja")]
        public async Task MedioInactivoYBajas_SeAcepta()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(1);
            await using (var db = new Libreria())
            {
                await db.MetodosPago.ExecuteUpdateAsync(s => s.SetProperty(m => m.MP_Estado, false));
                await db.Libros.ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Activo, false));
                await db.Clientes.ExecuteUpdateAsync(s => s.SetProperty(c => c.CLI_Activo, false));
            }
            try
            {
                await DevolverAsync(venta, 1);
                Assert.Equal(5, await StockAsync(libro));
            }
            finally
            {
                await using var db = new Libreria();
                await db.Clientes.ExecuteUpdateAsync(s => s.SetProperty(c => c.CLI_Activo, true));
            }
        }

        [Fact(DisplayName = "Una venta anulada o inexistente no se puede devolver")]
        public async Task VentaAnuladaOInexistente_SeRechaza()
        {
            await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(1);
            var solicitud = await SolicitudAsync(venta, 1);
            Assert.True((await FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo)).Exito);

            Assert.Equal("La venta está anulada.", (await Servicio.PrepararAsync(venta)).Impedimento);
            await RechazaAsync("La venta está anulada", () => Servicio.RegistrarAsync(solicitud));
            await RechazaAsync("La venta no existe", () => Servicio.PrepararAsync(-1));
            await RechazaAsync("La venta no existe", () => Servicio.RegistrarAsync(solicitud with { VentaId = -1 }));
        }

        [Theory(DisplayName = "Sin caja abierta, o si se abrió otra, no se registra")]
        [InlineData("Efectivo")]
        [InlineData("Tarjeta de crédito")]
        public async Task SinCajaUOtraCaja_SeRechaza(string medio)
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(1, medio);
            var solicitud = await SolicitudAsync(venta, 1);
            await Caja.CerrarCajaAsync(caja, await EsperadoAsync(caja), null);

            Assert.Contains("hace falta una caja abierta", (await Servicio.PrepararAsync(venta)).Impedimento);
            await RechazaAsync($"La caja #{caja} ya no está abierta", () => Servicio.RegistrarAsync(solicitud));
            await Caja.AbrirCajaAsync(50_000m);
            await RechazaAsync($"La caja #{caja} ya no está abierta", () => Servicio.RegistrarAsync(solicitud));
            Assert.Equal(0, await VigentesAsync());
        }

        [Fact(DisplayName = "El efectivo tiene que alcanzar; con tarjeta no hace falta")]
        public async Task EfectivoInsuficiente_SeRechaza()
        {
            int vieja = await Caja.AbrirCajaAsync(0m);
            int enEfectivo = await VenderAsync(1), conTarjeta = await VenderAsync(1, "Tarjeta de crédito");
            await Caja.CerrarCajaAsync(vieja, 10_000m, null);
            int abierta = await Caja.AbrirCajaAsync(9_999.99m);

            await RechazaAsync("No alcanza para devolver", () => DevolverAsync(enEfectivo, 1));
            Assert.Equal(3, await StockAsync(libro));

            Assert.False((await DevolverAsync(conTarjeta, 1)).Reintegros.Single().EsEfectivo);
            Assert.Equal(9_999.99m, await EsperadoAsync(abierta));
        }

        [Fact(DisplayName = "Devolver una venta de una caja cerrada no cambia el arqueo viejo")]
        public async Task VentaDeCajaCerrada_NoCambiaElArqueoViejo()
        {
            int vieja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2);
            await Caja.CerrarCajaAsync(vieja, 20_000m, null);
            var antes = await Caja.ObtenerDetalleCajaAsync(vieja);
            int abierta = await Caja.AbrirCajaAsync(15_000m);

            await DevolverAsync(venta, 1);

            Assert.Equal(5_000m, await EsperadoAsync(abierta));
            var despues = await Caja.ObtenerDetalleCajaAsync(vieja);
            Assert.Equivalent(antes.Caja, despues.Caja, strict: true);
            Assert.Equal(antes.TotalesPorMedio, despues.TotalesPorMedio);
        }

        [Fact(DisplayName = "Si el importe cambió desde que se mostró, se rechaza")]
        public async Task TotalEsperadoDistinto_SeRechaza()
        {
            await Caja.AbrirCajaAsync(0m);
            var solicitud = await SolicitudAsync(await VenderAsync(1), 1);
            await RechazaAsync("El importe a devolver cambió", () => Servicio.RegistrarAsync(solicitud with { TotalEsperado = 9_999.99m }));
            Assert.Equal(0, await VigentesAsync());
        }

        [Fact(DisplayName = "Una venta con devoluciones no se anula; si se anulan las devoluciones, sí")]
        public async Task AnularVentaConDevoluciones_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(2);
            int devolucion = (await DevolverAsync(venta, 1)).DevolucionId;

            Assert.Contains("La venta tiene devoluciones", (await FacadeVentas.Instancia.PrevisualizarAnulacionAsync(venta)).Impedimento);
            var rechazada = await FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo);
            Assert.False(rechazada.Exito);
            Assert.Contains("La venta tiene devoluciones", rechazada.Mensaje);

            await Servicio.AnularAsync(devolucion, Motivo);
            Assert.True((await FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo)).Exito);
            Assert.Equal(5, await StockAsync(libro));
            Assert.Equal(0m, await EsperadoAsync(caja));
        }

        [Fact(DisplayName = "Anular una devolución restituye stock, caja y cantidades, y la conserva con su motivo")]
        public async Task AnularDevolucion_RestituyeStockCajaYCantidades()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(3);
            int devolucion = (await DevolverAsync(venta, 2, danados: 1)).DevolucionId;
            Assert.True((await Servicio.ListarAsync(venta)).Single().PuedeAnularse);

            await Servicio.AnularAsync(devolucion, "  Error de carga ");

            Assert.Equal(2, await StockAsync(libro));
            Assert.Equal(30_000m, await EsperadoAsync(caja));
            Assert.Equal(0, (await Servicio.PrepararAsync(venta)).Lineas.Single().YaDevueltos);
            var listado = (await Servicio.ListarAsync(venta)).Single();
            Assert.Equal((true, "Error de carga", false, "2 × Rayuela", 2, 1, 20_000m),
                (listado.Anulada, listado.MotivoAnulacion, listado.PuedeAnularse, listado.Libros, listado.Unidades, listado.Danados, listado.Total));
            await using var db = new Libreria();
            var mov = await db.MovimientosStock.SingleAsync(m => m.MOV_Tipo == TipoMovimientoStock.AnulacionDevolucion);
            Assert.Equal((-1, Devolucion.FormatearComprobante(devolucion)), (mov.MOV_Cantidad, mov.MOV_Referencia));
        }

        [Fact(DisplayName = "No se anula una devolución dos veces, sin stock o con su caja cerrada")]
        public async Task AnularDevolucion_SinStockOCajaCerradaODosVeces_SeRechaza()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(3);
            int primera = (await DevolverAsync(venta, 1)).DevolucionId, segunda = (await DevolverAsync(venta, 1)).DevolucionId;

            await Servicio.AnularAsync(primera, Motivo);
            await RechazaAsync("ya estaba anulada", () => Servicio.AnularAsync(primera, Motivo));

            await VenderAsync(await StockAsync(libro));   // se vende todo, incluido el devuelto
            await RechazaAsync("'Rayuela' no tiene stock suficiente", () => Servicio.AnularAsync(segunda, Motivo));
            Assert.Equal(1, await VigentesAsync());

            await Caja.CerrarCajaAsync(caja, await EsperadoAsync(caja), null);
            await RechazaAsync("mientras su caja siga abierta", () => Servicio.AnularAsync(segunda, Motivo));
            await Caja.AbrirCajaAsync(0m);
            await RechazaAsync("mientras su caja siga abierta", () => Servicio.AnularAsync(segunda, Motivo));
            Assert.False((await Servicio.ListarAsync(venta)).Single(d => d.Id == segunda).PuedeAnularse);
        }

        [Fact(DisplayName = "Dos devoluciones del último ejemplar a la vez: sólo una se registra")]
        public async Task DosDevolucionesALaVez_NoSuperanLoVendido()
        {
            await Caja.AbrirCajaAsync(100_000m);
            for (int i = 0; i < 5; i++)
            {
                var solicitud = await SolicitudAsync(await VenderAsync(1), 1);
                var resultados = await Task.WhenAll(Enumerable.Range(0, 2)
                    .Select(_ => Task.Run(() => IntentarAsync(() => Servicio.RegistrarAsync(solicitud)))));
                Assert.Single(resultados, r => r);
                Assert.Equal(5, await StockAsync(libro));
            }
        }

        [Fact(DisplayName = "Devolver y anular la misma venta a la vez: gana una sola operación")]
        public async Task DevolucionYAnulacionALaVez_GanaUna()
        {
            await Caja.AbrirCajaAsync(100_000m);
            for (int i = 0; i < 5; i++)
            {
                int venta = await VenderAsync(1);
                var solicitud = await SolicitudAsync(venta, 1);
                var devolucion = Task.Run(() => IntentarAsync(() => Servicio.RegistrarAsync(solicitud)));
                var anulacion = Task.Run(() => FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo));
                await Task.WhenAll(devolucion, anulacion);
                Assert.NotEqual(await devolucion, (await anulacion).Exito);
                Assert.Equal(5, await StockAsync(libro));
            }
        }

        [Fact(DisplayName = "La anulación espera a que se libere la venta, aunque no haya caja abierta")]
        public async Task AnularSinCaja_EsperaElBloqueoDeLaVenta()
        {
            int caja = await Caja.AbrirCajaAsync(0m);
            int venta = await VenderAsync(1, "Tarjeta de crédito");
            await Caja.CerrarCajaAsync(caja, 0m, null);

            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync();
            await DevolucionesService.BloquearVentaAsync(db, venta, default);
            var anulacion = Task.Run(() => FacadeVentas.Instancia.AnularVentaAsync(venta, Motivo));
            await Task.Delay(700);
            Assert.False(anulacion.IsCompleted);

            // Lo que haría una devolución antes de liberar la venta.
            db.Devoluciones.Add(new Devolucion { VEN_ID = venta, CAJ_ID = caja, DEV_Fecha = DateTime.Now, DEV_Usuario = "x", DEV_Motivo = "x" });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            Assert.Contains("La venta tiene devoluciones", (await anulacion).Mensaje);
        }

        [Fact(DisplayName = "Cerrar la caja durante una devolución: entra en el arqueo o se rechaza")]
        public async Task CerrarDuranteUnaDevolucion_NoQuedaAfuera()
        {
            for (int i = 0; i < 5; i++)
            {
                int caja = await Caja.AbrirCajaAsync(0m);
                var solicitud = await SolicitudAsync(await VenderAsync(1), 1);
                var devolucion = Task.Run(() => IntentarAsync(() => Servicio.RegistrarAsync(solicitud)));
                var cierre = Task.Run(() => Caja.CerrarCajaAsync(caja, 10_000m, "Cierre simultáneo"));
                await Task.WhenAll(devolucion, cierre);
                var cerrada = (await Caja.ObtenerDetalleCajaAsync(caja)).Caja;
                Assert.Equal(await devolucion ? (10_000m, 0m) : (0m, 10_000m), (cerrada.DevolucionesEfectivo, cerrada.EfectivoEsperado));
            }
        }

        [Fact(DisplayName = "Una devolución y un egreso por el mismo efectivo: sólo uno gana")]
        public async Task DevolucionYEgresoALaVez_NuncaQuedaNegativo()
        {
            Base.IniciarSesion([.. PermisosVenta, MovimientosCajaService.Permiso]);
            for (int i = 0; i < 5; i++)
            {
                int caja = await Caja.AbrirCajaAsync(0m);
                var solicitud = await SolicitudAsync(await VenderAsync(1), 1);
                var devolucion = Task.Run(() => IntentarAsync(() => Servicio.RegistrarAsync(solicitud)));
                var egreso = Task.Run(() => IntentarAsync(() => MovimientosCajaService.Instancia.RegistrarAsync(
                    new NuevoMovimientoCaja(caja, ConceptoMovimientoCaja.Retiro, 10_000m, null))));
                await Task.WhenAll(devolucion, egreso);
                Assert.NotEqual(await devolucion, await egreso);
                Assert.Equal(0m, await EsperadoAsync(caja));
                await Caja.CerrarCajaAsync(caja, 0m, null);
                await using var db = new Libreria();
                await db.Libros.ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Stock, 5));
            }
        }
    }
}
