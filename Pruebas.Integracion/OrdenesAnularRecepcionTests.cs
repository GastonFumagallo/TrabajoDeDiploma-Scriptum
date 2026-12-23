using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Anular una entrega mal cargada: sale del stock, deja de contar en la orden y queda en el historial.</summary>
    public class OrdenesAnularRecepcionTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private const string Mal = "Remito mal cargado";
        private int orden;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden"]);
            orden = await CrearOrdenAsync(10);
            await EmitirAsync(orden);
        }

        private static async Task<int> UltimaAsync(int id) => (await Servicio.ObtenerRecepcionesAsync(id)).Last().RecepcionId;

        private static async Task<ResultadoOperacion> AnularAsync(int id, int recepcion, int? version = null) =>
            await Servicio.AnularRecepcionAsync(id, recepcion, version ?? (await LeerAsync(id)).Version, Mal);

        private static async Task AnularUltimaAsync(int id)
        {
            var r = await AnularAsync(id, await UltimaAsync(id));
            Assert.True(r.Exito, r.Mensaje);
        }

        private static async Task RecibirBienAsync(int id, int cantidad, decimal costo = 100m)
        {
            var r = await RecibirAsync(id, cantidad, costo);
            Assert.True(r.Exito, r.Mensaje);
        }

        private static async Task FijarStockAsync(int libro, int stock)
        {
            await using var db = new Libreria();
            await db.Libros.Where(l => l.LIB_ID == libro).ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Stock, stock));
        }

        private static async Task<List<MovimientoStock>> MovimientosAsync()
        {
            await using var db = new Libreria();
            return await db.MovimientosStock.AsNoTracking().OrderBy(m => m.MOV_ID).ToListAsync();
        }

        [Fact(DisplayName = "Anular la única entrega: vuelve a esperar todo y el historial queda")]
        public async Task AnularLaUnica()
        {
            await RecibirBienAsync(orden, 6, 120m);
            var r = await AnularAsync(orden, await UltimaAsync(orden));
            Assert.Equal((true, "Se anuló la entrega: salieron 6 unidad(es) del stock. La orden queda solicitada."), (r.Exito, r.Mensaje));

            var o = await LeerAsync(orden);
            var item = o.Items.Single();
            Assert.Equal((EstadoOrden.Solicitada, 0m, true, (DateTime?)null, (string?)null),
                (o.EstadoCodigo, o.MontoRecibido, o.TieneRecepciones, o.FechaRecepcion, o.UsuarioRecepcion));
            Assert.Equal((0, 10, 100m), (item.YaRecibida, item.Pendiente, item.CostoEsperado));
            Assert.Equal(0, await StockAsync(Libro));
            var producto = (await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario())).Single(p => p.LibroId == Libro);
            Assert.Equal(10, producto.EnPedido);
            Assert.Equal(0, Assert.Single(await Servicio.ObtenerOrdenesAsync(new FiltroOrdenes { Estado = null })).UnidadesRecibidas);

            var rec = Assert.Single(await Servicio.ObtenerRecepcionesAsync(orden));
            Assert.Equal((true, BaseDePruebas.NombreUsuario, Mal, 6), (rec.Anulada, rec.UsuarioAnulacion, rec.MotivoAnulacion, rec.Unidades));
            Assert.NotNull(rec.FechaAnulacion);
        }

        [Fact(DisplayName = "Anular la segunda de dos: queda lo de la primera, con su costo, fecha y usuario")]
        public async Task AnularUnaDeDos()
        {
            await RecibirBienAsync(orden, 6);
            await RecibirBienAsync(orden, 4, 120m);
            await AnularUltimaAsync(orden);

            var o = await LeerAsync(orden);
            var primera = (await Servicio.ObtenerRecepcionesAsync(orden))[0];
            Assert.Equal((EstadoOrden.RecibidaParcial, 600m, (DateTime?)primera.Fecha, primera.Usuario),
                (o.EstadoCodigo, o.MontoRecibido, o.FechaRecepcion, o.UsuarioRecepcion));
            Assert.Equal((6, 4, 100m), (o.Items.Single().YaRecibida, o.Items.Single().Pendiente, o.Items.Single().CostoEsperado));
            Assert.Equal(6, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Anular la primera de dos: la fecha de la orden sigue siendo la de la última vigente")]
        public async Task AnularLaPrimera()
        {
            await RecibirBienAsync(orden, 6);
            await RecibirBienAsync(orden, 4);
            var recepciones = await Servicio.ObtenerRecepcionesAsync(orden);
            Assert.True((await AnularAsync(orden, recepciones[0].RecepcionId)).Exito);
            var o = await LeerAsync(orden);
            Assert.Equal((EstadoOrden.RecibidaParcial, (DateTime?)recepciones[1].Fecha), (o.EstadoCodigo, o.FechaRecepcion));
            Assert.Equal(4, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Dos libros: si sigue faltando uno, la orden queda abierta aunque el otro sobre")]
        public async Task AnularNoCompensaEntreLibros()
        {
            int otro = await Base.CrearLibroAsync(200m, 0);
            int doble = await Base.CrearOrdenAsync(Proveedor, (Libro, 5, 100m), (otro, 5, 100m));
            var items = (await LeerAsync(doble)).Items.OrderBy(i => i.LibroId).Select(i => i.DetalleId!.Value).ToArray();
            foreach (var (item, cantidad) in new[] { (items[0], 10), (items[1], 5) })
                Assert.True((await Servicio.RecibirAsync(new RecepcionOrdenSolicitud
                {
                    OrdenId = doble, Version = (await LeerAsync(doble)).Version, Lineas = [(item, cantidad, 100m)],
                })).Exito);
            Assert.Equal(EstadoOrden.Recibida, (await LeerAsync(doble)).EstadoCodigo);
            await AnularUltimaAsync(doble);
            Assert.Equal(EstadoOrden.RecibidaParcial, (await LeerAsync(doble)).EstadoCodigo);
        }

        [Fact(DisplayName = "Anular una entrega de más no reabre la orden")]
        public async Task AnularLaDeMas()
        {
            await RecibirBienAsync(orden, 6);
            await RecibirBienAsync(orden, 10);
            var primera = (await Servicio.ObtenerRecepcionesAsync(orden))[0];
            Assert.True((await AnularAsync(orden, primera.RecepcionId)).Exito);
            Assert.Equal(EstadoOrden.Recibida, (await LeerAsync(orden)).EstadoCodigo);
            Assert.Equal(10, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Anular reabre una orden cerrada con faltante")]
        public async Task ReabreElCierreConFaltante()
        {
            await RecibirBienAsync(orden, 6);
            Assert.True((await Servicio.CerrarConFaltanteAsync(orden, (await LeerAsync(orden)).Version, "Agotado")).Exito);
            await AnularUltimaAsync(orden);
            var o = await LeerAsync(orden);
            Assert.Equal((EstadoOrden.Solicitada, (string?)null), (o.EstadoCodigo, o.MotivoCierre));
        }

        [Fact(DisplayName = "Deja el movimiento de stock con la orden y el motivo")]
        public async Task DejaElMovimiento()
        {
            await RecibirBienAsync(orden, 6);
            await AnularUltimaAsync(orden);
            var m = (await MovimientosAsync()).Last();
            Assert.Equal((TipoMovimientoStock.AnulacionRecepcion, -6, 6, 0), (m.MOV_Tipo, m.MOV_Cantidad, m.MOV_StockAnterior, m.MOV_StockResultante));
            Assert.Equal((OrdenReposicion.FormatearNumero(orden), "Anulación de recepción", Mal, BaseDePruebas.NombreUsuario),
                (m.MOV_Referencia, m.MOV_Motivo, m.MOV_Observacion, m.MOV_Usuario));
        }

        [Fact(DisplayName = "Si de un libro no alcanza el stock, no se anula nada y se dice cuál")]
        public async Task NoAlcanzaElStock()
        {
            int otro = await Base.CrearLibroAsync(200m, 0);
            int doble = await Base.CrearOrdenAsync(Proveedor, (Libro, 5, 100m), (otro, 5, 100m));
            await RecibirBienAsync(doble, 5);
            await FijarStockAsync(otro, 2);
            int version = (await LeerAsync(doble)).Version, movimientos = (await MovimientosAsync()).Count;

            var r = await AnularAsync(doble, await UltimaAsync(doble));
            Assert.False(r.Exito);
            Assert.Contains("Rayuela: hay 2 y hacen falta 5", r.Mensaje);
            Assert.Equal((5, 2, movimientos), (await StockAsync(Libro), await StockAsync(otro), (await MovimientosAsync()).Count));
            var o = await LeerAsync(doble);
            Assert.Equal((EstadoOrden.Recibida, version, 1_000m), (o.EstadoCodigo, o.Version, o.MontoRecibido));
            Assert.False((await Servicio.ObtenerRecepcionesAsync(doble)).Single().Anulada);

            await FijarStockAsync(Libro, 1);
            r = await AnularAsync(doble, await UltimaAsync(doble));
            Assert.Contains("hay 1 y hacen falta 5", r.Mensaje);
            Assert.Contains("hay 2 y hacen falta 5", r.Mensaje);
        }

        [Fact(DisplayName = "La misma anulación desde dos puestos descuenta una sola vez")]
        public async Task DosPuestosALaVez()
        {
            await RecibirBienAsync(orden, 3);
            await RecibirBienAsync(orden, 3);
            int recepcion = await UltimaAsync(orden), version = (await LeerAsync(orden)).Version;
            var r = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => AnularAsync(orden, recepcion, version))));
            Assert.Single(r, x => x.Exito);
            Assert.Single(r, x => x.Desactualizada);
            Assert.Equal(3, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Mientras se vende el mismo libro: sólo una de las dos operaciones encuentra el stock")]
        public async Task MientrasSeVende()
        {
            await RecibirBienAsync(orden, 6);
            int recepcion = await UltimaAsync(orden), version = (await LeerAsync(orden)).Version;
            Base.IniciarSesion([.. PermisosVenta, "AnularRecepcionOrden"]);
            await CajaService.Instancia.AbrirCajaAsync(0m);
            int efectivo = await Base.MedioAsync("Efectivo");

            var anular = Task.Run(() => AnularAsync(orden, recepcion, version));
            var vender = Task.Run(() => FacadeVentas.Instancia.RegistrarVentaAsync(BaseDePruebas.Solicitud(Libro, 1, efectivo)));
            await Task.WhenAll(anular, vender);
            Assert.NotEqual((await anular).Exito, (await vender).Exito);
            Assert.Equal((await anular).Exito ? 0 : 5, await StockAsync(Libro));
        }

        [Fact(DisplayName = "No se anula dos veces, ni la de otra orden, ni sin motivo")]
        public async Task YaAnuladaODeOtraOrden()
        {
            await RecibirBienAsync(orden, 3);
            await RecibirBienAsync(orden, 3);
            int recepcion = await UltimaAsync(orden);
            await AnularUltimaAsync(orden);
            Assert.Equal("La entrega ya estaba anulada.", (await AnularAsync(orden, recepcion)).Mensaje);

            int otra = await CrearOrdenAsync(5);
            await RecibirBienAsync(otra, 2);
            Assert.Equal("La entrega no pertenece a esta orden.", (await AnularAsync(orden, await UltimaAsync(otra))).Mensaje);
            int vigente = (await Servicio.ObtenerRecepcionesAsync(orden))[0].RecepcionId;
            Assert.False((await Servicio.AnularRecepcionAsync(orden, vigente, (await LeerAsync(orden)).Version, "abc")).Exito);
            Assert.Equal(5, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Recibir y cancelar no alcanza: anular tiene su propio permiso")]
        public async Task SinPermiso()
        {
            await RecibirBienAsync(orden, 6);
            Base.IniciarSesion(BaseDePruebas.PermisosOrden);
            int recepcion = await UltimaAsync(orden);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => AnularAsync(orden, recepcion));
            Assert.Equal((6, EstadoOrden.RecibidaParcial), (await StockAsync(Libro), (await LeerAsync(orden)).EstadoCodigo));
        }

        [Fact(DisplayName = "Los costos actualizados por la entrega no se revierten")]
        public async Task NoTocaLosCostos()
        {
            var datos = await LeerAsync(orden);
            Assert.True((await Servicio.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = orden, Version = datos.Version, ActualizarCostos = true, Lineas = [(datos.Items.Single().DetalleId!.Value, 6, 120m)],
            })).Exito);
            await AnularUltimaAsync(orden);
            await using var db = new Libreria();
            Assert.Equal((120m, 120m), (await db.Libros.Where(l => l.LIB_ID == Libro).Select(l => l.LIB_PrecioCosto).SingleAsync(),
                await db.ProveedoresLibros.Where(p => p.LIB_ID == Libro).Select(p => p.PL_PrecioCompra).SingleAsync()));
        }

        [Fact(DisplayName = "Después de anular se carga bien y la orden se completa")]
        public async Task SeVuelveACargar()
        {
            await RecibirBienAsync(orden, 4);
            await AnularUltimaAsync(orden);
            // Sólo faltarían 0 si las 4 anuladas siguieran contando.
            await RecibirBienAsync(orden, 6);
            Assert.Equal(EstadoOrden.RecibidaParcial, (await LeerAsync(orden)).EstadoCodigo);
            await RecibirBienAsync(orden, 4);
            Assert.Equal((EstadoOrden.Recibida, 10), ((await LeerAsync(orden)).EstadoCodigo, await StockAsync(Libro)));
            Assert.Equal(new[] { true, false, false }, (await Servicio.ObtenerRecepcionesAsync(orden)).Select(r => r.Anulada));
        }
    }
}
