using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Devolver al proveedor lo que entregó. Parte de una orden de 10 recibida en dos entregas: 6 a $ 100 (remito R-1) y 4 a $ 120.
    /// </summary>
    public class DevolucionesProveedorTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private const string Permiso = "DevolverProveedor", AnularEntrega = "AnularRecepcionOrden";
        private static DevolucionProveedorService Devoluciones => DevolucionProveedorService.Instancia;
        private int orden;
        private List<RecibidoParaDevolverDTO> recibidos = [];

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, Permiso, AnularEntrega]);
            orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            Assert.True((await RecibirAsync(orden, 6, 100m)).Exito);
            Assert.True((await RecibirAsync(orden, 4, 120m)).Exito);
            await using (var db = new Libreria())
                await db.RecepcionesOrden.Where(r => r.REC_Detalles.Any(d => d.DRE_Cantidad == 6)).ExecuteUpdateAsync(s => s.SetProperty(r => r.REC_Remito, "R-1"));
            recibidos = (await Devoluciones.ObtenerRecibidosAsync(Proveedor)).OrderByDescending(r => r.Recibidas).ToList();
        }

        private Task<ResultadoOperacion> RegistrarAsync(params (int, int)[] lineas) => Devoluciones.RegistrarAsync(new DevolucionProveedorSolicitud
        {
            ProveedorId = Proveedor, Motivo = MotivoDevolucionProveedor.Fallado, Observaciones = "  Tapas despegadas ", Lineas = lineas,
        });

        /// <summary>Devuelve esa cantidad de la primera entrega.</summary>
        private async Task<int> DevolverAsync(int cantidad = 2)
        {
            var r = await RegistrarAsync((recibidos[0].RenglonId, cantidad));
            Assert.True(r.Exito, r.Mensaje);
            return r.Id;
        }

        private static async Task<DevolucionProveedorDTO> UnaAsync(int id) => (await Devoluciones.ObtenerAsync()).Single(d => d.DevolucionId == id);

        private static async Task<List<MovimientoStock>> MovimientosAsync()
        {
            await using var db = new Libreria();
            return await db.MovimientosStock.AsNoTracking().OrderBy(m => m.MOV_ID).ToListAsync();
        }

        private static async Task FijarStockAsync(int libro, int stock)
        {
            await using var db = new Libreria();
            await db.Libros.Where(l => l.LIB_ID == libro).ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Stock, stock));
        }

        private static void Bien(ResultadoOperacion r) => Assert.True(r.Exito, r.Mensaje);
        private static void Rechaza(ResultadoOperacion r, string mensaje) => Assert.Equal((false, mensaje), (r.Exito, r.Mensaje));

        private async Task<(int YaDevueltas, int Maximo)> DePrimeraAsync()
        {
            var r = (await Devoluciones.ObtenerRecibidosAsync(Proveedor)).Single(x => x.RenglonId == recibidos[0].RenglonId);
            return (r.YaDevueltas, r.Maximo);
        }

        [Fact(DisplayName = "Se ofrece cada renglón entregado, con su remito, costo y cuánto se puede devolver")]
        public async Task Recibidos()
        {
            Assert.Equal(2, recibidos.Count);
            var r = recibidos[0];
            Assert.Equal((orden, Libro, "R-1", 6, 0, 10, 100m, 6), (r.OrdenId, r.LibroId, r.Remito, r.Recibidas, r.YaDevueltas, r.Stock, r.Costo, r.Maximo));
            Assert.Equal(120m, recibidos[1].Costo);
            Assert.Equal(r.RenglonId, Assert.Single(await Devoluciones.ObtenerRecibidosAsync(Proveedor, r.RecepcionId)).RenglonId);
            Assert.Empty(await Devoluciones.ObtenerRecibidosAsync(await Base.CrearProveedorAsync("Norte")));
        }

        [Fact(DisplayName = "No se ofrecen las entregas anuladas ni los renglones ya devueltos enteros; sin stock se muestran en cero")]
        public async Task Recibidos_LoQueNoQueda()
        {
            await DevolverAsync(6);
            Assert.Equal(recibidos[1].RenglonId, Assert.Single(await Devoluciones.ObtenerRecibidosAsync(Proveedor)).RenglonId);
            await FijarStockAsync(Libro, 0);
            Assert.Equal(0, Assert.Single(await Devoluciones.ObtenerRecibidosAsync(Proveedor)).Maximo);
            await FijarStockAsync(Libro, 4);
            Bien(await Servicio.AnularRecepcionAsync(orden, recibidos[1].RecepcionId, (await LeerAsync(orden)).Version, "Mal cargada"));
            Assert.Empty(await Devoluciones.ObtenerRecibidosAsync(Proveedor));
        }

        [Fact(DisplayName = "Registrar: los libros salen del stock, queda pendiente al costo de cada entrega y la orden no cambia")]
        public async Task Registrar()
        {
            var antes = await FilaAsync(orden);
            var r = await RegistrarAsync((recibidos[1].RenglonId, 1), (recibidos[0].RenglonId, 2));
            Assert.Equal((true, $"Se registró la devolución {DevolucionProveedor.FormatearNumero(r.Id)}: salieron 3 unidad(es) del stock."), (r.Exito, r.Mensaje));

            Assert.Equal(7, await StockAsync(Libro));
            var d = Assert.Single(await Devoluciones.ObtenerAsync());
            Assert.Equal(("PENDIENTE", "Distribuidora Sur", "Fallado", "Tapas despegadas", BaseDePruebas.NombreUsuario, 3, 320m),
                (d.EstadoCodigo, d.Proveedor, d.Motivo, d.Observaciones, d.Usuario, d.Unidades, d.Total));
            var mov = (await MovimientosAsync()).Last();
            Assert.Equal((TipoMovimientoStock.DevolucionProveedor, -3, 10, 7, d.Numero, "Fallado"),
                (mov.MOV_Tipo, mov.MOV_Cantidad, mov.MOV_StockAnterior, mov.MOV_StockResultante, mov.MOV_Referencia, mov.MOV_Motivo));
            var despues = await FilaAsync(orden);
            Assert.Equal((antes.OR_Estado, antes.OR_Version), (despues.OR_Estado, despues.OR_Version));
            Assert.Equal((2, 4), await DePrimeraAsync());
        }

        [Fact(DisplayName = "Lo devuelto no figura como pedido en camino")]
        public async Task NoCuentaEnPedido()
        {
            await DevolverAsync();
            Assert.Equal(0, (await InventarioService.Instancia.ObtenerInventarioAsync(new FiltroInventario())).Single(p => p.LibroId == Libro).EnPedido);
        }

        [Fact(DisplayName = "No se devuelve más de lo que queda de la entrega, y no se guarda nada")]
        public async Task MasDeLoEntregado()
        {
            await DevolverAsync(5);
            Rechaza(await RegistrarAsync((recibidos[1].RenglonId, 1), (recibidos[0].RenglonId, 2)),
                "De \"Rayuela\" se puede devolver 1 de la entrega " + recibidos[0].Entrega + ".");
            Assert.Equal(5, await StockAsync(Libro));
            Assert.Single(await Devoluciones.ObtenerAsync());
        }

        [Fact(DisplayName = "No se devuelve más de lo que hay en stock, sumando las entregas del mismo libro")]
        public async Task MasQueElStock()
        {
            await FijarStockAsync(Libro, 5);
            Rechaza(await RegistrarAsync((recibidos[0].RenglonId, 3), (recibidos[1].RenglonId, 3)),
                "No alcanza el stock para devolver:\n\n• Rayuela: hay 5 y se quieren devolver 6.");
            Assert.Equal(5, await StockAsync(Libro));
            Assert.Empty(await Devoluciones.ObtenerAsync());
        }

        [Fact(DisplayName = "Rechaza datos incompletos, repetidos o de otro proveedor")]
        public async Task DatosInvalidos()
        {
            int id = recibidos[0].RenglonId;
            Rechaza(await RegistrarAsync(), "Indique cuántos libros se devuelven.");
            Rechaza(await RegistrarAsync((id, 0)), "Indique cuántos libros se devuelven.");
            Rechaza(await RegistrarAsync((id, -1), (recibidos[1].RenglonId, 2)), "Las cantidades no pueden ser negativas.");
            Rechaza(await RegistrarAsync((id, 1), (id, 1)), "Hay un renglón repetido en la devolución.");
            Rechaza(await RegistrarAsync((id + 1000, 1)), "Uno de los libros ya no se puede devolver. Vuelva a elegirlos.");
            int norte = await Base.CrearProveedorAsync("Norte");
            Rechaza(await Devoluciones.RegistrarAsync(new() { ProveedorId = norte, Motivo = MotivoDevolucionProveedor.Fallado, Lineas = [(id, 1)] }),
                "Uno de los libros ya no se puede devolver. Vuelva a elegirlos.");
            Rechaza(await Devoluciones.RegistrarAsync(new() { ProveedorId = Proveedor, Motivo = "OTRO", Lineas = [(id, 1)] }), "Elija el motivo de la devolución.");
            Rechaza(await Devoluciones.RegistrarAsync(new() { ProveedorId = Proveedor, Motivo = MotivoDevolucionProveedor.Fallado, Observaciones = new('x', 251), Lineas = [(id, 1)] }),
                "Las observaciones no pueden superar los 250 caracteres.");
            Assert.Equal(10, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Repuesta: los libros vuelven al stock y se pueden devolver otra vez")]
        public async Task Reponer()
        {
            int id = await DevolverAsync();
            Bien(await Devoluciones.ReponerAsync(id));
            var d = await UnaAsync(id);
            Assert.Equal(("REPUESTA", true, BaseDePruebas.NombreUsuario), (d.EstadoCodigo, d.Reingreso, d.UsuarioCierre));
            Assert.Equal(10, await StockAsync(Libro));
            var mov = (await MovimientosAsync()).Last();
            Assert.Equal((TipoMovimientoStock.ReingresoProveedor, 2, d.Numero, "Repuesta por el proveedor"), (mov.MOV_Tipo, mov.MOV_Cantidad, mov.MOV_Referencia, mov.MOV_Motivo));
            Assert.Equal((0, 6), await DePrimeraAsync());
        }

        [Fact(DisplayName = "Acreditada: guarda la nota de crédito y el importe, sin mover stock")]
        public async Task Acreditar()
        {
            int id = await DevolverAsync();
            Rechaza(await Devoluciones.AcreditarAsync(id, "  ", 200m), "Indique el número de la nota de crédito.");
            Rechaza(await Devoluciones.AcreditarAsync(id, "NC-1", 0m), "El importe acreditado debe ser mayor a cero.");
            Bien(await Devoluciones.AcreditarAsync(id, " NC-1 ", 180.5m));
            var d = await UnaAsync(id);
            Assert.Equal(("ACREDITADA", "NC-1", 180.5m, false), (d.EstadoCodigo, d.NotaCredito, d.ImporteAcreditado, d.Reingreso));
            Assert.Equal(8, await StockAsync(Libro));
            Assert.Equal((2, 4), await DePrimeraAsync());
        }

        [Theory(DisplayName = "Rechazada: exige motivo, y los libros vuelven al stock sólo si se indica")]
        [InlineData(true, 10, 0)]
        [InlineData(false, 8, 2)]
        public async Task Rechazar(bool vuelven, int stock, int yaDevueltas)
        {
            int id = await DevolverAsync();
            Rechaza(await Devoluciones.RechazarAsync(id, "no", vuelven), "Indique el motivo del rechazo (al menos 5 caracteres).");
            Bien(await Devoluciones.RechazarAsync(id, "Fuera de término", vuelven));
            var d = await UnaAsync(id);
            Assert.Equal(("RECHAZADA", "Fuera de término", vuelven), (d.EstadoCodigo, d.MotivoCierre, d.Reingreso));
            Assert.Equal(stock, await StockAsync(Libro));
            Assert.Equal(yaDevueltas, (await DePrimeraAsync()).YaDevueltas);
        }

        [Fact(DisplayName = "Anular una pendiente devuelve los libros al stock y conserva el motivo")]
        public async Task Anular()
        {
            int id = await DevolverAsync();
            Rechaza(await Devoluciones.AnularAsync(id, ""), "Indique el motivo de la anulación (al menos 5 caracteres).");
            Bien(await Devoluciones.AnularAsync(id, "Mal cargada"));
            Assert.Equal(("ANULADA", "Mal cargada"), ((await UnaAsync(id)).EstadoCodigo, (await UnaAsync(id)).MotivoCierre));
            Assert.Equal(10, await StockAsync(Libro));
            Assert.Equal((0, 6), await DePrimeraAsync());
        }

        [Fact(DisplayName = "Una devolución termina una sola vez")]
        public async Task YaTerminada()
        {
            int id = await DevolverAsync();
            Bien(await Devoluciones.ReponerAsync(id));
            const string ya = "La devolución ya está repuesta.";
            Rechaza(await Devoluciones.ReponerAsync(id), ya);
            Rechaza(await Devoluciones.AcreditarAsync(id, "NC-1", 1m), ya);
            Rechaza(await Devoluciones.RechazarAsync(id, "Fuera de término", true), ya);
            Rechaza(await Devoluciones.AnularAsync(id, "Mal cargada"), ya);
            Rechaza(await Devoluciones.ReponerAsync(id + 1000), "La devolución ya no existe.");
            Assert.Equal(10, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Una entrega con devoluciones no se anula hasta anular la devolución; la otra sí")]
        public async Task AnularLaEntrega()
        {
            int id = await DevolverAsync();
            async Task<ResultadoOperacion> AnularAsync(int cual) =>
                await Servicio.AnularRecepcionAsync(orden, recibidos[cual].RecepcionId, (await LeerAsync(orden)).Version, "Mal cargada");
            string numero = DevolucionProveedor.FormatearNumero(id);
            Rechaza(await AnularAsync(0), $"No se puede anular la entrega: tiene libros devueltos al proveedor en {numero}. Antes hay que anular la devolución.");
            Assert.Equal(8, await StockAsync(Libro));
            Bien(await AnularAsync(1));
            Bien(await Devoluciones.AnularAsync(id, "Mal cargada"));
            Bien(await AnularAsync(0));
            Assert.Equal(0, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Si la devolución ya terminó, la entrega no se puede anular")]
        public async Task AnularLaEntrega_Terminada()
        {
            int id = await DevolverAsync();
            Bien(await Devoluciones.ReponerAsync(id));
            Rechaza(await Servicio.AnularRecepcionAsync(orden, recibidos[0].RecepcionId, (await LeerAsync(orden)).Version, "Mal cargada"),
                $"No se puede anular la entrega: tiene libros devueltos al proveedor en {DevolucionProveedor.FormatearNumero(id)}, que ya tiene respuesta.");
        }

        [Fact(DisplayName = "Dos personas devuelven lo mismo a la vez: entra una sola")]
        public async Task Simultaneas()
        {
            var r = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => RegistrarAsync((recibidos[0].RenglonId, 4)))));
            Assert.Single(r, x => x.Exito);
            Assert.Equal(6, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Dos respuestas a la vez: vale una sola y el stock vuelve una vez")]
        public async Task RespuestasSimultaneas()
        {
            int id = await DevolverAsync();
            var r = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => Devoluciones.ReponerAsync(id))));
            Assert.Single(r, x => x.Exito);
            Assert.Equal(10, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Sin el permiso no se registra, resuelve ni anula")]
        public async Task SinPermiso()
        {
            int id = await DevolverAsync();
            Base.IniciarSesion(BaseDePruebas.PermisosOrden);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => RegistrarAsync((recibidos[0].RenglonId, 1)));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Devoluciones.ReponerAsync(id));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Devoluciones.AcreditarAsync(id, "NC-1", 1m));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Devoluciones.RechazarAsync(id, "Fuera de término", true));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Devoluciones.AnularAsync(id, "Mal cargada"));
            Assert.Equal(8, await StockAsync(Libro));
        }

        [Fact(DisplayName = "La lista se filtra por estado y proveedor, la más nueva primero")]
        public async Task Filtros()
        {
            int a = await DevolverAsync(1), c = await DevolverAsync(1);
            Bien(await Devoluciones.ReponerAsync(a));
            Assert.Equal(new[] { c, a }, (await Devoluciones.ObtenerAsync()).Select(d => d.DevolucionId));
            Assert.Equal(c, Assert.Single(await Devoluciones.ObtenerAsync(EstadoDevolucionProveedor.Pendiente)).DevolucionId);
            Assert.Empty(await Devoluciones.ObtenerAsync(proveedorId: Proveedor + 1000));
            Assert.Equal(1, await Devoluciones.ContarPendientesAsync());
        }

        [Fact(DisplayName = "El PDF trae número, proveedor, motivo, libros, remito y total")]
        public async Task Pdf()
        {
            int id = await DevolverAsync();
            var (nombre, contenido) = (await Devoluciones.GenerarPdfAsync(id))!.Value;
            string numero = DevolucionProveedor.FormatearNumero(id);
            Assert.Equal($"{numero}.pdf", nombre);
            string t = iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(new iTextSharp.text.pdf.PdfReader(contenido), 1);
            foreach (string esperado in new[] { numero, "Distribuidora Sur", "Fallado", "Tapas despegadas", "Rayuela", "R-1", "2 unidades" }) Assert.Contains(esperado, t);
            Assert.DoesNotContain("ANULADA", t);
            Bien(await Devoluciones.AnularAsync(id, "Mal cargada"));
            contenido = (await Devoluciones.GenerarPdfAsync(id))!.Value.Contenido;
            Assert.Contains("ANULADA", iTextSharp.text.pdf.parser.PdfTextExtractor.GetTextFromPage(new iTextSharp.text.pdf.PdfReader(contenido), 1));
            Assert.Null(await Devoluciones.GenerarPdfAsync(id + 1000));
        }

        [Fact(DisplayName = "Compras por proveedor suma lo devuelto a su costo, sin las anuladas")]
        public async Task Reporte()
        {
            Bien(await RegistrarAsync((recibidos[0].RenglonId, 2), (recibidos[1].RenglonId, 1)));
            Bien(await Devoluciones.AnularAsync(await DevolverAsync(1), "Mal cargada"));
            Bien(await Devoluciones.ReponerAsync(await DevolverAsync(1)));
            var f = Assert.Single((await ReporteService.Instancia.GenerarAsync(new ParametrosReporte
            {
                Tipo = TipoReporte.ComprasPorProveedor, Desde = DateTime.Today, Hasta = DateTime.Today,
            })).Filas.Cast<ComprasProveedorDTO>());
            Assert.Equal((10, 1_080m, 4, 420m), (f.UnidadesRecibidas, f.MontoRecibido, f.UnidadesDevueltas, f.MontoDevuelto));
        }
    }
}
