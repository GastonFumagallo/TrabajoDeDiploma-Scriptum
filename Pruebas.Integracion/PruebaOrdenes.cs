using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Base de las pruebas de órdenes: un libro sin stock, un proveedor y la sesión con los permisos de órdenes.</summary>
    public abstract class PruebaOrdenes(BaseDePruebas b) : PruebaConBase(b)
    {
        protected const string Generar = "GenerarOrdenReposicion", Recibir = "RegistrarRecepcionOrden", Cancelar = "CancelarOrden";
        protected const string Motivo = "Sin respuesta";

        protected static OrdenReposicionService Servicio => OrdenReposicionService.Instancia;
        protected int Libro { get; private set; }
        protected int Proveedor { get; private set; }

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion(BaseDePruebas.PermisosOrden);
            Libro = await Base.CrearLibroAsync(200m, 0);
            Proveedor = await Base.CrearProveedorAsync("Distribuidora Sur", (Libro, 100m));
        }

        /// <summary>Borrador por 10 unidades del libro a $ 100.</summary>
        protected Task<int> CrearOrdenAsync(int cantidad = 10) => Base.CrearOrdenAsync(Proveedor, (Libro, cantidad, 100m));

        protected static async Task<OrdenReposicionDetalleDTO> LeerAsync(int orden) => (await Servicio.ObtenerOrdenAsync(orden))!;

        protected static async Task<OrdenReposicion> FilaAsync(int orden)
        {
            await using var db = new Libreria();
            return await db.OrdenesReposicion.AsNoTracking().SingleAsync(o => o.OR_ID == orden);
        }

        protected static async Task EmitirAsync(int orden)
        {
            var r = await Servicio.EmitirAsync(orden, (await LeerAsync(orden)).Version, enviarEmail: false);
            Assert.True(r.Exito, r.Mensaje);
        }

        /// <summary>Recibe esa cantidad de cada ítem, al costo indicado.</summary>
        protected static async Task<ResultadoOperacion> RecibirAsync(int orden, int cantidad, decimal costo = 100m, int? version = null)
        {
            var datos = await LeerAsync(orden);
            return await Servicio.RecibirAsync(new RecepcionOrdenSolicitud
            {
                OrdenId = orden,
                Version = version ?? datos.Version,
                Lineas = datos.Items.Select(i => (i.DetalleId!.Value, cantidad, costo)).ToList(),
            });
        }
    }
}
