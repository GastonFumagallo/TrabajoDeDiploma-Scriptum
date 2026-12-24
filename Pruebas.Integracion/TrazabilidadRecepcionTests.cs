using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Lo que una entrega cambia en el libro queda en su trazabilidad: el costo y el precio de ese proveedor.</summary>
    public class TrazabilidadRecepcionTests(BaseDePruebas b) : PruebaOrdenes(b)
    {
        private async Task<int> RecibirAsync(decimal costo, bool actualizar = true)
        {
            int orden = await CrearOrdenAsync();
            await EmitirAsync(orden);
            var datos = await LeerAsync(orden);
            var r = await Servicio.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = orden, Version = datos.Version, ActualizarCostos = actualizar,
                Lineas = datos.Items.Select(i => (i.DetalleId!.Value, 10, costo)).ToList(),
            });
            Assert.True(r.Exito, r.Mensaje);
            return orden;
        }

        private async Task<List<AuditoriaLibro>> FilasAsync()
        {
            await using var db = new Libreria();
            return await db.AuditoriaLibros.AsNoTracking().Where(a => a.LIB_ID == Libro).OrderBy(a => a.AUL_ID).ToListAsync();
        }

        [Fact(DisplayName = "Al recibir quedan el costo y el precio del proveedor, en el mismo cambio y con la orden")]
        public async Task CostoYProveedor()
        {
            int orden = await RecibirAsync(120m);
            var filas = await FilasAsync();
            Assert.Equal(["Precio de costo", "Proveedores"], filas.Select(f => f.AUL_Campo));
            Assert.Single(filas.Select(f => f.AUL_Lote).Distinct());
            Assert.All(filas, f => Assert.Equal((OperacionAuditoriaLibro.RecepcionOrden, OrdenReposicion.FormatearNumero(orden)), (f.AUL_Operacion, f.AUL_Referencia)));
            Assert.Contains(AuditoriaLibros.Moneda(100m)!, filas[1].AUL_ValorAnterior);
            Assert.Contains(AuditoriaLibros.Moneda(120m)!, filas[1].AUL_ValorNuevo);
        }

        [Fact(DisplayName = "Lo registrado coincide con los proveedores que quedan en el libro")]
        public async Task Coincide()
        {
            await RecibirAsync(120m);
            await using var db = new Libreria();
            var actual = await AuditoriaLibros.InstantaneaAsync(db, await db.Libros.AsNoTracking().SingleAsync(l => l.LIB_ID == Libro), default);
            Assert.Equal(actual["Proveedores"], (await FilasAsync()).Single(f => f.AUL_Campo == "Proveedores").AUL_ValorNuevo);
        }

        [Fact(DisplayName = "Si el proveedor no figuraba en el libro, queda registrado que se agregó")]
        public async Task ProveedorNuevo()
        {
            await using (var db = new Libreria()) await db.ProveedoresLibros.Where(p => p.LIB_ID == Libro).ExecuteDeleteAsync();
            await RecibirAsync(100m);
            var fila = Assert.Single(await FilasAsync());
            Assert.Equal(("Proveedores", null), (fila.AUL_Campo, fila.AUL_ValorAnterior));
            Assert.Contains(AuditoriaLibros.Moneda(100m)!, fila.AUL_ValorNuevo);
        }

        [Fact(DisplayName = "Si sólo cambia el precio del proveedor, sólo se registra eso")]
        public async Task SoloProveedor()
        {
            await using (var db = new Libreria())
                await db.ProveedoresLibros.Where(p => p.LIB_ID == Libro).ExecuteUpdateAsync(s => s.SetProperty(p => p.PL_PrecioCompra, 90m));
            await RecibirAsync(100m);
            Assert.Equal("Proveedores", Assert.Single(await FilasAsync()).AUL_Campo);
        }

        [Theory(DisplayName = "Si nada cambia, o no se actualizan los costos, no se registra nada")]
        [InlineData(100, true)]
        [InlineData(120, false)]
        public async Task SinCambios(int costo, bool actualizar)
        {
            await RecibirAsync(costo, actualizar);
            Assert.Empty(await FilasAsync());
        }
    }
}
