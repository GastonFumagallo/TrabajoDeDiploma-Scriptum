using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Revisión del precio de venta de los libros cuyo costo cambió en una entrega. El libro vale $ 200 y cuesta $ 100.</summary>
    public class PreciosAlRecibirTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private static readonly PreciosService Precios = PreciosService.Instancia;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. BaseDePruebas.PermisosOrden, "AnularRecepcionOrden", PreciosService.Permiso]);
        }

        /// <summary>Emite una orden y recibe unidades a ese costo. Devuelve la orden, la entrega y el resultado.</summary>
        private async Task<(int Orden, int Entrega, ResultadoOperacion Resultado)> EntregaAsync(decimal costo, int unidades = 10, bool actualizar = true)
        {
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            var r = await RecibirEnAsync(orden, costo, unidades, actualizar);
            return (orden, (await Servicio.ObtenerRecepcionesAsync(orden)).Last().RecepcionId, r);
        }

        private static async Task<ResultadoOperacion> RecibirEnAsync(int orden, decimal costo, int unidades, bool actualizar = true)
        {
            var datos = await LeerAsync(orden);
            var r = await Servicio.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = orden, Version = datos.Version, ActualizarCostos = actualizar,
                Lineas = datos.Items.Select(i => (i.DetalleId!.Value, unidades, costo)).ToList(),
            });
            Assert.True(r.Exito, r.Mensaje);
            return r;
        }

        private async Task<Libro> LibroAsync()
        {
            await using var db = new Libreria();
            return await db.Libros.AsNoTracking().SingleAsync(l => l.LIB_ID == Libro);
        }

        private async Task CambiarAsync(decimal? precio = null, bool activo = true)
        {
            await using var db = new Libreria();
            await db.Libros.Where(l => l.LIB_ID == Libro).ExecuteUpdateAsync(s => s
                .SetProperty(l => l.LIB_PrecioVenta, l => precio ?? l.LIB_PrecioVenta).SetProperty(l => l.LIB_Activo, activo));
        }

        private CambioPrecio Cambio(decimal nuevo, int? libro = null) => new(libro ?? Libro, nuevo);

        [Fact(DisplayName = "La entrega recuerda el costo y el precio anteriores, y propone el precio que conserva el margen")]
        public async Task Propone()
        {
            var (_, entrega, r) = await EntregaAsync(120m);
            Assert.Equal(entrega, r.PreciosARevisar);
            var libro = Assert.Single(await Precios.ObtenerAsync(entrega));
            Assert.Equal((Libro, "Rayuela", 100m, 200m, 120m, 120m, 200m), (libro.LibroId, libro.Titulo, libro.CostoAnterior,
                libro.PrecioAnterior, libro.CostoRecibido, libro.CostoActual, libro.PrecioActual));
            Assert.Equal((true, (decimal?)240m), (libro.SePuede, libro.Proponer(10)));
            Assert.Equal(200m, (await LibroAsync()).LIB_PrecioVenta);   // recibir no cambia el precio
        }

        [Theory(DisplayName = "Si el costo no cambió, o no se actualiza, no hay nada para revisar")]
        [InlineData(100, true)]
        [InlineData(120, false)]
        public async Task NadaParaRevisar(int costo, bool actualizar)
        {
            var (orden, entrega, r) = await EntregaAsync(costo, actualizar: actualizar);
            Assert.Null(r.PreciosARevisar);
            Assert.Empty(await Precios.ObtenerAsync(entrega));
            Assert.False((await Servicio.ObtenerRecepcionesAsync(orden)).Single().CambioCostos);
        }

        [Fact(DisplayName = "Aplicar cambia el precio, lo registra en la trazabilidad con la orden y no toca lo demás")]
        public async Task Aplica()
        {
            var (orden, entrega, _) = await EntregaAsync(120m);
            Assert.True((await Servicio.ObtenerRecepcionesAsync(orden)).Single().CambioCostos);
            var antes = await LibroAsync();
            var r = await Precios.AplicarAsync(entrega, [Cambio(240m)]);
            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal("Se cambió el precio de 1 libro.", r.Mensaje);

            var libro = await LibroAsync();
            Assert.Equal((240m, 120m, antes.LIB_Stock, antes.LIB_Version + 1), (libro.LIB_PrecioVenta, libro.LIB_PrecioCosto, libro.LIB_Stock, libro.LIB_Version));
            await using var db = new Libreria();
            var fila = await db.AuditoriaLibros.SingleAsync(a => a.AUL_Operacion == OperacionAuditoriaLibro.RevisionPrecio);
            Assert.Equal((Libro, "Precio de venta", AuditoriaLibros.Moneda(200m), AuditoriaLibros.Moneda(240m), OrdenReposicion.FormatearNumero(orden)),
                (fila.LIB_ID, fila.AUL_Campo, fila.AUL_ValorAnterior, fila.AUL_ValorNuevo, fila.AUL_Referencia));
            Assert.Contains(OperacionAuditoriaLibro.RevisionPrecio, AuditoriaService.Operaciones);
        }

        [Fact(DisplayName = "Repetir la revisión no vuelve a aumentar")]
        public async Task NoRepite()
        {
            var (_, entrega, _) = await EntregaAsync(120m);
            Assert.True((await Precios.AplicarAsync(entrega, [Cambio(240m)])).Exito);
            var libro = Assert.Single(await Precios.ObtenerAsync(entrega));
            Assert.Equal((RevisionPrecioDTO.OtroPrecio, null), (libro.Impedimento, libro.Proponer(100)));
            var r = await Precios.AplicarAsync(entrega, [Cambio(288m)]);
            Assert.Equal((false, true), (r.Exito, r.Desactualizada));
            Assert.Equal(240m, (await LibroAsync()).LIB_PrecioVenta);
        }

        [Fact(DisplayName = "Con dos entregas, sólo se revisa la última que cambió el costo")]
        public async Task DosEntregas()
        {
            var (orden, primera, _) = await EntregaAsync(120m, unidades: 4);
            var r = await RecibirEnAsync(orden, 150m, 6);
            Assert.NotEqual(primera, r.PreciosARevisar);
            Assert.Equal(RevisionPrecioDTO.OtroCosto, Assert.Single(await Precios.ObtenerAsync(primera)).Impedimento);
            Assert.False((await Precios.AplicarAsync(primera, [Cambio(240m)])).Exito);
            var segunda = Assert.Single(await Precios.ObtenerAsync(r.PreciosARevisar!.Value));
            Assert.Equal((120m, 150m, true), (segunda.CostoAnterior, segunda.CostoRecibido, segunda.SePuede));
        }

        [Fact(DisplayName = "Si otro usuario cambió el precio o dio de baja el libro, lo saltea y lo informa")]
        public async Task OtroUsuario()
        {
            var (_, entrega, _) = await EntregaAsync(120m);
            await CambiarAsync(precio: 250m);
            var r = await Precios.AplicarAsync(entrega, [Cambio(240m)]);
            Assert.Equal((false, true), (r.Exito, r.Desactualizada));
            Assert.Contains("Rayuela", r.Mensaje);
            Assert.Equal(250m, (await LibroAsync()).LIB_PrecioVenta);

            await CambiarAsync(precio: 200m, activo: false);
            Assert.False((await Precios.AplicarAsync(entrega, [Cambio(240m)])).Exito);
            Assert.Equal(200m, (await LibroAsync()).LIB_PrecioVenta);
        }

        [Fact(DisplayName = "Con varios libros, cambia los que puede y nombra los que no")]
        public async Task Varios()
        {
            int otro = await Base.CrearLibroAsync(300m, 0);
            await using (var db = new Libreria())
                await db.Libros.Where(l => l.LIB_ID == otro).ExecuteUpdateAsync(s => s.SetProperty(l => l.LIB_Titulo, "Ficciones"));
            int orden = await Base.CrearOrdenAsync(Proveedor, (Libro, 5, 100m), (otro, 5, 150m));
            await EmitirAsync(orden);
            var recibida = await RecibirEnAsync(orden, 180m, 5);
            int entrega = recibida.PreciosARevisar!.Value;
            Assert.Equal(["Ficciones", "Rayuela"], (await Precios.ObtenerAsync(entrega)).Select(l => l.Titulo));

            await CambiarAsync(precio: 210m);
            var r = await Precios.AplicarAsync(entrega, [Cambio(360m), Cambio(360m, otro)]);
            Assert.True(r.Exito, r.Mensaje);
            Assert.Contains("Se cambió el precio de 1 libro.", r.Mensaje);
            Assert.Contains("• Rayuela", r.Mensaje);
            await using var lectura = new Libreria();
            Assert.Equal(360m, await lectura.Libros.Where(l => l.LIB_ID == otro).Select(l => l.LIB_PrecioVenta).SingleAsync());
        }

        [Fact(DisplayName = "Rechaza un precio que no supera el costo, demasiado alto, repetido o de un libro ajeno a la entrega")]
        public async Task Invalidos()
        {
            var (_, entrega, _) = await EntregaAsync(120m);
            int ajeno = await Base.CrearLibroAsync(200m, 0);
            foreach (var cambios in new IReadOnlyList<CambioPrecio>[]
            {
                [], [Cambio(120m)], [Cambio(120.004m)], [Cambio(0m)], [Cambio(RevisionPrecioDTO.PrecioMaximo + 1)], [Cambio(240m), Cambio(250m)],
                [Cambio(240m, libro: ajeno)], [Cambio(240m), Cambio(240m, libro: ajeno)],
                [Cambio(200m)],
            })
            {
                var r = await Precios.AplicarAsync(entrega, cambios);
                Assert.Equal((false, false), (r.Exito, r.Desactualizada));
                Assert.NotEmpty(r.Mensaje);
            }
            Assert.Equal(200m, (await LibroAsync()).LIB_PrecioVenta);
            Assert.True((await Precios.AplicarAsync(entrega, [Cambio(120.01m)])).Exito);
        }

        [Fact(DisplayName = "Una entrega anulada no se revisa")]
        public async Task Anulada()
        {
            var (orden, entrega, _) = await EntregaAsync(120m);
            Assert.True((await Servicio.AnularRecepcionAsync(orden, entrega, (await LeerAsync(orden)).Version, "Mal cargada")).Exito);
            Assert.Empty(await Precios.ObtenerAsync(entrega));
            Assert.False((await Precios.AplicarAsync(entrega, [Cambio(240m)])).Exito);
            Assert.Equal(200m, (await LibroAsync()).LIB_PrecioVenta);
        }

        [Fact(DisplayName = "Sin permiso para modificar libros se recibe igual, pero no se revisan precios")]
        public async Task SinPermiso()
        {
            Base.IniciarSesion(BaseDePruebas.PermisosOrden);
            var (_, entrega, r) = await EntregaAsync(120m);
            Assert.Equal(entrega, r.PreciosARevisar);
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Precios.ObtenerAsync(entrega));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Precios.AplicarAsync(entrega, [Cambio(240m)]));
            Assert.Equal(200m, (await LibroAsync()).LIB_PrecioVenta);
        }

        [Fact(DisplayName = "Una ficha abierta antes de cambiar el precio no lo pisa")]
        public async Task FichaAbierta()
        {
            var (_, entrega, _) = await EntregaAsync(120m);
            var ficha = (await LibroService.Instancia.ObtenerPorIdAsync(Libro))!;
            Assert.True((await Precios.AplicarAsync(entrega, [Cambio(240m)])).Exito);
            await Assert.ThrowsAsync<ConcurrenciaException>(() => LibroService.Instancia.GuardarAsync(ficha, "cajero"));
            Assert.Equal(240m, (await LibroAsync()).LIB_PrecioVenta);
        }
    }
}
