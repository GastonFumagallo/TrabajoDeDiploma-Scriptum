using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Entregas parciales: varias recepciones por orden, lo pendiente y el cierre con faltante.</summary>
    public class OrdenesRecepcionTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private int orden;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            orden = await CrearOrdenAsync(10);
            await EmitirAsync(orden);
        }

        private static async Task<ResultadoOperacion> CerrarAsync(int id, string motivo = "Agotado en la editorial") =>
            await Servicio.CerrarConFaltanteAsync(id, (await LeerAsync(id)).Version, motivo);

        private static async Task<ResultadoOperacion> RecibirLineasAsync(int id, string? remito, bool costos, params (int, int, decimal)[] lineas) =>
            await Servicio.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = id, Version = (await LeerAsync(id)).Version, Remito = remito, ActualizarCostos = costos, Lineas = lineas,
            });

        private static async Task<int> MovimientosAsync()
        {
            await using var db = new Libreria();
            return await db.MovimientosStock.CountAsync();
        }

        private async Task<ProductoInventarioDTO> InventarioAsync() =>
            (await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario())).Single(p => p.LibroId == Libro);

        [Fact(DisplayName = "Dos entregas completan la orden, cada una con su remito y su costo")]
        public async Task DosEntregas()
        {
            int item = (await LeerAsync(orden)).Items.Single().DetalleId!.Value;
            Assert.True((await RecibirLineasAsync(orden, " 0001-123 ", true, (item, 6, 100m))).Exito);

            var parcial = await LeerAsync(orden);
            Assert.Equal((EstadoOrden.RecibidaParcial, 6, 4), (parcial.EstadoCodigo, parcial.Items.Single().YaRecibida, parcial.Items.Single().Pendiente));
            Assert.Equal(6, await StockAsync(Libro));

            Assert.True((await RecibirAsync(orden, 4, 120m)).Exito);
            var completa = await LeerAsync(orden);
            Assert.Equal((EstadoOrden.Recibida, 1_080m, (string?)null), (completa.EstadoCodigo, completa.MontoRecibido, completa.MotivoCierre));
            Assert.Equal(10, await StockAsync(Libro));

            var recepciones = await Servicio.ObtenerRecepcionesAsync(orden);
            Assert.Equal(new[] { ("0001-123", 6, 600m), ((string?)null, 4, 480m) }, recepciones.Select(r => (r.Remito, r.Unidades, r.Monto)));
            Assert.All(recepciones, r => Assert.Equal(BaseDePruebas.NombreUsuario, r.Usuario));
            Assert.Equal(("Rayuela", 4, 120m, 480m), recepciones[1].Lineas.Select(l => (l.Titulo, l.Cantidad, l.Costo, l.Subtotal)).Single());

            await using var db = new Libreria();
            var movimientos = await db.MovimientosStock.OrderBy(m => m.MOV_ID).ToListAsync();
            Assert.Equal(new[] { 6, 4 }, movimientos.Select(m => m.MOV_Cantidad));
            Assert.All(movimientos, m => Assert.Equal(OrdenReposicion.FormatearNumero(orden), m.MOV_Referencia));
            var fila = Assert.Single(await Servicio.ObtenerOrdenesAsync(new FiltroOrdenes { Estado = null }));
            Assert.Equal((10, 10), (fila.Unidades, fila.UnidadesRecibidas));
        }

        [Fact(DisplayName = "La segunda entrega propone el costo de la última, no el pactado al pedir")]
        public async Task LaSegundaEntregaProponeElUltimoCosto()
        {
            Assert.Equal(100m, (await LeerAsync(orden)).Items.Single().CostoEsperado);
            Assert.True((await RecibirAsync(orden, 3, 110m)).Exito);
            Assert.True((await RecibirAsync(orden, 3, 120m)).Exito);
            var item = (await LeerAsync(orden)).Items.Single();
            Assert.Equal((100m, 120m), (item.CostoUnitario, item.CostoEsperado));
        }

        [Fact(DisplayName = "La misma entrega cargada desde dos puestos suma una sola vez")]
        public async Task LaMismaEntregaDosVeces_SumaUnaSola()
        {
            int version = (await LeerAsync(orden)).Version;
            var r = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => RecibirAsync(orden, 6, version: version))));
            Assert.Single(r, x => x.Exito);
            Assert.Single(r, x => x.Desactualizada);
            Assert.Equal((6, 1), (await StockAsync(Libro), (await Servicio.ObtenerRecepcionesAsync(orden)).Count));
        }

        [Fact(DisplayName = "Dos entregas parciales iguales seguidas: la segunda con la versión vieja se rechaza")]
        public async Task SegundaParcialConVersionVieja_SeRechaza()
        {
            Assert.True((await RecibirAsync(orden, 3)).Exito);
            int version = (await LeerAsync(orden)).Version;
            Assert.True((await RecibirAsync(orden, 3, version: version)).Exito);
            Assert.True((await RecibirAsync(orden, 3, version: version)).Desactualizada);
            Assert.Equal(6, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Cerrar con faltante termina la orden sin mover stock")]
        public async Task CerrarConFaltante()
        {
            await RecibirAsync(orden, 6);
            await RecibirAsync(orden, 3);
            Assert.True((await CerrarAsync(orden)).Exito);
            var o = await LeerAsync(orden);
            Assert.Equal((EstadoOrden.Recibida, "Agotado en la editorial"), (o.EstadoCodigo, o.MotivoCierre));
            Assert.Equal((9, 2), (await StockAsync(Libro), await MovimientosAsync()));
            Assert.Equal(0, (await InventarioAsync()).EnPedido);
        }

        [Fact(DisplayName = "Lo que sobra de un libro no compensa lo que falta de otro")]
        public async Task SobraUnoYFaltaOtro()
        {
            int otro = await Base.CrearLibroAsync(300m, 0);
            int id = await Base.CrearOrdenAsync(Proveedor, (Libro, 5, 100m), (otro, 5, 100m));
            var items = (await LeerAsync(id)).Items;
            int De(int libro) => items.Single(i => i.LibroId == libro).DetalleId!.Value;
            Assert.True((await RecibirLineasAsync(id, null, false, (De(Libro), 7, 100m), (De(otro), 3, 100m))).Exito);
            var o = await LeerAsync(id);
            Assert.Equal(EstadoOrden.RecibidaParcial, o.EstadoCodigo);
            Assert.Equal((0, 2), (o.Items.Single(i => i.LibroId == Libro).Pendiente, o.Items.Single(i => i.LibroId == otro).Pendiente));
        }

        [Fact(DisplayName = "Una orden con libros recibidos no se cancela, y una sin recibir no se cierra con faltante")]
        public async Task OperacionesQueNoCorresponden()
        {
            Assert.False((await CerrarAsync(orden)).Exito);
            await RecibirAsync(orden, 6);
            var r = await Servicio.CancelarAsync(orden, (await LeerAsync(orden)).Version, Motivo);
            Assert.Equal((false, false), (r.Exito, r.Desactualizada));
            Assert.Equal(EstadoOrden.RecibidaParcial, (await FilaAsync(orden)).OR_Estado);
        }

        [Theory(DisplayName = "Recepciones inválidas se rechazan sin cambiar nada")]
        [InlineData("cero")]
        [InlineData("repetido")]
        [InlineData("ajeno")]
        [InlineData("cantidad negativa")]
        [InlineData("costo negativo")]
        [InlineData("remito largo")]
        public async Task RecepcionInvalida(string caso)
        {
            int item = (await LeerAsync(orden)).Items.Single().DetalleId!.Value;
            int ajeno = (await LeerAsync(await CrearOrdenAsync())).Items.Single().DetalleId!.Value;
            var r = caso switch
            {
                "cero" => await RecibirLineasAsync(orden, null, true, (item, 0, 100m)),
                "repetido" => await RecibirLineasAsync(orden, null, true, (item, 1, 100m), (item, 1, 100m)),
                "ajeno" => await RecibirLineasAsync(orden, null, true, (item, 1, 100m), (ajeno, 1, 100m)),
                "cantidad negativa" => await RecibirLineasAsync(orden, null, true, (item, -1, 100m)),
                "costo negativo" => await RecibirLineasAsync(orden, null, true, (item, 1, -1m)),
                _ => await RecibirLineasAsync(orden, new string('1', 31), true, (item, 1, 100m)),
            };
            Assert.False(r.Exito);
            Assert.False(r.Desactualizada);
            Assert.Equal((0, 0, EstadoOrden.Solicitada), (await StockAsync(Libro), await MovimientosAsync(), (await FilaAsync(orden)).OR_Estado));
            Assert.Empty(await Servicio.ObtenerRecepcionesAsync(orden));
        }

        [Fact(DisplayName = "Se recibe aunque el libro y el proveedor se hayan dado de baja después de emitir")]
        public async Task LibroYProveedorDadosDeBaja()
        {
            await using (var db = new Libreria())
            {
                await db.Libros.ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Activo, false));
                await db.Proveedores.ExecuteUpdateAsync(s => s.SetProperty(p => p.PROV_Activo, false));
            }
            Assert.True((await RecibirAsync(orden, 10)).Exito);
            Assert.Equal(10, await StockAsync(Libro));
        }

        [Theory(DisplayName = "Los costos se actualizan sólo si se elige")]
        [InlineData(true, 120)]
        [InlineData(false, 100)]
        public async Task ActualizarCostos(bool actualizar, int esperado)
        {
            int item = (await LeerAsync(orden)).Items.Single().DetalleId!.Value;
            Assert.True((await RecibirLineasAsync(orden, null, actualizar, (item, 6, 120m))).Exito);
            await using var db = new Libreria();
            Assert.Equal(((decimal)esperado, (decimal)esperado),
                ((await db.Libros.SingleAsync()).LIB_PrecioCosto, (await db.ProveedoresLibros.SingleAsync()).PL_PrecioCompra));
        }

        [Fact(DisplayName = "En pedido cuenta sólo lo que falta llegar, y se vuelve a sugerir lo que se vende")]
        public async Task EnPedido_CuentaSoloLoPendiente()
        {
            await RecibirAsync(orden, 6);
            var p = await InventarioAsync();
            Assert.Equal((6, 4, 0), (p.Stock, p.EnPedido, p.CantidadSugerida));

            await using (var db = new Libreria())
                await db.Libros.ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Stock, 3));
            Assert.Equal(3, (await InventarioAsync()).CantidadSugerida);
            Assert.Equal(3, (await Servicio.SugerirItemsAsync(new[] { Libro }, Proveedor)).Single().CantidadPedida);
        }

        [Fact(DisplayName = "Al reabrir un borrador, sus propias unidades no cuentan como pedidas en otras órdenes")]
        public async Task ElBorradorNoSeCuentaASiMismo()
        {
            int borrador = await CrearOrdenAsync(7);
            Assert.Equal(17, (await InventarioAsync()).EnPedido);
            var sinElla = await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario(), excluirOrdenId: borrador);
            Assert.Equal(10, sinElla.Single().EnPedido);
        }

        [Fact(DisplayName = "Cerrar con faltante exige el permiso de cancelar")]
        public async Task CerrarSinPermiso_SeDeniega()
        {
            await RecibirAsync(orden, 6);
            Base.IniciarSesion(Generar, Recibir);
            Assert.Equal(Cancelar, (await Assert.ThrowsAsync<AccesoDenegadoException>(() => CerrarAsync(orden))).Permiso);
            Assert.Equal(EstadoOrden.RecibidaParcial, (await FilaAsync(orden)).OR_Estado);
        }
    }
}
