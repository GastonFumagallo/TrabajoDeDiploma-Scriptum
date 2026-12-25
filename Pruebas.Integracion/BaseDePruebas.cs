using Controladora;
using Controladora.Abm;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using Xunit;

// Todas las pruebas comparten la base y la sesión (singletons): corren de a una.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Pruebas.Integracion
{
    [CollectionDefinition("Base")]
    public sealed class ColeccionBase : ICollectionFixture<BaseDePruebas> { }

    /// <summary>
    /// Base SQL Server propia de las pruebas (<c>Libreria_Pruebas</c>), migrada con las migraciones reales.
    /// Se niega a trabajar contra cualquier base cuyo nombre no termine en <c>_Pruebas</c>.
    /// </summary>
    public sealed class BaseDePruebas
    {
        public const string NombreUsuario = "cajero.pruebas";
        public static readonly string[] PermisosOrden = { "GenerarOrdenReposicion", "RegistrarRecepcionOrden", "CancelarOrden" };
        private int usuarioId;

        public BaseDePruebas()
        {
            ExigirBaseDePruebas(ConfigurationHelper.GetConnectionString("DefaultConnection"));
            using var db = new Libreria();
            db.Database.Migrate();
        }

        public static void ExigirBaseDePruebas(string cadenaConexion)
        {
            var nombre = new SqlConnectionStringBuilder(cadenaConexion).InitialCatalog;
            if (!nombre.EndsWith("_Pruebas", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"Las pruebas no pueden usar la base '{nombre}': su nombre tiene que terminar en _Pruebas.");
        }

        /// <summary>Vacía los datos de operación y deja usuario, Consumidor Final, género y medios de pago.</summary>
        public async Task ReiniciarAsync()
        {
            ExigirBaseDePruebas(ConfigurationHelper.GetConnectionString("DefaultConnection"));
            await using var db = new Libreria();
            await db.CreditosPago.ExecuteDeleteAsync();
            await db.PagosFactura.ExecuteDeleteAsync();
            await db.PagosProveedor.ExecuteDeleteAsync();
            await db.NotasCreditoProveedor.ExecuteDeleteAsync();
            await db.SellosAuditoria.ExecuteDeleteAsync();
            File.Delete(IntegridadAuditoria.RutaMarca);   // la marca de esta PC es de los sellos que se acaban de vaciar
            await db.MovimientosStock.ExecuteDeleteAsync();
            await db.ReintegrosDevolucion.ExecuteDeleteAsync();
            await db.DetallesDevolucion.ExecuteDeleteAsync();
            await db.Devoluciones.ExecuteDeleteAsync();
            await db.CobrosCuenta.ExecuteDeleteAsync();
            await db.PagosVenta.ExecuteDeleteAsync();
            await db.DetallesVenta.ExecuteDeleteAsync();
            await db.Ventas.ExecuteDeleteAsync();
            await db.CajaTotalesMedio.ExecuteDeleteAsync();
            await db.MovimientosCaja.ExecuteDeleteAsync();
            await db.Cajas.ExecuteDeleteAsync();
            await db.AuditoriaSeguridad.ExecuteDeleteAsync();
            await db.EntregasFacturadas.ExecuteDeleteAsync();
            await db.FacturasProveedor.ExecuteDeleteAsync();
            await db.DetallesDevolucionProveedor.ExecuteDeleteAsync();
            await db.DevolucionesProveedor.ExecuteDeleteAsync();
            await db.DetallesRecepcion.ExecuteDeleteAsync();
            await db.EnviosOrden.ExecuteDeleteAsync();
            await db.RecepcionesOrden.ExecuteDeleteAsync();
            await db.DetallesOrdenReposicion.ExecuteDeleteAsync();
            await db.OrdenesReposicion.ExecuteDeleteAsync();
            await db.ProveedoresLibros.ExecuteDeleteAsync();
            await db.AuditoriaFichas.ExecuteDeleteAsync();
            await db.AuditoriaPermisos.ExecuteDeleteAsync();
            await db.Clientes.Where(c => !c.CLI_ConsumidorFinal).ExecuteDeleteAsync();
            await db.Proveedores.ExecuteDeleteAsync();
            await db.AuditoriaLibros.ExecuteDeleteAsync();
            await db.Libros.ExecuteDeleteAsync();
            await db.MetodosPago.ExecuteDeleteAsync();

            db.MetodosPago.AddRange(
                new MetodoPago { MP_Nombre = "Efectivo", MP_Estado = true, MP_Tipo = TipoMedioPago.Efectivo },
                new MetodoPago { MP_Nombre = "Tarjeta de débito", MP_Estado = true, MP_Tipo = TipoMedioPago.Debito, MP_PorcentajeAjuste = -5m },
                new MetodoPago { MP_Nombre = "Tarjeta de crédito", MP_Estado = true, MP_Tipo = TipoMedioPago.Credito, MP_PorcentajeAjuste = 10m },
                new MetodoPago { MP_Nombre = "Transferencia", MP_Estado = true, MP_Tipo = TipoMedioPago.Transferencia, MP_PorcentajeAjuste = -2m });
            if (!await db.Generos.AnyAsync())
                db.Generos.Add(new Genero { GEN_Nombre = "Novela", GEN_Descripcion = "" });

            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.USU_Nombre == NombreUsuario);
            if (usuario == null)
            {
                usuario = new Usuario
                {
                    USU_Nombre = NombreUsuario,
                    USU_Clave = "sin-clave",
                    USU_Mail = "cajero@pruebas.local",
                    USU_Persona = new Persona { PER_Nombre = "Cajero de pruebas", PER_Mail = "", PER_Telefono = "" },
                };
                db.Usuarios.Add(usuario);
            }
            await db.SaveChangesAsync();
            usuarioId = usuario.USU_ID;
            await ClienteService.Instancia.ObtenerConsumidorFinalAsync();
        }

        /// <summary>Inicia sesión con un usuario que no es administrador y tiene sólo los permisos indicados.</summary>
        public void IniciarSesion(params string[] permisos)
        {
            var usuario = new Usuario { USU_ID = usuarioId, USU_Nombre = NombreUsuario };
            Sesion.Instancia.Usuario = usuario;
            PermisoService.Instancia.UsuarioActual = usuario;
            PermisoService.Instancia.CargarPermisos(permisos.ToList(), new List<string>());
        }

        public void CerrarSesion()
        {
            Sesion.Instancia.Usuario = null!;
            PermisoService.Instancia.Logout();
        }

        public async Task<int> CrearLibroAsync(decimal precio, int stock)
        {
            await using var db = new Libreria();
            var libro = new Libro
            {
                LIB_Titulo = "Rayuela", LIB_Autor = "Julio Cortázar", LIB_Descripcion = "", LIB_Editorial = "Alfaguara",
                LIB_PrecioVenta = precio, LIB_PrecioCosto = precio / 2, LIB_Stock = stock,
                GEN_ID = await db.Generos.Select(g => g.GEN_ID).FirstAsync(),
            };
            db.Libros.Add(libro);
            await db.SaveChangesAsync();
            return libro.LIB_ID;
        }

        public async Task<int> MedioAsync(string nombre)
        {
            await using var db = new Libreria();
            return await db.MetodosPago.Where(m => m.MP_Nombre == nombre).Select(m => m.MP_ID).SingleAsync();
        }

        /// <summary>Deja activo el medio "Cuenta corriente" y devuelve su Id.</summary>
        public async Task<int> HabilitarCuentaCorrienteAsync(decimal ajuste = 0m)
        {
            await using var db = new Libreria();
            var medio = await db.MetodosPago.FirstOrDefaultAsync(m => m.MP_Tipo == TipoMedioPago.CuentaCorriente)
                        ?? db.MetodosPago.Add(new MetodoPago { MP_Nombre = "Cuenta corriente", MP_Tipo = TipoMedioPago.CuentaCorriente }).Entity;
            (medio.MP_Estado, medio.MP_PorcentajeAjuste) = (true, ajuste);
            await db.SaveChangesAsync();
            return medio.MP_ID;
        }

        public async Task<int> CrearClienteAsync(decimal limite, string nombre = "Ana Pérez")
        {
            await using var db = new Libreria();
            var cliente = new Cliente
            {
                CLI_LimiteCredito = limite, CLI_Persona = new Persona { PER_Nombre = nombre, PER_Mail = "", PER_Telefono = "" },
            };
            db.Clientes.Add(cliente);
            await db.SaveChangesAsync();
            return cliente.CLI_ID;
        }

        /// <summary>Proveedor activo con correo y los precios pactados indicados.</summary>
        public async Task<int> CrearProveedorAsync(string empresa, params (int LibroId, decimal Precio)[] libros)
        {
            await using var db = new Libreria();
            var proveedor = new Proveedor
            {
                PROV_Empresa = empresa,
                PER_Proveedor = new Persona { PER_Nombre = "Contacto de " + empresa, PER_Mail = "proveedor@pruebas.local", PER_Telefono = "" },
                PROV_Libros = libros.Select(l => new ProveedorLibro { LIB_ID = l.LibroId, PL_PrecioCompra = l.Precio }).ToList(),
            };
            db.Proveedores.Add(proveedor);
            await db.SaveChangesAsync();
            return proveedor.PROV_ID;
        }

        /// <summary>Orden en borrador, creada por el servicio. Requiere sesión con permiso para generar órdenes.</summary>
        public async Task<int> CrearOrdenAsync(int proveedorId, params (int LibroId, int Cantidad, decimal Costo)[] items)
        {
            var r = await OrdenReposicionService.Instancia.GuardarAsync(new GuardarOrdenSolicitud { ProveedorId = proveedorId, Items = items });
            Assert.True(r.Exito, r.Mensaje);
            return r.Id;
        }

        /// <summary>Registra una venta con recibido de sobra y devuelve su Id. Requiere caja abierta y sesión.</summary>
        public async Task<int> VenderAsync(int libroId, int cantidad, int medioId)
        {
            var resultado = await FacadeVentas.Instancia.RegistrarVentaAsync(Solicitud(libroId, cantidad, medioId));
            Assert.True(resultado.Exito, resultado.Mensaje);
            return resultado.VentaId;
        }

        public static SolicitudVenta Solicitud(int libroId, int cantidad, int medioId, decimal descuento = 0m) => new()
        {
            Pagos = [new(medioId)],
            PorcentajeDescuento = descuento,
            MontoRecibido = 9_999_999m,
            Items = new[] { new ItemVentaSolicitud(libroId, cantidad) },
        };

        /// <summary>Paga <paramref name="importe1"/> con el primer medio y el resto con el segundo.</summary>
        public static SolicitudVenta SolicitudCombinada(int libroId, int cantidad, int medio1, decimal importe1, int medio2,
            decimal recibido = 9_999_999m) => new()
        {
            Pagos = [new(medio1, importe1), new(medio2)],
            MontoRecibido = recibido,
            Items = [new(libroId, cantidad)],
        };

        public async Task<int> VenderCombinadoAsync(int libroId, int cantidad, int medio1, decimal importe1, int medio2,
            decimal recibido = 9_999_999m)
        {
            var resultado = await FacadeVentas.Instancia.RegistrarVentaAsync(SolicitudCombinada(libroId, cantidad, medio1, importe1, medio2, recibido));
            Assert.True(resultado.Exito, resultado.Mensaje);
            return resultado.VentaId;
        }
    }

    /// <summary>Base de cada clase de pruebas: datos limpios y sesión con todos los permisos de ventas.</summary>
    [Collection("Base")]
    public abstract class PruebaConBase(BaseDePruebas baseDePruebas) : IAsyncLifetime
    {
        protected static readonly string[] PermisosVenta =
            { "RealizarVenta", "AplicarDescuento", "AnularVenta", "AbrirCaja", "CerrarCaja", "VerHistorialCajas", "RegistrarDevolucion",
              "VenderCuentaCorriente", "CobrarCuentaCorriente" };

        protected BaseDePruebas Base { get; } = baseDePruebas;

        public virtual async Task InitializeAsync()
        {
            await Base.ReiniciarAsync();
            Base.IniciarSesion(PermisosVenta);
        }

        public virtual Task DisposeAsync()
        {
            Base.CerrarSesion();
            return Task.CompletedTask;
        }

        protected static async Task<int> StockAsync(int libroId)
        {
            await using var db = new Libreria();
            return await db.Libros.Where(l => l.LIB_ID == libroId).Select(l => l.LIB_Stock).SingleAsync();
        }
    }
}
