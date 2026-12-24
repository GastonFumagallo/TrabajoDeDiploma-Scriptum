using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// A quién se le pide cada libro: el proveedor marcado o, si no hay, el activo más barato. Escenario habitual: un libro que
    /// venden dos proveedores, "Caro" a $ 100 y con 10 días de plazo, y "Barato" a $ 90 y con 3 días.
    /// </summary>
    public class ProveedorHabitualTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private int libro, caro, barato;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion([.. PermisosVenta, "AjustarStock", "GenerarOrdenReposicion", "RegistrarRecepcionOrden", "AgregarLibro", "ModificarLibro", "EliminarProveedor"]);
            libro = await Base.CrearLibroAsync(1_000m, 0);
            caro = await Base.CrearProveedorAsync("Caro", (libro, 100m));
            barato = await Base.CrearProveedorAsync("Barato", (libro, 90m));
            await using var db = new Libreria();
            await db.Proveedores.Where(p => p.PROV_ID == caro).ExecuteUpdateAsync(s => s.SetProperty(p => p.PROV_PlazoEntregaDias, 10));
            await db.Proveedores.Where(p => p.PROV_ID == barato).ExecuteUpdateAsync(s => s.SetProperty(p => p.PROV_PlazoEntregaDias, 3));
        }

        /// <summary>Marca desde la ficha del libro, como lo hace la pantalla. Null = sin marcar.</summary>
        private async Task MarcarAsync(int? proveedor)
        {
            var dto = (await LibroService.Instancia.ObtenerPorIdAsync(libro))!;
            foreach (var p in dto.Proveedores) p.Habitual = p.ProveedorId == proveedor;
            await LibroService.Instancia.GuardarAsync(dto);
        }

        private static async Task ActivarAsync(int proveedor, bool activo) =>
            await ProveedorService.Instancia.CambiarEstadoAsync(proveedor, activo);

        private static async Task<int?> EnInventarioAsync() =>
            Assert.Single(await InventarioService.Instancia.ObtenerInventarioAsync(new())).ProveedorHabitualId;

        private static async Task<List<int>> MarcadosAsync()
        {
            await using var db = new Libreria();
            return await db.ProveedoresLibros.Where(pl => pl.PL_Habitual).Select(pl => pl.PROV_ID).ToListAsync();
        }

        [Fact(DisplayName = "Sin marcar, el habitual es el más barato")]
        public async Task SinMarcar()
        {
            Assert.Equal(barato, await EnInventarioAsync());
            Assert.Empty(await MarcadosAsync());
        }

        [Fact(DisplayName = "El marcado vale en el inventario, en los parámetros sugeridos y al generar órdenes")]
        public async Task Marcado()
        {
            await MarcarAsync(caro);

            Assert.Equal(caro, await EnInventarioAsync());
            var sugerencia = Assert.Single(await InventarioService.Instancia.SugerirParametrosAsync(new()));
            Assert.Equal(("Caro", 10), (sugerencia.Proveedor, sugerencia.PlazoEntregaDias));

            var r = await OrdenReposicionService.Instancia.GenerarBorradoresAsync([libro]);
            var orden = await OrdenReposicionService.Instancia.ObtenerOrdenAsync(Assert.Single(r.Ordenes));
            Assert.Equal(caro, orden!.ProveedorId);
        }

        [Fact(DisplayName = "Se cambia de uno a otro en los dos sentidos y se puede desmarcar")]
        public async Task Cambiar()
        {
            await MarcarAsync(caro);
            await MarcarAsync(barato);
            Assert.Equal([barato], await MarcadosAsync());
            await MarcarAsync(caro);
            Assert.Equal([caro], await MarcadosAsync());
            await MarcarAsync(null);
            Assert.Empty(await MarcadosAsync());
            Assert.Equal(barato, await EnInventarioAsync());
        }

        [Fact(DisplayName = "Al quitar el marcado de la ficha y marcar uno nuevo en el mismo guardado, queda el nuevo")]
        public async Task QuitarYAgregar()
        {
            await MarcarAsync(caro);
            int nuevo = await Base.CrearProveedorAsync("Nuevo");

            var dto = (await LibroService.Instancia.ObtenerPorIdAsync(libro))!;
            dto.Proveedores.RemoveAll(p => p.ProveedorId == caro);
            dto.Proveedores.Add(new ProveedorPrecioDTO { ProveedorId = nuevo, PrecioCompra = 120m, Habitual = true });
            await LibroService.Instancia.GuardarAsync(dto);

            Assert.Equal([nuevo], await MarcadosAsync());
            Assert.Equal(nuevo, await EnInventarioAsync());
        }

        [Fact(DisplayName = "Un libro nuevo se guarda con su proveedor marcado")]
        public async Task Alta()
        {
            var dto = (await LibroService.Instancia.ObtenerPorIdAsync(libro))!;
            dto.Id = null;
            foreach (var p in dto.Proveedores) p.Habitual = p.ProveedorId == caro;
            int id = await LibroService.Instancia.GuardarAsync(dto);

            var leido = (await LibroService.Instancia.ObtenerPorIdAsync(id))!;
            Assert.Equal(caro, leido.Proveedores.Single(p => p.Habitual).ProveedorId);
        }

        [Fact(DisplayName = "Con el marcado dado de baja se usa el más barato; al reactivarlo, vuelve")]
        public async Task Inactivo()
        {
            await MarcarAsync(caro);
            await ActivarAsync(caro, false);
            Assert.Equal(barato, await EnInventarioAsync());
            await ActivarAsync(caro, true);
            Assert.Equal(caro, await EnInventarioAsync());
        }

        [Theory(DisplayName = "Recibir con otro costo no cambia la marca, ni la pone en quien no la tenía")]
        [InlineData(true)]
        [InlineData(false)]
        public async Task Recepcion(bool marcado)
        {
            if (marcado) await MarcarAsync(caro);
            int orden = await Base.CrearOrdenAsync(barato, (libro, 5, 90m));
            var detalle = (await OrdenReposicionService.Instancia.ObtenerOrdenAsync(orden))!;
            var r = await OrdenReposicionService.Instancia.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = orden, Version = detalle.Version, ActualizarCostos = true,
                Lineas = [(detalle.Items.Single().DetalleId!.Value, 5, 50m)],
            });
            Assert.True(r.Exito, r.Mensaje);
            Assert.Equal(marcado ? [caro] : [], await MarcadosAsync());
        }

        [Fact(DisplayName = "No se guardan dos marcados, ni desde el servicio ni directo en la base")]
        public async Task DosMarcados()
        {
            var dto = (await LibroService.Instancia.ObtenerPorIdAsync(libro))!;
            dto.Proveedores.ForEach(p => p.Habitual = true);
            await Assert.ThrowsAsync<ValidacionException>(() => LibroService.Instancia.GuardarAsync(dto));

            await using var db = new Libreria();
            await Assert.ThrowsAnyAsync<Exception>(() => db.ProveedoresLibros.ExecuteUpdateAsync(s => s.SetProperty(pl => pl.PL_Habitual, true)));
            Assert.Empty(await MarcadosAsync());
        }

        [Fact(DisplayName = "El cambio queda en la trazabilidad del libro; guardar sin cambios, no")]
        public async Task Trazabilidad()
        {
            await MarcarAsync(caro);
            await MarcarAsync(caro);
            await using var db = new Libreria();
            var fila = Assert.Single(await db.AuditoriaLibros.Where(a => a.LIB_ID == libro).ToListAsync());
            Assert.Equal("Proveedores", fila.AUL_Campo);
            Assert.DoesNotContain("habitual", fila.AUL_ValorAnterior);
            Assert.Matches(@"Caro \([^)]*, habitual\)", fila.AUL_ValorNuevo);
        }

        [Fact(DisplayName = "Si otro usuario guardó la ficha antes, no se cambia la marca")]
        public async Task Concurrencia()
        {
            var vieja = (await LibroService.Instancia.ObtenerPorIdAsync(libro))!;
            await MarcarAsync(caro);
            vieja.Proveedores.ForEach(p => p.Habitual = p.ProveedorId == barato);
            await Assert.ThrowsAsync<ConcurrenciaException>(() => LibroService.Instancia.GuardarAsync(vieja));
            Assert.Equal([caro], await MarcadosAsync());
        }

        [Theory(DisplayName = "Avisa si otro proveedor activo es al menos 5 % más barato que el marcado")]
        [InlineData(95, true, true)]
        [InlineData(95.01, true, false)]
        [InlineData(50, false, false)]
        public async Task MasBarato(double precio, bool activo, bool avisa)
        {
            await MarcarAsync(caro);
            await using (var db = new Libreria())
                await db.ProveedoresLibros.Where(pl => pl.PROV_ID == barato)
                    .ExecuteUpdateAsync(s => s.SetProperty(pl => pl.PL_PrecioCompra, (decimal)precio));
            await ActivarAsync(barato, activo);

            var avisos = await InventarioService.Instancia.ObtenerMasBaratosAsync([libro]);
            if (avisa) Assert.Equal(new MejorPrecioDTO("Rayuela", "Barato", 95m, 100m), Assert.Single(avisos));
            else Assert.Empty(avisos);
        }

        [Fact(DisplayName = "Sin marcar no hay aviso de precio: ya se usa el más barato")]
        public async Task SinAviso() => Assert.Empty(await InventarioService.Instancia.ObtenerMasBaratosAsync([libro]));

        [Fact(DisplayName = "Ver proveedores dice si el habitual se eligió o sale por precio, y lo muestra primero")]
        public async Task VerProveedores()
        {
            async Task<(string, string)[]> LeerAsync() => (await InventarioService.Instancia.ObtenerProveedoresDeLibroAsync(libro))
                .Select(p => (p.Empresa, p.Habitual)).ToArray();

            Assert.Equal([("Barato", "Por precio"), ("Caro", "")], await LeerAsync());
            await MarcarAsync(caro);
            Assert.Equal([("Caro", "Elegido"), ("Barato", "")], await LeerAsync());
            await ActivarAsync(caro, false);
            Assert.Equal([("Barato", "Por precio"), ("Caro", "Inactivo")], await LeerAsync());
        }
    }
}
