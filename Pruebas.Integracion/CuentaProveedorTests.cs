using Controladora;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Pagar lo que se le debe a un proveedor. Parte de dos facturas: la A, de $ 600, vence en 20 días; la B, de $ 480, venció ayer.
    /// </summary>
    public class CuentaProveedorTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private const string NumeroA = "A 0003-00000001", NumeroB = "A 0003-00000002";
        private const string Cambio = "Lo que falta pagar cambió. Revise los importes y vuelva a intentar.";
        private static readonly DateTime Hoy = DateTime.Today;
        private static readonly string[] Permisos =
            [.. BaseDePruebas.PermisosOrden, "RegistrarFacturaProveedor", "PagarProveedor", "DevolverProveedor", "AbrirCaja", "CerrarCaja", MovimientosCajaService.Permiso];
        private static CuentaProveedorService Cuentas => CuentaProveedorService.Instancia;
        private static FacturaProveedorService Facturas => FacturaProveedorService.Instancia;
        private int a, b2;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion(Permisos);
            a = await FacturarAsync(6, 100m, NumeroA, Hoy.AddDays(20));
            b2 = await FacturarAsync(4, 120m, NumeroB, Hoy.AddDays(-1));
        }

        private static void Bien(ResultadoOperacion r) => Assert.True(r.Exito, r.Mensaje);
        private static void Rechaza(ResultadoOperacion r, string mensaje) => Assert.Equal((false, mensaje), (r.Exito, r.Mensaje));

        private async Task<int> FacturarAsync(int cantidad, decimal costo, string numero, DateTime? vence)
        {
            int orden = await CrearOrdenAsync(cantidad);
            await EmitirAsync(orden);
            Bien(await RecibirAsync(orden, cantidad, costo));
            int entrega = (await Facturas.ObtenerEntregasSinFacturarAsync(Proveedor)).Single(e => e.OrdenId == orden).RecepcionId;
            var r = await Facturas.RegistrarAsync(new()
            {
                ProveedorId = Proveedor, Numero = numero, Fecha = Hoy.AddDays(-10), Vencimiento = vence, Total = cantidad * costo, Recepciones = [entrega],
            });
            Bien(r);
            return r.Id;
        }

        private Task<ResultadoOperacion> PagarAsync(decimal importe, (int, decimal)[] facturas, (int, decimal)[]? notas = null,
            MedioPagoProveedor? medio = MedioPagoProveedor.Transferencia, DateTime? fecha = null, string? referencia = null, int? proveedor = null) =>
            Cuentas.RegistrarPagoAsync(new()
            {
                ProveedorId = proveedor ?? Proveedor, Fecha = fecha ?? Hoy, Medio = medio, Importe = importe, Referencia = referencia,
                Facturas = facturas, Notas = notas ?? [],
            });

        private async Task<int> PagadoAsync(decimal importe, (int, decimal)[] facturas, (int, decimal)[]? notas = null, MedioPagoProveedor? medio = MedioPagoProveedor.Transferencia)
        {
            var r = await PagarAsync(importe, facturas, notas, medio);
            Bien(r);
            return r.Id;
        }

        private async Task<int> NotaAsync(decimal importe, string numero = "NC-1")
        {
            var r = await Cuentas.RegistrarNotaCreditoAsync(new() { ProveedorId = Proveedor, Numero = numero, Fecha = Hoy, Importe = importe, Motivo = "Corrige un precio" });
            Bien(r);
            return r.Id;
        }

        /// <summary>Devuelve un ejemplar y el proveedor lo acredita.</summary>
        private async Task<int> AcreditarAsync(decimal importe, string numero = "NC-9")
        {
            var servicio = DevolucionProveedorService.Instancia;
            var renglon = (await servicio.ObtenerRecibidosAsync(Proveedor)).First(r => r.Maximo > 0).RenglonId;
            var r = await servicio.RegistrarAsync(new() { ProveedorId = Proveedor, Motivo = MotivoDevolucionProveedor.Fallado, Lineas = [(renglon, 1)] });
            Bien(r);
            Bien(await servicio.AcreditarAsync(r.Id, numero, importe));
            return r.Id;
        }

        private async Task<CuentaProveedorDTO> CuentaAsync() => (await Cuentas.ObtenerCuentasAsync(soloPendientes: false)).Single(c => c.ProveedorId == Proveedor);
        private async Task<decimal> SaldoAsync() => (await CuentaAsync()).Saldo;
        private Task<DatosPagoProveedorDTO> DatosAsync() => Cuentas.ObtenerDatosPagoAsync(Proveedor);
        private async Task<decimal> FaltaAsync(int factura) => (await Facturas.ObtenerAsync(FiltroFacturas.Todas)).Single(f => f.FacturaId == factura).FaltaPagar;

        private static async Task<decimal> EfectivoAsync(int caja) => (await MovimientosCajaService.Instancia.ObtenerAsync(caja)).EfectivoDisponible;

        [Fact(DisplayName = "Las facturas cargadas figuran impagas: saldo, vencido y próximo vencimiento")]
        public async Task Cuenta()
        {
            var c = Assert.Single(await Cuentas.ObtenerCuentasAsync());
            Assert.Equal((Proveedor, "Distribuidora Sur", 1080m, 480m, Hoy.AddDays(20)), (c.ProveedorId, c.Proveedor, c.Saldo, c.Vencido, c.ProximoVencimiento));
        }

        [Fact(DisplayName = "Al pagar todo, el proveedor deja de figurar entre los pendientes; sin movimientos no figura nunca")]
        public async Task SoloPendientes()
        {
            await Base.CrearProveedorAsync("Norte");
            await PagadoAsync(1080m, [(a, 600m), (b2, 480m)]);
            Assert.Empty(await Cuentas.ObtenerCuentasAsync());
            var c = Assert.Single(await Cuentas.ObtenerCuentasAsync(soloPendientes: false));
            Assert.Equal((0m, 0m, null), (c.Saldo, c.Vencido, c.ProximoVencimiento));
            Assert.Empty((await DatosAsync()).Facturas);
        }

        [Fact(DisplayName = "Los que tienen algo vencido van primero")]
        public async Task OrdenDeLaLista()
        {
            int norte = await Base.CrearProveedorAsync("Aa Norte", (Libro, 50m));
            int orden = await Base.CrearOrdenAsync(norte, (Libro, 1, 50m));
            await EmitirAsync(orden);
            Bien(await RecibirAsync(orden, 1, 50m));
            int entrega = Assert.Single(await Facturas.ObtenerEntregasSinFacturarAsync(norte)).RecepcionId;
            Bien(await Facturas.RegistrarAsync(new() { ProveedorId = norte, Numero = NumeroA, Fecha = Hoy, Vencimiento = Hoy.AddDays(5), Total = 50m, Recepciones = [entrega] }));
            Assert.Equal([Proveedor, norte], (await Cuentas.ObtenerCuentasAsync()).Select(c => c.ProveedorId));
            await PagadoAsync(480m, [(b2, 480m)]);
            Assert.Equal([norte, Proveedor], (await Cuentas.ObtenerCuentasAsync()).Select(c => c.ProveedorId));
        }

        [Fact(DisplayName = "Para pagar se ofrecen primero las que vencen antes; sin vencimiento, vale la fecha")]
        public async Task DatosParaPagar()
        {
            int c = await FacturarAsync(1, 50m, "A 3-3", null);   // de hace 10 días
            var d = await DatosAsync();
            Assert.Equal([(c, 50m), (b2, 480m), (a, 600m)], d.Facturas.Select(f => (f.FacturaId, f.Pendiente)));
            Assert.Equal((null, 0m), (d.CajaId, d.EfectivoDisponible));
            Assert.Empty(d.Notas);
        }

        [Fact(DisplayName = "Un pago parcial baja lo que falta de cada factura y no toca la caja")]
        public async Task PagoParcial()
        {
            int caja = await CajaService.Instancia.AbrirCajaAsync(1_000m);
            var r = await PagarAsync(500m, [(b2, 480m), (a, 20m)], fecha: Hoy.AddDays(-3), referencia: " 7788 ");
            Assert.Equal((true, $"Se registró el pago {PagoProveedor.FormatearNumero(r.Id)} por {500m:C2}."), (r.Exito, r.Mensaje));
            Assert.Equal((580m, 0m, 580m), (await FaltaAsync(a), await FaltaAsync(b2), await SaldoAsync()));
            Assert.Equal((0m, Hoy.AddDays(20)), ((await CuentaAsync()).Vencido, (await CuentaAsync()).ProximoVencimiento));
            Assert.Equal(1_000m, await EfectivoAsync(caja));
            await using var db = new Libreria();
            var p = await db.PagosProveedor.SingleAsync();
            Assert.Equal((Hoy.AddDays(-3), MedioPagoProveedor.Transferencia, 500m, "7788", null, BaseDePruebas.NombreUsuario),
                (p.PAP_Fecha, p.PAP_Medio, p.PAP_Importe, p.PAP_Referencia, p.MCJ_ID, p.PAP_Usuario));
        }

        [Fact(DisplayName = "En efectivo hace falta la caja abierta con ese dinero, y el egreso se crea solo")]
        public async Task Efectivo()
        {
            const MedioPagoProveedor efectivo = MedioPagoProveedor.Efectivo;
            Rechaza(await PagarAsync(480m, [(b2, 480m)], medio: efectivo), "No hay una caja abierta. Abra la caja o elija otro medio.");
            int caja = await CajaService.Instancia.AbrirCajaAsync(479.99m);
            Rechaza(await PagarAsync(480m, [(b2, 480m)], medio: efectivo), $"En la caja hay {479.99m:C2}. No alcanza para pagar {480m:C2} en efectivo.");
            Rechaza(await PagarAsync(400m, [(b2, 400m)], medio: efectivo, fecha: Hoy.AddDays(-1)), "Un pago en efectivo sale de la caja de hoy: la fecha tiene que ser la de hoy.");
            Assert.Equal((479.99m, 1080m), (await EfectivoAsync(caja), await SaldoAsync()));

            Bien(await PagarAsync(400m, [(b2, 400m)], medio: efectivo));
            Assert.Equal((79.99m, 80m), (await EfectivoAsync(caja), await FaltaAsync(b2)));
            var m = Assert.Single((await MovimientosCajaService.Instancia.ObtenerAsync(caja)).Movimientos);
            Assert.Equal((TipoMovimientoCaja.Egreso, ConceptoMovimientoCaja.PagoProveedor, 400m, $"Distribuidora Sur, {NumeroB}"), (m.Tipo, m.Concepto, m.Importe, m.Detalle));
            Assert.Equal((caja, 79.99m), ((await DatosAsync()).CajaId, (await DatosAsync()).EfectivoDisponible));
        }

        [Fact(DisplayName = "El detalle del egreso entra en la caja aunque el pago cubra muchas facturas")]
        public async Task DetalleLargo()
        {
            await using (var db = new Libreria())
                await db.Proveedores.Where(p => p.PROV_ID == Proveedor).ExecuteUpdateAsync(s => s.SetProperty(p => p.PROV_Empresa, new string('x', 60)));
            var partes = new List<(int, decimal)>();
            for (int i = 3; i < 13; i++) partes.Add((await FacturarAsync(1, 10m, $"A 3-{i}", null), 10m));
            int caja = await CajaService.Instancia.AbrirCajaAsync(1_000m);
            Bien(await PagarAsync(100m, [.. partes], medio: MedioPagoProveedor.Efectivo));
            string detalle = Assert.Single((await MovimientosCajaService.Instancia.ObtenerAsync(caja)).Movimientos).Detalle!;
            Assert.InRange(detalle.Length, 60, MovimientosCajaService.LargoDetalle);
            Assert.EndsWith("…", detalle);
        }

        [Fact(DisplayName = "Un pago a proveedor no se carga ni se anula desde los movimientos de caja")]
        public async Task DesdeLaCaja()
        {
            int caja = await CajaService.Instancia.AbrirCajaAsync(1_000m);
            var servicio = MovimientosCajaService.Instancia;
            await Assert.ThrowsAsync<ValidacionException>(() => servicio.RegistrarAsync(new(caja, ConceptoMovimientoCaja.PagoProveedor, 10m, "Sur")));
            int pago = await PagadoAsync(100m, [(b2, 100m)], medio: MedioPagoProveedor.Efectivo);
            int movimiento = Assert.Single((await servicio.ObtenerAsync(caja)).Movimientos).Id;
            var error = await Assert.ThrowsAsync<ReglaNegocioException>(() => servicio.AnularAsync(movimiento, "Mal cargado"));
            Assert.Equal($"Es del pago {PagoProveedor.FormatearNumero(pago)} a un proveedor. Se anula desde Inventario, pestaña Cuentas.", error.Message);
            Assert.Equal(900m, await EfectivoAsync(caja));
        }

        [Fact(DisplayName = "Un pago a proveedor cargado a mano antes de esta versión se puede anular desde la caja")]
        public async Task MovimientoAnterior()
        {
            int caja = await CajaService.Instancia.AbrirCajaAsync(1_000m), id;
            await using (var db = new Libreria())
            {
                var m = new MovimientoCaja { CAJ_ID = caja, MCJ_Fecha = Hoy, MCJ_Tipo = TipoMovimientoCaja.Egreso, MCJ_Concepto = ConceptoMovimientoCaja.PagoProveedor, MCJ_Importe = 50m };
                db.Add(m);
                await db.SaveChangesAsync();
                id = m.MCJ_ID;
            }
            await MovimientosCajaService.Instancia.AnularAsync(id, "Mal cargado");
            Assert.Equal(1_000m, await EfectivoAsync(caja));
        }

        [Fact(DisplayName = "Acreditar una devolución deja su nota de crédito para usar, y baja el saldo")]
        public async Task NotaDeDevolucion()
        {
            await AcreditarAsync(100m);
            Assert.Equal(980m, await SaldoAsync());
            var n = Assert.Single((await DatosAsync()).Notas);
            Assert.Equal(("NC-9", 100m, 100m), (n.Numero, n.Importe, n.Disponible));
            await AcreditarAsync(30m);   // la misma nota puede acreditar dos devoluciones
            Assert.Equal((950m, 2), (await SaldoAsync(), (await DatosAsync()).Notas.Count));
        }

        [Fact(DisplayName = "Una nota se usa en partes, junto con dinero o sola, y el saldo no la cuenta dos veces")]
        public async Task UsarNotas()
        {
            int nota = await NotaAsync(200m);
            Assert.Equal(880m, await SaldoAsync());
            await PagadoAsync(330m, [(b2, 480m)], [(nota, 150m)]);
            Assert.Equal((550m, 50m), (await SaldoAsync(), Assert.Single((await DatosAsync()).Notas).Disponible));
            var r = await PagarAsync(0m, [(a, 50m)], [(nota, 50m)], medio: null);
            Assert.Equal($"Se registró el pago {PagoProveedor.FormatearNumero(r.Id)}, sólo con notas de crédito.", r.Mensaje);
            Assert.Equal((550m, 550m), (await SaldoAsync(), await FaltaAsync(a)));
            Assert.Empty((await DatosAsync()).Notas);
            Rechaza(await PagarAsync(0m, [(a, 1m)], [(nota, 1m)], medio: null), Cambio);
        }

        [Fact(DisplayName = "Nunca se paga más de lo que falta, ni una factura anulada o de otro proveedor")]
        public async Task DeMas()
        {
            Rechaza(await PagarAsync(480.01m, [(b2, 480.01m)]), Cambio);
            await PagadoAsync(400m, [(b2, 400m)]);
            Rechaza(await PagarAsync(81m, [(b2, 81m)]), Cambio);
            Rechaza(await PagarAsync(10m, [(a, 10m)], proveedor: await Base.CrearProveedorAsync("Norte")), Cambio);
            Bien(await Facturas.AnularAsync(a, "Mal cargada"));
            Rechaza(await PagarAsync(10m, [(a, 10m)]), Cambio);
            Assert.Equal(80m, await SaldoAsync());
        }

        [Fact(DisplayName = "Rechaza datos incompletos o imposibles, sin guardar nada")]
        public async Task DatosInvalidos()
        {
            int nota = await NotaAsync(10m);
            Rechaza(await PagarAsync(10m, []), "Elija al menos una factura.");
            Rechaza(await PagarAsync(10m, [(a, 5m), (a, 5m)]), "Hay una factura o una nota de crédito repetida.");
            Rechaza(await PagarAsync(0m, [(a, 20m)], [(nota, 10m), (nota, 10m)], medio: null), "Hay una factura o una nota de crédito repetida.");
            Rechaza(await PagarAsync(10m, [(a, 10m), (b2, 0m)]), "Los importes tienen que ser mayores a cero.");
            Rechaza(await PagarAsync(-10m, [(a, 10m)], [(nota, 20m)]), "El importe del pago no puede ser negativo.");
            Rechaza(await PagarAsync(10.005m, [(a, 10.005m)]), "Los importes admiten hasta dos decimales.");
            Rechaza(await PagarAsync(10m, [(a, 9m)]), "Lo repartido entre las facturas no coincide con el importe más las notas de crédito.");
            Rechaza(await PagarAsync(10m, [(a, 10m)], medio: null), "Elija con qué se pagó.");
            Rechaza(await PagarAsync(10m, [(a, 10m)], medio: (MedioPagoProveedor)9), "Elija con qué se pagó.");
            Rechaza(await PagarAsync(10m, [(a, 10m)], fecha: Hoy.AddDays(1)), "La fecha del pago no puede ser futura.");
            Rechaza(await PagarAsync(10m, [(a, 10m)], referencia: new('x', 61)), "La referencia no puede superar los 60 caracteres.");
            await using var db = new Libreria();
            Assert.Equal(0, await db.PagosProveedor.CountAsync());
        }

        [Fact(DisplayName = "Rechaza notas de crédito incompletas o repetidas")]
        public async Task NotasInvalidas()
        {
            Task<ResultadoOperacion> CargarAsync(string? numero = "NC-2", decimal importe = 10m, string? motivo = "Corrige un precio", DateTime? fecha = null, int? proveedor = null) =>
                Cuentas.RegistrarNotaCreditoAsync(new() { ProveedorId = proveedor ?? Proveedor, Numero = numero, Fecha = fecha ?? Hoy, Importe = importe, Motivo = motivo });
            Rechaza(await CargarAsync(numero: " "), "Indique el número de la nota de crédito.");
            Rechaza(await CargarAsync(numero: new('1', 31)), "El número de la nota de crédito no puede superar los 30 caracteres.");
            Rechaza(await CargarAsync(importe: 0m), "El importe tiene que ser mayor a cero.");
            Rechaza(await CargarAsync(importe: 1.005m), "Los importes admiten hasta dos decimales.");
            Rechaza(await CargarAsync(motivo: "no"), "Indique el motivo de la nota de crédito (al menos 5 caracteres).");
            Rechaza(await CargarAsync(fecha: Hoy.AddDays(1)), "La fecha de la nota de crédito no puede ser futura.");
            Rechaza(await CargarAsync(proveedor: Proveedor + 1000), "El proveedor ya no existe.");
            Assert.Equal(1080m, await SaldoAsync());

            await AcreditarAsync(100m);
            Rechaza(await CargarAsync(numero: "nc-9"), "La nota de crédito nc-9 de este proveedor ya está cargada.");
            int id = await NotaAsync(10m, " NC-2 ");
            Rechaza(await CargarAsync(), "La nota de crédito NC-2 de este proveedor ya está cargada.");
            Bien(await Cuentas.AnularNotaAsync(id, "Mal cargada"));
            Bien(await CargarAsync());
        }

        [Fact(DisplayName = "Anular un pago exige motivo y devuelve sus facturas y sus notas")]
        public async Task AnularPago()
        {
            int nota = await NotaAsync(100m), pago = await PagadoAsync(380m, [(b2, 480m)], [(nota, 100m)]);
            Rechaza(await Cuentas.AnularPagoAsync(pago, "no"), "Indique el motivo de la anulación (al menos 5 caracteres).");
            Rechaza(await Cuentas.AnularPagoAsync(pago + 1000, "Mal cargado"), "El pago ya no existe.");
            var r = await Cuentas.AnularPagoAsync(pago, " Mal cargado ");
            Assert.Equal((true, $"Se anuló el pago {PagoProveedor.FormatearNumero(pago)}."), (r.Exito, r.Mensaje));
            Rechaza(await Cuentas.AnularPagoAsync(pago, "Mal cargado"), "El pago ya estaba anulado.");
            Assert.Equal((980m, 480m, 100m), (await SaldoAsync(), await FaltaAsync(b2), Assert.Single((await DatosAsync()).Notas).Disponible));
        }

        [Fact(DisplayName = "Un pago en efectivo se anula con su egreso, y sólo con esa caja abierta")]
        public async Task AnularEfectivo()
        {
            int caja = await CajaService.Instancia.AbrirCajaAsync(1_000m);
            int primero = await PagadoAsync(100m, [(a, 100m)], medio: MedioPagoProveedor.Efectivo), segundo = await PagadoAsync(200m, [(a, 200m)], medio: MedioPagoProveedor.Efectivo);
            Bien(await Cuentas.AnularPagoAsync(primero, "Mal cargado"));
            Assert.Equal(800m, await EfectivoAsync(caja));
            var m = (await MovimientosCajaService.Instancia.ObtenerAsync(caja)).Movimientos[0];
            Assert.Equal((true, "Mal cargado", BaseDePruebas.NombreUsuario), (m.Anulado, m.MotivoAnulacion, m.UsuarioAnulacion));

            await CajaService.Instancia.CerrarCajaAsync(caja, 800m, null);
            string cerrada = $"Se pagó en efectivo con la caja #{caja}, que ya se cerró: no se puede anular.";
            Rechaza(await Cuentas.AnularPagoAsync(segundo, "Mal cargado"), cerrada);
            await CajaService.Instancia.AbrirCajaAsync(1_000m);
            Rechaza(await Cuentas.AnularPagoAsync(segundo, "Mal cargado"), cerrada);
            Assert.Equal(400m, await FaltaAsync(a));
        }

        [Fact(DisplayName = "Una factura o una nota con pagos no se anula sin anular antes el pago")]
        public async Task AnularLoPagado()
        {
            int nota = await NotaAsync(100m), pago = await PagadoAsync(0m, [(b2, 100m)], [(nota, 100m)], medio: null);
            string numero = PagoProveedor.FormatearNumero(pago);
            Rechaza(await Facturas.AnularAsync(b2, "Mal cargada"), $"No se puede anular la factura: la cubre el pago {numero}. Antes hay que anular el pago.");
            Rechaza(await Cuentas.AnularNotaAsync(nota, "Mal cargada"), $"No se puede anular la nota de crédito: se usó en el pago {numero}. Antes hay que anular el pago.");
            Bien(await Cuentas.AnularPagoAsync(pago, "Mal cargado"));
            Bien(await Facturas.AnularAsync(b2, "Mal cargada"));
            var r = await Cuentas.AnularNotaAsync(nota, "Mal cargada");
            Assert.Equal((true, "Se anuló la nota de crédito NC-1."), (r.Exito, r.Mensaje));
            Rechaza(await Cuentas.AnularNotaAsync(nota, "Mal cargada"), "La nota de crédito ya estaba anulada.");
            Rechaza(await Cuentas.AnularNotaAsync(nota, "no"), "La nota de crédito ya estaba anulada.");
            Rechaza(await Cuentas.AnularNotaAsync(nota + 1000, "Mal cargada"), "La nota de crédito ya no existe.");
            Assert.Equal(600m, await SaldoAsync());
        }

        [Fact(DisplayName = "Anular la nota de una devolución deja la devolución acreditada")]
        public async Task AnularNotaDeDevolucion()
        {
            int devolucion = await AcreditarAsync(100m);
            Bien(await Cuentas.AnularNotaAsync(Assert.Single((await DatosAsync()).Notas).NotaId, "Ya se había descontado"));
            Assert.Equal(1080m, await SaldoAsync());
            Assert.Equal("ACREDITADA", (await DevolucionProveedorService.Instancia.ObtenerAsync()).Single(d => d.DevolucionId == devolucion).EstadoCodigo);
        }

        [Fact(DisplayName = "Los movimientos van del último al primero, con el saldo después de cada uno")]
        public async Task Movimientos()
        {
            int nota = await NotaAsync(80m);
            int pago = await PagadoAsync(400m, [(b2, 480m)], [(nota, 80m)]);
            int malo = await PagadoAsync(5m, [(a, 5m)]);
            Bien(await Cuentas.AnularPagoAsync(malo, "Mal cargado"));

            var m = await Cuentas.ObtenerMovimientosAsync(Proveedor);
            Assert.Equal(new (string, decimal?, decimal?, decimal)[]
            {
                ($"Pago {PagoProveedor.FormatearNumero(malo)} (anulado)", null, null, 600m),
                ($"Pago {PagoProveedor.FormatearNumero(pago)}", null, 400m, 600m),
                ("Nota de crédito NC-1", null, 80m, 1000m),
                ($"Factura {NumeroB}", 480m, null, 1080m),
                ($"Factura {NumeroA}", 600m, null, 600m),
            }, m.Select(x => (x.Descripcion, x.Debe, x.Haber, x.Saldo)));
            Assert.Equal(m[0].Saldo, await SaldoAsync());
            Assert.Equal([malo, pago, nota, b2, a], m.Select(x => x.Id));
            Assert.Equal((true, false), (m[0].Anulado, m[1].Anulado));
            Assert.Contains("Mal cargado", m[0].Detalle);
            Assert.Equal($"Transferencia por {400m:C2} · nota de crédito NC-1 por {80m:C2} · cubre {NumeroB} por {480m:C2} · {BaseDePruebas.NombreUsuario}", m[1].Detalle);
        }

        [Fact(DisplayName = "Una factura anulada no aparece en la cuenta")]
        public async Task FacturaAnulada()
        {
            Bien(await Facturas.AnularAsync(b2, "Mal cargada"));
            Assert.Equal([a], (await Cuentas.ObtenerMovimientosAsync(Proveedor)).Select(x => x.Id));
            Assert.Equal((600m, 0m), ((await CuentaAsync()).Saldo, (await CuentaAsync()).Vencido));
        }

        [Fact(DisplayName = "El inicio avisa lo vencido y lo que vence en 7 días, contando hoy, hasta que se paga")]
        public async Task Avisos()
        {
            PermisoService.Instancia.CargarPermisos([.. Permisos], [InventarioService.Formulario]);
            int hoy = await FacturarAsync(1, 10m, "A 3-3", Hoy), siete = await FacturarAsync(1, 20m, "A 3-4", Hoy.AddDays(7));
            await FacturarAsync(1, 40m, "A 3-5", Hoy.AddDays(8));
            await FacturarAsync(1, 80m, "A 3-6", null);
            async Task<(int, decimal, int, decimal)> LeerAsync()
            {
                var p = await AvisosInicioService.Instancia.ObtenerPendientesAsync();
                return (p.FacturasVencidas, p.MontoVencido, p.FacturasPorVencer, p.MontoPorVencer);
            }
            Assert.Equal((1, 480m, 2, 30m), await LeerAsync());
            await PagadoAsync(485m, [(b2, 480m), (siete, 5m)]);
            Assert.Equal((0, 0m, 2, 25m), await LeerAsync());
            Assert.Equal(10m, await FaltaAsync(hoy));
        }

        [Fact(DisplayName = "Dos puestos pagan lo mismo a la vez: entra uno solo")]
        public async Task PagosSimultaneos()
        {
            int caja = await CajaService.Instancia.AbrirCajaAsync(10_000m);
            var r = await Task.WhenAll(
                Task.Run(() => PagarAsync(1080m, [(a, 600m), (b2, 480m)], medio: MedioPagoProveedor.Efectivo)),
                Task.Run(() => PagarAsync(1080m, [(b2, 480m), (a, 600m)], medio: MedioPagoProveedor.Transferencia)),
                Task.Run(() => PagarAsync(480m, [(b2, 480m)], medio: MedioPagoProveedor.Efectivo)));
            Assert.Single(r, x => x.Exito);
            Assert.All(r.Where(x => !x.Exito), x => Rechaza(x, Cambio));
            Assert.InRange(await SaldoAsync(), 0m, 600m);
            Assert.Equal(await EfectivoAsync(caja), 10_000m - (await SumaEfectivoAsync()));
        }

        private static async Task<decimal> SumaEfectivoAsync()
        {
            await using var db = new Libreria();
            return await db.PagosProveedor.Where(p => p.PAP_Medio == MedioPagoProveedor.Efectivo).SumAsync(p => p.PAP_Importe);
        }

        [Fact(DisplayName = "La misma nota en dos pagos a la vez: vale una sola")]
        public async Task NotaSimultanea()
        {
            int nota = await NotaAsync(100m);
            var r = await Task.WhenAll(new[] { a, b2 }.Select(f => Task.Run(() => PagarAsync(0m, [(f, 100m)], [(nota, 100m)], medio: null))));
            Assert.Single(r, x => x.Exito);
            Rechaza(r.Single(x => !x.Exito), Cambio);
            Assert.Equal(980m, await SaldoAsync());
        }

        [Fact(DisplayName = "Pagar y anular la factura a la vez: vale una sola de las dos")]
        public async Task PagarYAnularFactura()
        {
            var r = await Task.WhenAll(Task.Run(() => PagarAsync(480m, [(b2, 480m)])), Task.Run(() => Facturas.AnularAsync(b2, "Mal cargada")));
            Assert.Single(r, x => x.Exito);
            Assert.Equal(600m, await SaldoAsync());
        }

        [Fact(DisplayName = "La base rechaza un pago con dinero y sin medio, y uno en efectivo sin su egreso")]
        public async Task ControlesDeLaBase()
        {
            async Task NoEntra(decimal importe, MedioPagoProveedor? medio)
            {
                await using var db = new Libreria();
                db.PagosProveedor.Add(new() { PROV_ID = Proveedor, PAP_Fecha = Hoy, PAP_FechaRegistro = Hoy, PAP_Importe = importe, PAP_Medio = medio });
                Assert.IsType<SqlException>((await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync())).InnerException);
            }
            await NoEntra(10m, null);
            await NoEntra(0m, MedioPagoProveedor.Cheque);
            await NoEntra(-1m, MedioPagoProveedor.Cheque);
            await NoEntra(10m, MedioPagoProveedor.Efectivo);
        }

        [Fact(DisplayName = "Sin el permiso no se paga, no se cargan notas ni se anula; la cuenta se ve")]
        public async Task SinPermiso()
        {
            int nota = await NotaAsync(10m), pago = await PagadoAsync(5m, [(a, 5m)]);
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "RegistrarFacturaProveedor"]);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => PagarAsync(5m, [(a, 5m)]));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => NotaAsync(5m, "NC-5"));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Cuentas.AnularPagoAsync(pago, "Mal cargado"));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Cuentas.AnularNotaAsync(nota, "Mal cargada"));
            Assert.Equal(1065m, await SaldoAsync());
        }
    }
}
