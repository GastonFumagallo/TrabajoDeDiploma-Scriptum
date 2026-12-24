using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Clientes, proveedores y libros: el permiso se controla al guardar, no sólo al mostrar los botones.</summary>
    public class PermisosAbmTests(BaseDePruebas b) : PruebaConBase(b)
    {
        /// <summary>Las tres operaciones de cada ficha, sobre un registro que ya existe.</summary>
        private async Task<(Func<Task> Alta, Func<Task> Edicion, Func<bool, Task> Estado, Func<Task> Reactivar)> OperacionesAsync(string entidad)
        {
            switch (entidad)
            {
                case "Cliente":
                    int c = await Base.CrearClienteAsync(0m);
                    return (() => ClienteService.Instancia.GuardarAsync(new ClienteEdicionDTO { Documento = "30111222", Nombre = "Bruno" }),
                        async () => { var f = (await ClienteService.Instancia.ObtenerPorIdAsync(c))!; f.Documento = "28999888"; await ClienteService.Instancia.GuardarAsync(f); },
                        activo => ClienteService.Instancia.CambiarEstadoAsync(c, activo), () => ClienteService.Instancia.ReactivarAsync(c));
                case "Proveedor":
                    int p = await Base.CrearProveedorAsync("Sur");
                    return (() => ProveedorService.Instancia.GuardarAsync(new ProveedorEdicionDTO { CUIT = "30712345612", RazonSocial = "Norte", Contacto = "Beto", Telefono = "341 4000000" }),
                        async () => { var f = (await ProveedorService.Instancia.ObtenerPorIdAsync(p))!; (f.CUIT, f.Telefono) = ("30500000011", "341 4000000"); await ProveedorService.Instancia.GuardarAsync(f); },
                        activo => ProveedorService.Instancia.CambiarEstadoAsync(p, activo), () => ProveedorService.Instancia.ReactivarAsync(p));
                default:
                    int l = await Base.CrearLibroAsync(1_000m, 0);
                    return (async () => { var f = await FichaLibroAsync(l); (f.Id, f.Titulo) = (null, "Otro"); await LibroService.Instancia.GuardarAsync(f); },
                        async () => { var f = await FichaLibroAsync(l); f.Titulo = "Otro"; await LibroService.Instancia.GuardarAsync(f); },
                        activo => LibroService.Instancia.CambiarEstadoAsync(l, activo), () => LibroService.Instancia.ReactivarAsync(l));
            }
        }

        private static async Task<LibroEdicionDTO> FichaLibroAsync(int id) => (await LibroService.Instancia.ObtenerPorIdAsync(id))!;

        [Theory(DisplayName = "Cada operación exige su permiso y con sólo ese permiso funciona")]
        [InlineData("Cliente")]
        [InlineData("Proveedor")]
        [InlineData("Libro")]
        public async Task CadaOperacionExigeSuPermiso(string entidad)
        {
            var (alta, edicion, estado, _) = await OperacionesAsync(entidad);
            foreach (var (permiso, operacion) in new (string, Func<Task>)[] { ("Modificar", edicion), ("Eliminar", () => estado(false)), ("Agregar", alta) })
            {
                Base.IniciarSesion(new[] { "Agregar", "Modificar", "Eliminar" }.Where(p => p != permiso).Select(p => p + entidad).ToArray());
                await Assert.ThrowsAsync<AccesoDenegadoException>(operacion);
                Base.IniciarSesion(permiso + entidad);
                await operacion();
            }
        }

        [Theory(DisplayName = "Reactivar alcanza con agregar o con eliminar, y con ninguno de los dos no se puede")]
        [InlineData("Cliente")]
        [InlineData("Proveedor")]
        [InlineData("Libro")]
        public async Task Reactivar(string entidad)
        {
            var (_, _, estado, reactivar) = await OperacionesAsync(entidad);
            foreach (var permiso in new[] { "Agregar", "Eliminar" })
            {
                Base.IniciarSesion("Eliminar" + entidad);
                await estado(false);
                Base.IniciarSesion("Modificar" + entidad);
                await Assert.ThrowsAsync<AccesoDenegadoException>(reactivar);
                Base.IniciarSesion(permiso + entidad);
                await reactivar();
            }
        }

        [Fact(DisplayName = "La auditoría del libro usa el usuario de la sesión")]
        public async Task UsuarioDeLaSesion()
        {
            int libro = await Base.CrearLibroAsync(1_000m, 0);
            Base.IniciarSesion("ModificarLibro");
            var ficha = await FichaLibroAsync(libro);
            ficha.Titulo = "Bestiario";
            await LibroService.Instancia.GuardarAsync(ficha);
            await using var db = new Libreria();
            Assert.Equal(BaseDePruebas.NombreUsuario, (await db.AuditoriaLibros.SingleAsync(a => a.LIB_ID == libro)).AUL_Usuario);
        }
    }
}
