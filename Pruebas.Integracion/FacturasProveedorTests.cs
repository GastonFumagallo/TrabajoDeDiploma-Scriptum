using Controladora;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Facturar lo que entregó el proveedor. Parte de una orden de 10 recibida en dos entregas: 6 a $ 100 y 4 a $ 120, o sea $ 600 y $ 480.
    /// </summary>
    public class FacturasProveedorTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private const string Permiso = "RegistrarFacturaProveedor", AnularEntrega = "AnularRecepcionOrden", Numero = "A 0003-00001245";
        private const string YaNoEsta = "Una de las entregas ya se facturó o se anuló. Vuelva a elegirlas.";
        private static readonly DateTime Hoy = DateTime.Today;
        private static FacturaProveedorService Facturas => FacturaProveedorService.Instancia;
        private int orden, primera, segunda;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, Permiso, AnularEntrega, "DevolverProveedor"]);
            orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            Bien(await RecibirAsync(orden, 6, 100m));
            Bien(await RecibirAsync(orden, 4, 120m));
            var entregas = await SinFacturarAsync();
            (primera, segunda) = (entregas.Single(e => e.Unidades == 6).RecepcionId, entregas.Single(e => e.Unidades == 4).RecepcionId);
        }

        private Task<List<EntregaDeProveedorDTO>> SinFacturarAsync() => Facturas.ObtenerEntregasSinFacturarAsync(Proveedor);
        private static void Bien(ResultadoOperacion r) => Assert.True(r.Exito, r.Mensaje);
        private static void Rechaza(ResultadoOperacion r, string mensaje) => Assert.Equal((false, mensaje), (r.Exito, r.Mensaje));

        private Task<ResultadoOperacion> RegistrarAsync(int[] entregas, decimal total, string numero = Numero, decimal otros = 0, decimal aceptada = 0,
            DateTime? fecha = null, DateTime? vence = null, string? observaciones = null, int? proveedor = null) =>
            Facturas.RegistrarAsync(new FacturaProveedorSolicitud
            {
                ProveedorId = proveedor ?? Proveedor, Numero = numero, Fecha = fecha ?? Hoy, Vencimiento = vence, Total = total, OtrosImportes = otros,
                Observaciones = observaciones, Recepciones = entregas, DiferenciaAceptada = aceptada,
            });

        private async Task<int> FacturarAsync(int[] entregas, decimal total, string numero = Numero)
        {
            var r = await RegistrarAsync(entregas, total, numero);
            Bien(r);
            return r.Id;
        }

        private async Task<ResultadoOperacion> AnularEntregaAsync(int recepcion) =>
            await Servicio.AnularRecepcionAsync(orden, recepcion, (await LeerAsync(orden)).Version, "Mal cargada");

        [Fact(DisplayName = "Se ofrece cada entrega del proveedor a su costo real, sin las anuladas")]
        public async Task SinFacturar()
        {
            var entregas = await SinFacturarAsync();
            Assert.Equal(new[] { (segunda, 4, 480m), (primera, 6, 600m) }, entregas.Select(e => (e.RecepcionId, e.Unidades, e.Importe)));
            Assert.All(entregas, e => Assert.Equal(orden, e.OrdenId));
            Assert.Equal(2, await Facturas.ContarSinFacturarAsync());
            Assert.Empty(await Facturas.ObtenerEntregasSinFacturarAsync(await Base.CrearProveedorAsync("Norte")));
            Bien(await AnularEntregaAsync(segunda));
            Assert.Equal(primera, Assert.Single(await SinFacturarAsync()).RecepcionId);
            Assert.Equal(1, await Facturas.ContarSinFacturarAsync());
        }

        [Fact(DisplayName = "Las entregas anteriores a las facturas se pueden facturar, pero no se cuentan como faltantes")]
        public async Task Previas()
        {
            await using (var db = new Libreria())
                await db.RecepcionesOrden.Where(r => r.REC_ID == primera).ExecuteUpdateAsync(s => s.SetProperty(r => r.REC_PreviaAFacturas, true));
            Assert.Equal(1, await Facturas.ContarSinFacturarAsync());
            Assert.Equal(2, (await SinFacturarAsync()).Count);
            await FacturarAsync([primera], 600m);
        }

        [Fact(DisplayName = "Registrar: cubre varias entregas, guarda los datos y no toca stock, costo ni orden")]
        public async Task Registrar()
        {
            var antes = await FilaAsync(orden);
            var r = await RegistrarAsync([segunda, primera], 1200m, " a 3-1245", otros: 120m, vence: Hoy.AddDays(30), observaciones: "  Con flete ");
            Assert.Equal((true, $"Se registró la factura {Numero} por {1200m:C2}."), (r.Exito, r.Mensaje));

            var f = Assert.Single(await Facturas.ObtenerAsync());
            Assert.Equal((r.Id, Numero, "Distribuidora Sur", Hoy, Hoy.AddDays(30), 1200m, 120m, "Con flete", BaseDePruebas.NombreUsuario),
                (f.FacturaId, f.Numero, f.Proveedor, f.Fecha, f.Vencimiento, f.Total, f.OtrosImportes, f.Observaciones, f.Usuario));
            Assert.Equal((1080m, 0m, "Coincide"), (f.Recibido, f.Diferencia, f.Estado));
            Assert.Equal(new[] { (primera, 600m), (segunda, 480m) }, f.Entregas.Select(e => (e.RecepcionId, e.Importe)));

            Assert.Empty(await SinFacturarAsync());
            Assert.Equal(0, await Facturas.ContarSinFacturarAsync());
            Assert.Equal(10, await StockAsync(Libro));
            var despues = await FilaAsync(orden);
            Assert.Equal((antes.OR_Estado, antes.OR_Version), (despues.OR_Estado, despues.OR_Version));
        }

        [Fact(DisplayName = "Con diferencia sólo se guarda si se confirmó esa misma diferencia, y queda a la vista")]
        public async Task ConDiferencia()
        {
            string mas = $"La factura no coincide con lo recibido: hay {20.5m:C2} de más. Revísela y confirme la diferencia.";
            Rechaza(await RegistrarAsync([primera], 620.5m), mas);
            Rechaza(await RegistrarAsync([primera], 620.5m, aceptada: 20m), mas);
            Rechaza(await RegistrarAsync([primera], 550m), $"La factura no coincide con lo recibido: hay {50m:C2} de menos. Revísela y confirme la diferencia.");
            Rechaza(await RegistrarAsync([primera], 600m, aceptada: 10m), $"La factura no coincide con lo recibido: hay {0m:C2} de menos. Revísela y confirme la diferencia.");
            Assert.Empty(await Facturas.ObtenerAsync(FiltroFacturas.Todas));

            Bien(await RegistrarAsync([primera], 620.5m, aceptada: 20.5m));
            await FacturarAsync([segunda], 480m, "A 3-2");
            var f = Assert.Single(await Facturas.ObtenerAsync(FiltroFacturas.ConDiferencia));
            Assert.Equal((20.5m, "Con diferencia"), (f.Diferencia, f.Estado));
        }

        [Fact(DisplayName = "Una entrega no se factura dos veces, ni si está anulada, ni a otro proveedor")]
        public async Task EntregaNoDisponible()
        {
            await FacturarAsync([primera], 600m);
            Rechaza(await RegistrarAsync([primera, segunda], 1080m, "A 3-2"), YaNoEsta);
            int norte = await Base.CrearProveedorAsync("Norte");
            Rechaza(await RegistrarAsync([segunda], 480m, "A 3-2", proveedor: norte), YaNoEsta);
            Bien(await AnularEntregaAsync(segunda));
            Rechaza(await RegistrarAsync([segunda], 480m, "A 3-2"), YaNoEsta);
            Assert.Single(await Facturas.ObtenerAsync(FiltroFacturas.Todas));
        }

        [Fact(DisplayName = "El número no se repite en el proveedor aunque se escriba distinto; otro proveedor sí puede tenerlo")]
        public async Task NumeroRepetido()
        {
            await FacturarAsync([primera], 600m);
            Rechaza(await RegistrarAsync([segunda], 480m, "a00003-1245"), $"La factura {Numero} de este proveedor ya está cargada.");

            int norte = await Base.CrearProveedorAsync("Norte", (Libro, 50m));
            int otra = await Base.CrearOrdenAsync(norte, (Libro, 1, 50m));
            await EmitirAsync(otra);
            Bien(await RecibirAsync(otra, 1, 50m));
            int entrega = Assert.Single(await Facturas.ObtenerEntregasSinFacturarAsync(norte)).RecepcionId;
            Bien(await RegistrarAsync([entrega], 50m, proveedor: norte));
            Assert.Equal("Norte", Assert.Single(await Facturas.ObtenerAsync(proveedorId: norte)).Proveedor);
        }

        [Fact(DisplayName = "Rechaza datos incompletos o imposibles")]
        public async Task DatosInvalidos()
        {
            Rechaza(await RegistrarAsync([], 600m), "Elija al menos una entrega.");
            Rechaza(await RegistrarAsync([primera, primera], 600m), "Hay una entrega repetida en la factura.");
            Rechaza(await RegistrarAsync([primera], 600m, "1245"), "Escriba el número como figura en la factura, por ejemplo A 0003-00001245.");
            Rechaza(await RegistrarAsync([primera], 600m, fecha: Hoy.AddDays(1)), "La fecha de la factura no puede ser futura.");
            Rechaza(await RegistrarAsync([primera], 600m, vence: Hoy.AddDays(-1)), "El vencimiento no puede ser anterior a la fecha de la factura.");
            Rechaza(await RegistrarAsync([primera], 0m), "El total de la factura debe ser mayor a cero.");
            Rechaza(await RegistrarAsync([primera], 600m, otros: 600.01m), "Los otros importes no pueden superar el total de la factura.");
            Rechaza(await RegistrarAsync([primera], 600.005m), "Los importes admiten hasta dos decimales.");
            Rechaza(await RegistrarAsync([primera], 600m, observaciones: new('x', 251)), "Las observaciones no pueden superar los 250 caracteres.");
            Rechaza(await RegistrarAsync([primera + 1000], 600m), YaNoEsta);
            Assert.Empty(await Facturas.ObtenerAsync(FiltroFacturas.Todas));
            Bien(await RegistrarAsync([primera], 600m, vence: Hoy));
        }

        [Fact(DisplayName = "Anular exige motivo, conserva la factura y libera sus entregas y su número")]
        public async Task Anular()
        {
            int id = await FacturarAsync([primera], 600m);
            Rechaza(await Facturas.AnularAsync(id, "no"), "Indique el motivo de la anulación (al menos 5 caracteres).");
            Rechaza(await Facturas.AnularAsync(id + 1000, "Mal cargada"), "La factura ya no existe.");
            var r = await Facturas.AnularAsync(id, " Mal cargada ");
            Assert.Equal((true, $"Se anuló la factura {Numero}. Sus entregas quedaron sin facturar."), (r.Exito, r.Mensaje));
            Rechaza(await Facturas.AnularAsync(id, "Mal cargada"), "La factura ya estaba anulada.");

            Assert.Empty(await Facturas.ObtenerAsync());
            var f = Assert.Single(await Facturas.ObtenerAsync(FiltroFacturas.Anuladas));
            Assert.Equal(("Anulada", "Mal cargada", BaseDePruebas.NombreUsuario, primera), (f.Estado, f.MotivoAnulacion, f.UsuarioAnulacion, f.Entregas.Single().RecepcionId));
            Assert.Equal(2, await Facturas.ContarSinFacturarAsync());
            int nueva = await FacturarAsync([primera], 600m);
            Assert.Equal(new[] { nueva, id }, (await Facturas.ObtenerAsync(FiltroFacturas.Todas)).Select(x => x.FacturaId));
        }

        [Fact(DisplayName = "Una entrega facturada no se puede anular hasta anular la factura")]
        public async Task AnularLaEntrega()
        {
            int id = await FacturarAsync([primera], 600m);
            Rechaza(await AnularEntregaAsync(primera), $"No se puede anular la entrega: está en la factura {Numero}. Antes hay que anular la factura.");
            Assert.Equal(10, await StockAsync(Libro));
            Bien(await AnularEntregaAsync(segunda));
            Bien(await Facturas.AnularAsync(id, "Mal cargada"));
            Bien(await AnularEntregaAsync(primera));
            Assert.Equal(0, await StockAsync(Libro));
        }

        [Fact(DisplayName = "Lo devuelto no cambia lo que se compara con la factura")]
        public async Task ConDevolucion()
        {
            var renglon = (await DevolucionProveedorService.Instancia.ObtenerRecibidosAsync(Proveedor, primera)).Single();
            Bien(await DevolucionProveedorService.Instancia.RegistrarAsync(new()
            {
                ProveedorId = Proveedor, Motivo = MotivoDevolucionProveedor.Fallado, Lineas = [(renglon.RenglonId, 2)],
            }));
            await FacturarAsync([primera], 600m);
        }

        [Fact(DisplayName = "Dos personas facturan lo mismo a la vez: entra una sola")]
        public async Task Simultaneas()
        {
            var r = await Task.WhenAll(new[] { "A 3-1", "A 3-2" }.Select(n => Task.Run(() => RegistrarAsync([primera], 600m, n))));
            Assert.Single(r, x => x.Exito);
            Rechaza(r.Single(x => !x.Exito), YaNoEsta);
            Assert.Single(await Facturas.ObtenerAsync(FiltroFacturas.Todas));
        }

        [Fact(DisplayName = "El mismo número a la vez, en órdenes distintas: entra uno y el otro avisa que está repetido")]
        public async Task MismoNumeroSimultaneo()
        {
            int otra = await CrearOrdenAsync(1);
            await EmitirAsync(otra);
            Bien(await RecibirAsync(otra, 1, 600m));
            int tercera = (await SinFacturarAsync()).Single(e => e.OrdenId == otra).RecepcionId;
            var r = await Task.WhenAll(new[] { primera, tercera }.Select(e => Task.Run(() => RegistrarAsync([e], 600m))));
            Assert.Single(r, x => x.Exito);
            Rechaza(r.Single(x => !x.Exito), $"La factura {Numero} de este proveedor ya está cargada.");
        }

        [Fact(DisplayName = "Facturar y anular la misma entrega a la vez: vale una sola de las dos")]
        public async Task FacturarYAnularEntrega()
        {
            int version = (await LeerAsync(orden)).Version;
            var factura = Task.Run(() => RegistrarAsync([primera], 600m));
            var anulacion = Task.Run(() => Servicio.AnularRecepcionAsync(orden, primera, version, "Mal cargada"));
            Assert.Single(await Task.WhenAll(factura, anulacion), x => x.Exito);
        }

        [Fact(DisplayName = "La base rechaza un número repetido, un total en cero y un vencimiento anterior")]
        public async Task ControlesDeLaBase()
        {
            await FacturarAsync([primera], 600m);
            async Task NoEntra(string numero, decimal total, DateTime vence)
            {
                await using var db = new Libreria();
                db.FacturasProveedor.Add(new() { PROV_ID = Proveedor, FAP_Numero = numero, FAP_Fecha = Hoy, FAP_Vencimiento = vence, FAP_Total = total, FAP_FechaRegistro = Hoy });
                Assert.IsType<SqlException>((await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException);
            }
            await NoEntra(Numero, 1m, Hoy);
            await NoEntra("A 0001-00000001", 0m, Hoy);
            await NoEntra("A 0001-00000001", 1m, Hoy.AddDays(-1));
        }

        [Fact(DisplayName = "Sin el permiso no se registra ni se anula")]
        public async Task SinPermiso()
        {
            int id = await FacturarAsync([primera], 600m);
            Base.IniciarSesion(BaseDePruebas.PermisosOrden);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => RegistrarAsync([segunda], 480m, "A 3-2"));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Facturas.AnularAsync(id, "Mal cargada"));
            Assert.Single(await Facturas.ObtenerAsync());
        }
    }
}
