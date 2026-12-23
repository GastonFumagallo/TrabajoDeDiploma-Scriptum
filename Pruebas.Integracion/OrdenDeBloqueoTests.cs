using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Ventas y anulaciones mueven el stock en el mismo orden de libros que las recepciones (LIB_ID ascendente):
    /// si se cruzan, una espera a la otra y SQL Server no aborta ninguna por deadlock.
    /// </summary>
    public class OrdenDeBloqueoTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private int libroA, libroB, medio;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await CajaService.Instancia.AbrirCajaAsync(0m);
            libroA = await Base.CrearLibroAsync(10_000m, 5);
            libroB = await Base.CrearLibroAsync(20_000m, 5);
            medio = await Base.MedioAsync("Transferencia");
        }

        [Fact(DisplayName = "Vender B y A mientras se reciben A y B: se registran las dos operaciones")]
        public async Task VentaYRecepcionCruzadas_NoSeBloquean()
        {
            var resultado = await CruzarConRecepcionAsync(VenderBYAAsync);

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(5 - 1 + 10, await StockAsync(libroA));
            Assert.Equal(5 - 2 + 10, await StockAsync(libroB));
        }

        [Fact(DisplayName = "Anular una venta de B y A mientras se reciben A y B: se registran las dos operaciones")]
        public async Task AnulacionYRecepcionCruzadas_NoSeBloquean()
        {
            int venta = (await VenderBYAAsync()).VentaId;

            var resultado = await CruzarConRecepcionAsync(() => FacadeVentas.Instancia.AnularVentaAsync(venta, "Error de carga"));

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(5 + 10, await StockAsync(libroA));
            Assert.Equal(5 + 10, await StockAsync(libroB));
        }

        [Fact(DisplayName = "Anular una entrega de B y A mientras se reciben A y B: se registran las dos operaciones")]
        public async Task AnularEntregaYRecepcionCruzadas_NoSeBloquean()
        {
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden"]);
            var servicio = OrdenReposicionService.Instancia;
            int orden = await Base.CrearOrdenAsync(await Base.CrearProveedorAsync("Sur"), (libroB, 2, 100m), (libroA, 1, 100m));
            var datos = (await servicio.ObtenerOrdenAsync(orden))!;
            var recibir = await servicio.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = orden, Version = datos.Version,
                Lineas = [.. datos.Items.OrderBy(i => i.DetalleId).Select(i => (i.DetalleId!.Value, i.CantidadPedida, 100m))],
            });
            Assert.True(recibir.Exito, recibir.Mensaje);
            int recepcion = (await servicio.ObtenerRecepcionesAsync(orden)).Single().RecepcionId, version = (await servicio.ObtenerOrdenAsync(orden))!.Version;

            // La recepción guarda los renglones por libro. Se invierten para que el orden dependa sólo de la anulación.
            await using (var db = new Libreria())
            {
                var renglones = await db.DetallesRecepcion.AsNoTracking().OrderBy(d => d.DRE_ID).ToListAsync();
                var (a, b) = (renglones[0], renglones[1]);
                await db.DetallesRecepcion.ExecuteUpdateAsync(s => s
                    .SetProperty(d => d.DOR_ID, d => d.DRE_ID == a.DRE_ID ? b.DOR_ID : a.DOR_ID)
                    .SetProperty(d => d.DRE_Cantidad, d => d.DRE_ID == a.DRE_ID ? b.DRE_Cantidad : a.DRE_Cantidad));
            }

            var resultado = await CruzarConRecepcionAsync(() => servicio.AnularRecepcionAsync(orden, recepcion, version, "Mal cargada"));

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(5 + 10, await StockAsync(libroA));
            Assert.Equal(5 + 10, await StockAsync(libroB));
        }

        [Fact(DisplayName = "El ticket conserva el orden del carrito")]
        public async Task ElTicketConservaElOrdenDelCarrito()
        {
            var venta = await VenderBYAAsync();

            var ticket = await FacadeVentas.Instancia.GenerarTicketAsync(venta.VentaId);

            Assert.Equal([2, 1], ticket!.Detalles.Select(i => i.Cantidad));
        }

        /// <summary>Carrito con dos ejemplares de B y después uno de A.</summary>
        private Task<ResultadoVenta> VenderBYAAsync() => FacadeVentas.Instancia.RegistrarVentaAsync(new SolicitudVenta
        {
            Pagos = [new(medio)],
            Items = [new(libroB, 2), new(libroA, 1)],
        });

        /// <summary>
        /// Fuerza el cruce sin depender de los tiempos: con B retenido por una tercera transacción, arranca la operación
        /// y, cuando ya está esperando, la recepción. Recién con las dos en espera se suelta B.
        /// </summary>
        private async Task<T> CruzarConRecepcionAsync<T>(Func<Task<T>> operacion)
        {
            await using var reten = new Libreria();
            await using var tx = await reten.Database.BeginTransactionAsync();
            // UPDLOCK deja leer el libro (la venta mira precio y stock antes de descontar) pero no modificarlo.
            await reten.Database.ExecuteSqlAsync($"SELECT LIB_ID FROM Libros WITH (UPDLOCK, ROWLOCK) WHERE LIB_ID = {libroB}");

            var enCurso = Task.Run(operacion);
            await EsperarBloqueadasAsync(1, enCurso);
            var recepcion = Task.Run(RecibirAYBAsync);
            await EsperarBloqueadasAsync(2, enCurso, recepcion);
            await tx.RollbackAsync();

            await Task.WhenAll(enCurso, recepcion);
            return await enCurso;
        }

        /// <summary>El movimiento de stock de una recepción de 10 unidades de A y de B, por LIB_ID ascendente.</summary>
        private async Task RecibirAYBAsync()
        {
            await using var db = new Libreria();
            await using var tx = await db.Database.BeginTransactionAsync();
            foreach (int libro in new[] { libroA, libroB })
                db.MovimientosStock.Add((await RegistroStock.AplicarAsync(db, libro, 10, TipoMovimientoStock.RecepcionOrden, "deposito"))!);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }

        /// <summary>Espera a que haya esa cantidad de sesiones detenidas por un bloqueo en la base de pruebas.</summary>
        private static async Task EsperarBloqueadasAsync(int cantidad, params Task[] enCurso)
        {
            await using var db = new Libreria();
            for (var limite = DateTime.UtcNow.AddSeconds(20); DateTime.UtcNow < limite; await Task.Delay(50))
            {
                int bloqueadas = await db.Database.SqlQuery<int>(
                    $"SELECT COUNT(*) AS Value FROM sys.dm_exec_requests WHERE blocking_session_id <> 0 AND database_id = DB_ID()").SingleAsync();
                if (bloqueadas == cantidad) return;
                if (enCurso.FirstOrDefault(t => t.IsCompleted) is Task terminada)
                {
                    await terminada;   // si falló, que se vea su error
                    Assert.Fail("La operación terminó sin esperar el libro retenido: la prueba no llegó a cruzarlas.");
                }
            }
            Assert.Fail($"No llegó a haber {cantidad} operación(es) en espera.");
        }
    }
}
