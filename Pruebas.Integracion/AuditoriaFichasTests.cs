using Controladora;
using Controladora.Abm;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Todo cambio en la ficha de un cliente o de un proveedor queda registrado: quién, cuándo, qué había y qué quedó.</summary>
    public class AuditoriaFichasTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private static readonly string[] Permisos =
            ["AgregarCliente", "ModificarCliente", "EliminarCliente", "AgregarProveedor", "ModificarProveedor", "EliminarProveedor", AuditoriaService.PermisoVer];

        private static ClienteService Clientes => ClienteService.Instancia;
        private static ProveedorService Proveedores => ProveedorService.Instancia;
        private static AuditoriaService Auditoria => AuditoriaService.Instancia;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            Base.IniciarSesion(Permisos);
        }

        private static ClienteEdicionDTO Ana() => new()
        {
            Documento = "30111222", Nombre = "Ana Pérez", Telefono = "341 4000000", LimiteCredito = 50_000m,
        };

        private static ProveedorEdicionDTO Norte() => new()
        {
            CUIT = "30-71234561-2", RazonSocial = "Norte", Contacto = "Beto", Telefono = "341 4000000", PlazoEntregaDias = 7,
        };

        private static async Task<List<AuditoriaFicha>> FilasAsync()
        {
            await using var db = new Libreria();
            return await db.AuditoriaFichas.AsNoTracking().OrderBy(a => a.AUF_ID).ToListAsync();
        }

        private static FiltroAuditoria Hoy(string? tipo = null, string? texto = null, string? operacion = null, string? usuario = null) =>
            new() { Desde = DateTime.Today, Hasta = DateTime.Today, Tipo = tipo, Texto = texto, Operacion = operacion, Usuario = usuario };

        [Fact(DisplayName = "Alta de cliente: registra los campos con valor, con el usuario de la sesión")]
        public async Task AltaCliente()
        {
            int id = await Clientes.GuardarAsync(Ana());
            var filas = await FilasAsync();
            Assert.Equal(["Tipo de documento", "Documento", "Nombre", "Teléfono", "Límite de crédito", "Estado"], filas.Select(f => f.AUF_Campo));
            Assert.All(filas, f => Assert.Equal((id, null, OperacionAuditoriaLibro.Alta, BaseDePruebas.NombreUsuario, null),
                (f.CLI_ID, f.PROV_ID, f.AUF_Operacion, f.AUF_Usuario, f.AUF_ValorAnterior)));
            Assert.Single(filas.Select(f => f.AUF_Lote).Distinct());
        }

        [Fact(DisplayName = "Cambiar el límite de crédito registra sólo ese campo; guardar sin cambios no registra nada")]
        public async Task ModificarCliente()
        {
            int id = await Clientes.GuardarAsync(Ana());
            int alta = (await FilasAsync()).Count;
            var ficha = (await Clientes.ObtenerPorIdAsync(id))!;
            await Clientes.GuardarAsync(ficha);
            Assert.Equal(alta, (await FilasAsync()).Count);

            ficha = (await Clientes.ObtenerPorIdAsync(id))!;
            ficha.LimiteCredito = 200_000m;
            await Clientes.GuardarAsync(ficha);
            var fila = Assert.Single((await FilasAsync()).Skip(alta));
            Assert.Equal((OperacionAuditoriaLibro.Modificacion, "Límite de crédito", AuditoriaLibros.Moneda(50_000m), AuditoriaLibros.Moneda(200_000m)),
                (fila.AUF_Operacion, fila.AUF_Campo, fila.AUF_ValorAnterior, fila.AUF_ValorNuevo));
        }

        [Fact(DisplayName = "Proveedor: alta, cambio de CUIT y plazo, con valores legibles y en un solo lote")]
        public async Task ModificarProveedor()
        {
            int id = await Proveedores.GuardarAsync(Norte());
            int alta = (await FilasAsync()).Count;
            Assert.Equal(6, alta);
            var ficha = (await Proveedores.ObtenerPorIdAsync(id))!;
            ficha.PlazoEntregaDias = 1;
            ficha.Observaciones = "Entrega los martes";
            await Proveedores.GuardarAsync(ficha);

            var filas = (await FilasAsync()).Skip(alta).ToList();
            Assert.Equal([("Observaciones", null, "Entrega los martes"), ("Plazo de entrega", "7 días", "1 día")],
                filas.Select(f => (f.AUF_Campo, f.AUF_ValorAnterior, f.AUF_ValorNuevo)));
            Assert.All(filas, f => Assert.Equal((null, id), (f.CLI_ID, f.PROV_ID)));
            Assert.Single(filas.Select(f => f.AUF_Lote).Distinct());
        }

        [Fact(DisplayName = "Baja y reactivación quedan registradas; repetirlas no agrega filas")]
        public async Task BajaYReactivacion()
        {
            int cliente = await Clientes.GuardarAsync(Ana()), proveedor = await Proveedores.GuardarAsync(Norte());
            int altas = (await FilasAsync()).Count;
            await Clientes.CambiarEstadoAsync(cliente, false);
            await Clientes.CambiarEstadoAsync(cliente, false);
            await Clientes.ReactivarAsync(cliente);
            await Proveedores.CambiarEstadoAsync(proveedor, false);
            await Proveedores.CambiarEstadoAsync(proveedor, false);
            await Proveedores.ReactivarAsync(proveedor);

            Assert.Equal(
                [(cliente, null, "Baja", "Activo", "Inactivo"), (cliente, null, "Reactivación", "Inactivo", "Activo"),
                 (null, proveedor, "Baja", "Activo", "Inactivo"), (null, proveedor, "Reactivación", "Inactivo", "Activo")],
                (await FilasAsync()).Skip(altas).Select(f => ((int?)f.CLI_ID, (int?)f.PROV_ID, f.AUF_Operacion, f.AUF_ValorAnterior!, f.AUF_ValorNuevo!)));
        }

        [Fact(DisplayName = "Si el cambio no se guarda, tampoco queda su registro")]
        public async Task SinCambioSinRegistro()
        {
            int id = await Clientes.GuardarAsync(Ana());
            var vieja = (await Clientes.ObtenerPorIdAsync(id))!;
            var ficha = (await Clientes.ObtenerPorIdAsync(id))!;
            ficha.Localidad = "Rosario";
            await Clientes.GuardarAsync(ficha);
            int antes = (await FilasAsync()).Count;

            vieja.LimiteCredito = 0m;
            await Assert.ThrowsAsync<ConcurrenciaException>(() => Clientes.GuardarAsync(vieja));
            await Assert.ThrowsAsync<ConcurrenciaException>(() => Proveedores.CambiarEstadoAsync(int.MaxValue, false));
            Assert.Equal(antes, (await FilasAsync()).Count);
        }

        [Fact(DisplayName = "Si no se puede registrar, el cambio tampoco se guarda")]
        public async Task SinRegistroNoHayCambio()
        {
            int cliente = await Clientes.GuardarAsync(Ana()), proveedor = await Proveedores.GuardarAsync(Norte());
            await using var db = new Libreria();
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE AuditoriaFichas WITH NOCHECK ADD CONSTRAINT CK_Falla_Prueba CHECK (AUF_Operacion = N'Alta')");
            try
            {
                var ficha = (await Clientes.ObtenerPorIdAsync(cliente))!;
                ficha.LimiteCredito = 1m;
                await Assert.ThrowsAnyAsync<Exception>(() => Clientes.GuardarAsync(ficha));
                await Assert.ThrowsAnyAsync<Exception>(() => Clientes.CambiarEstadoAsync(cliente, false));
                await Assert.ThrowsAnyAsync<Exception>(() => Proveedores.CambiarEstadoAsync(proveedor, false));
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE AuditoriaFichas DROP CONSTRAINT CK_Falla_Prueba");
            }
            var actual = (await Clientes.ObtenerPorIdAsync(cliente))!;
            Assert.Equal((50_000m, true), (actual.LimiteCredito, actual.Activo));
            Assert.True((await Proveedores.ObtenerPorIdAsync(proveedor))!.Activo);
        }

        [Fact(DisplayName = "La base no acepta un registro sin ficha ni uno de dos fichas a la vez")]
        public async Task UnaSolaFicha()
        {
            int cliente = await Base.CrearClienteAsync(0m), proveedor = await Base.CrearProveedorAsync("Sur");
            foreach (var (c, p) in new (int?, int?)[] { (null, null), (cliente, proveedor) })
            {
                await using var db = new Libreria();
                db.AuditoriaFichas.Add(new AuditoriaFicha { CLI_ID = c, PROV_ID = p, AUF_Campo = "x" });
                var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
                Assert.Contains("CK_AuditoriaFichas_Ficha", ex.InnerException!.Message);
            }
        }

        [Fact(DisplayName = "La consulta filtra por tipo, operación, usuario, nombre y documento con o sin guiones")]
        public async Task Filtros()
        {
            int cliente = await Clientes.GuardarAsync(Ana()), proveedor = await Proveedores.GuardarAsync(Norte());
            await Clientes.CambiarEstadoAsync(cliente, false);

            async Task<List<(string, int)>> Fichas(FiltroAuditoria f) =>
                (await Auditoria.ObtenerCambiosFichasAsync(f)).Select(c => (c.Tipo, c.FichaId)).Distinct().Order().ToList();
            var (ana, norte) = ((TipoFicha.Cliente, cliente), (TipoFicha.Proveedor, proveedor));

            Assert.Equal([ana, norte], await Fichas(Hoy()));
            Assert.Equal([ana], await Fichas(Hoy(tipo: TipoFicha.Cliente)));
            Assert.Equal([norte], await Fichas(Hoy(tipo: TipoFicha.Proveedor)));
            Assert.Equal([ana], await Fichas(Hoy(operacion: OperacionAuditoriaLibro.Baja)));
            Assert.Equal([ana], await Fichas(Hoy(texto: "pérez")));
            Assert.Equal([norte], await Fichas(Hoy(texto: "30-71234561-2")));
            Assert.Equal([norte], await Fichas(Hoy(texto: "30712345612")));
            Assert.Empty(await Fichas(Hoy(texto: "no existe 30")));
            Assert.Empty(await Fichas(Hoy(usuario: "otro")));

            var baja = Assert.Single(await Auditoria.ObtenerCambiosFichasAsync(Hoy(operacion: OperacionAuditoriaLibro.Baja)));
            Assert.Equal(("Ana Pérez", "30111222", "Estado"), (baja.Nombre, baja.Documento, baja.Campo));
            Assert.Equal("30-71234561-2", (await Auditoria.ObtenerCambiosFichasAsync(Hoy(tipo: TipoFicha.Proveedor)))[0].Documento);
        }

        [Fact(DisplayName = "El historial muestra el estado original, el actual y los cambios del más nuevo al más viejo")]
        public async Task Historial()
        {
            int id = await Proveedores.GuardarAsync(Norte());
            var ficha = (await Proveedores.ObtenerPorIdAsync(id))!;
            ficha.RazonSocial = "Norte SA";
            await Proveedores.GuardarAsync(ficha);

            var t = (await Auditoria.ObtenerTrazabilidadFichaAsync(TipoFicha.Proveedor, id))!;
            Assert.Equal(("Norte SA", "30-71234561-2", true), (t.Nombre, t.Documento, t.AltaRegistrada));
            Assert.Equal(AuditoriaFichas.CamposProveedor, t.Estado.Select(e => e.Campo));
            var razon = t.Estado.Single(e => e.Campo == "Razón social");
            Assert.Equal(("Norte", "Norte SA", 1), (razon.Original, razon.Actual, razon.Cambios));
            Assert.Equal(OperacionAuditoriaLibro.Modificacion, t.Historial[0].Operacion);
            Assert.Null(await Auditoria.ObtenerTrazabilidadFichaAsync(TipoFicha.Proveedor, int.MaxValue));
        }

        [Fact(DisplayName = "Una ficha anterior a la auditoría reconstruye su estado original desde el primer cambio")]
        public async Task FichaAnterior()
        {
            int id = await Base.CrearClienteAsync(10_000m, "Bruno Díaz");
            await Clientes.CambiarEstadoAsync(id, false);
            var t = (await Auditoria.ObtenerTrazabilidadFichaAsync(TipoFicha.Cliente, id))!;
            Assert.False(t.AltaRegistrada);
            Assert.Equal(("Activo", "Inactivo"), t.Estado.Where(e => e.Campo == "Estado").Select(e => (e.Original!, e.Actual!)).Single());
            Assert.Equal((AuditoriaLibros.Moneda(10_000m), 0), t.Estado.Where(e => e.Campo == "Límite de crédito").Select(e => (e.Original!, e.Cambios)).Single());
        }

        [Fact(DisplayName = "El buscador ofrece clientes y proveedores, también inactivos, pero no a Consumidor Final")]
        public async Task Buscar()
        {
            int cliente = await Clientes.GuardarAsync(Ana()), proveedor = await Proveedores.GuardarAsync(Norte());
            await Clientes.CambiarEstadoAsync(cliente, false);
            Assert.Equal([(TipoFicha.Cliente, cliente, "Cliente: Ana Pérez — 30111222 (inactivo)"), (TipoFicha.Proveedor, proveedor, "Proveedor: Norte — 30-71234561-2")],
                (await Auditoria.BuscarFichasAsync("")).Select(f => (f.Tipo, f.Id, f.Texto)));
            Assert.Equal(proveedor, Assert.Single(await Auditoria.BuscarFichasAsync("30-7123")).Id);
            Assert.Equal(["30111222", "30-71234561-2", "Ana Pérez", "Norte"], (await Auditoria.ObtenerSugerenciasFichasAsync()).OrderBy(s => char.IsLetter(s[0])).ThenBy(s => s[0] == 'N').ThenBy(s => s.Length));
        }

        [Fact(DisplayName = "Sin permiso para ver la auditoría no se consulta nada")]
        public async Task SinPermisoDeAuditoria()
        {
            Base.IniciarSesion();
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.ObtenerCambiosFichasAsync(Hoy()));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.BuscarFichasAsync(""));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.ObtenerTrazabilidadFichaAsync(TipoFicha.Cliente, 1));
        }
    }
}
