using Controladora;
using Controladora.Abm;
using Controladora.Seguridad;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Todo cambio en usuarios, grupos y permisos queda registrado: quién, cuándo, qué se agregó y qué se quitó.</summary>
    public class AuditoriaPermisosTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Sufijo = "@permisos.local";
        private static readonly string[] Permisos =
            ["AgregarUsuario", "ModificarUsuario", "EliminarUsuario", "AgregarGrupo", "ModificarGrupo", "EliminarGrupo", AuditoriaService.PermisoVer];

        private static UsuarioService Usuarios => UsuarioService.Instancia;
        private static GrupoService Grupos => GrupoService.Instancia;
        private static AuditoriaService Auditoria => AuditoriaService.Instancia;
        private Dictionary<string, int> acciones = new();
        private int activo, inactivo;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await LimpiarAsync();
            await using var db = new Libreria();
            foreach (var nombre in new[] { "AnularVenta", "AjustarStock", "AbrirCaja" })
                if (!await db.Acciones.AnyAsync(a => a.ACC_Nombre == nombre)) db.Acciones.Add(new Accion { ACC_Nombre = nombre });
            await db.SaveChangesAsync();
            acciones = await db.Acciones.GroupBy(a => a.ACC_Nombre).ToDictionaryAsync(g => g.Key, g => g.Min(a => a.ACC_ID));
            activo = await db.Estados_Grupos.Where(e => e.EST_GRU_Nombre == Estado_Grupo.Activo).Select(e => e.EST_GRU_ID).SingleAsync();
            inactivo = await db.Estados_Grupos.Where(e => e.EST_GRU_Nombre == Estado_Grupo.Inactivo).Select(e => e.EST_GRU_ID).SingleAsync();
            Base.IniciarSesion(Permisos);
        }

        public override async Task DisposeAsync()
        {
            await LimpiarAsync();
            await base.DisposeAsync();
        }

        private static async Task LimpiarAsync()
        {
            await using var db = new Libreria();
            db.Personas.RemoveRange(await db.Usuarios.Where(u => u.USU_Mail.EndsWith(Sufijo)).Select(u => u.USU_Persona).ToListAsync());
            db.Usuarios.RemoveRange(await db.Usuarios.Where(u => u.USU_Mail.EndsWith(Sufijo)).ToListAsync());
            db.Grupos.RemoveRange(await db.Grupos.Where(g => g.GRU_Descripcion.StartsWith("Prueba")).ToListAsync());
            await db.SaveChangesAsync();
        }

        private List<int> Ids(params string[] nombres) => nombres.Select(n => acciones[n]).ToList();

        private Task<int> GrupoAsync(string nombre = "Vendedores", params string[] permisos) => Grupos.GuardarAsync(new GrupoEdicionDTO
        {
            Nombre = nombre, Descripcion = "Prueba", EstadoId = activo, AccionIds = Ids(permisos.Length == 0 ? ["AbrirCaja", "AjustarStock"] : permisos),
        });

        private static async Task CambiarGrupoAsync(int id, Action<GrupoEdicionDTO> cambio)
        {
            var dto = (await Grupos.ObtenerPorIdAsync(id))!;
            cambio(dto);
            await Grupos.GuardarAsync(dto);
        }

        private static async Task<int> UsuarioAsync(int grupo, string nombre = "mlopez", params int[] directas) =>
            (await Usuarios.CrearAsync(new UsuarioEdicionDTO
            {
                Usuario = nombre, NombreCompleto = "María López", Email = nombre + Sufijo, Dni = "30111222", GrupoIds = [grupo], AccionIds = [.. directas],
            })).UsuarioId;

        private static async Task CambiarUsuarioAsync(int id, Action<UsuarioEdicionDTO> cambio)
        {
            var dto = (await Usuarios.ObtenerPorIdAsync(id))!;
            cambio(dto);
            await Usuarios.EditarAsync(dto);
        }

        private static async Task<List<AuditoriaPermiso>> FilasAsync(string tipo)
        {
            await using var db = new Libreria();
            return await db.AuditoriaPermisos.AsNoTracking().Where(a => a.AUP_Tipo == tipo).OrderBy(a => a.AUP_ID).ToListAsync();
        }

        private static async Task<List<string?>> EventosAsync(string evento)
        {
            await using var db = new Libreria();
            return await db.AuditoriaSeguridad.Where(a => a.AUD_Evento == evento).OrderBy(a => a.AUD_ID).Select(a => a.AUD_Detalle).ToListAsync();
        }

        private static (string, string, string?, string?) Cambio(AuditoriaPermiso f) => (f.AUP_Operacion, f.AUP_Campo, f.AUP_ValorAnterior, f.AUP_ValorNuevo);

        private static FiltroAuditoria Hoy(string? tipo = null, string? texto = null, string? operacion = null, string? usuario = null) =>
            new() { Desde = DateTime.Today, Hasta = DateTime.Today, Tipo = tipo, Texto = texto, Operacion = operacion, Usuario = usuario };

        [Fact(DisplayName = "Alta de grupo: registra sus datos y cada permiso, con el usuario de la sesión y en un solo lote")]
        public async Task AltaGrupo()
        {
            int id = await GrupoAsync();
            var filas = await FilasAsync(TipoAcceso.Grupo);
            Assert.Equal([("Nombre", "Vendedores"), ("Descripción", "Prueba"), ("Estado", "Activo"), ("Permiso", "AbrirCaja"), ("Permiso", "AjustarStock")],
                filas.Select(f => (f.AUP_Campo, f.AUP_ValorNuevo!)));
            Assert.All(filas, f => Assert.Equal((id, "Vendedores", OperacionAuditoriaLibro.Alta, BaseDePruebas.NombreUsuario, null),
                (f.AUP_RegistroId, f.AUP_Nombre, f.AUP_Operacion, f.AUP_Usuario, f.AUP_ValorAnterior)));
            Assert.Single(filas.Select(f => f.AUP_Lote).Distinct());
            Assert.Equal(["Vendedores · 2 permisos agregados"], await EventosAsync(BitacoraSeguridad.GrupoCreado));
        }

        [Fact(DisplayName = "Cambiar permisos de un grupo registra sólo lo que se agregó y lo que se quitó")]
        public async Task PermisosDeGrupo()
        {
            int id = await GrupoAsync();
            await CambiarGrupoAsync(id, g => g.AccionIds = Ids("AbrirCaja", "AnularVenta"));
            Assert.Equal([(OperacionAuditoriaPermiso.PermisoAgregado, "Permiso", null, "AnularVenta"), (OperacionAuditoriaPermiso.PermisoQuitado, "Permiso", "AjustarStock", null)],
                (await FilasAsync(TipoAcceso.Grupo)).Skip(5).Select(Cambio));
            Assert.Equal(["Vendedores · 1 permiso agregado, 1 quitado"], await EventosAsync(BitacoraSeguridad.GrupoModificado));
        }

        [Fact(DisplayName = "Guardar un grupo o un usuario sin cambios no registra nada, tampoco en la bitácora")]
        public async Task SinCambios()
        {
            int grupo = await GrupoAsync(), usuario = await UsuarioAsync(grupo);
            var antes = ((await FilasAsync(TipoAcceso.Grupo)).Count, (await FilasAsync(TipoAcceso.Usuario)).Count);
            await CambiarGrupoAsync(grupo, _ => { });
            await CambiarUsuarioAsync(usuario, _ => { });
            Assert.Equal(antes, ((await FilasAsync(TipoAcceso.Grupo)).Count, (await FilasAsync(TipoAcceso.Usuario)).Count));
            Assert.Empty(await EventosAsync(BitacoraSeguridad.GrupoModificado));
            Assert.Empty(await EventosAsync(BitacoraSeguridad.UsuarioModificado));
        }

        [Fact(DisplayName = "Eliminar un grupo conserva su historial y los permisos que tenía")]
        public async Task EliminarGrupo()
        {
            int id = await GrupoAsync();
            await CambiarGrupoAsync(id, g => (g.Nombre, g.EstadoId) = ("Ventas", inactivo));
            await Grupos.EliminarAsync(id);

            var eliminacion = (await FilasAsync(TipoAcceso.Grupo)).Where(f => f.AUP_Operacion == OperacionAuditoriaPermiso.Eliminacion).ToList();
            Assert.Equal([("Nombre", "Ventas"), ("Descripción", "Prueba"), ("Estado", "Inactivo"), ("Permiso", "AbrirCaja"), ("Permiso", "AjustarStock")],
                eliminacion.Select(f => (f.AUP_Campo, f.AUP_ValorAnterior!)));
            Assert.All(eliminacion, f => Assert.Null(f.AUP_ValorNuevo));
            Assert.Equal(["Ventas · 2 permisos quitados"], await EventosAsync(BitacoraSeguridad.GrupoEliminado));

            Assert.Equal([(TipoAcceso.Grupo, id, "Grupo: Ventas (eliminado)")],
                (await Auditoria.BuscarAccesosAsync("Ventas")).Select(o => (o.Tipo, o.Id, o.Texto)));
            var t = (await Auditoria.ObtenerTrazabilidadAccesoAsync(TipoAcceso.Grupo, id))!;
            Assert.Equal(("Ventas (eliminado)", true), (t.Nombre, t.AltaRegistrada));
            Assert.Equal([("Nombre", "Vendedores", null), ("Descripción", "Prueba", null), ("Estado", "Activo", null), ("Permiso AbrirCaja", "Sí", "No"), ("Permiso AjustarStock", "Sí", "No")],
                t.Estado.Select(e => (e.Campo, e.Original!, e.Actual)));
        }

        [Fact(DisplayName = "Alta de usuario: datos, grupos y permisos directos, sin ninguna clave")]
        public async Task AltaUsuario()
        {
            int grupo = await GrupoAsync(), id = await UsuarioAsync(grupo, directas: acciones["AnularVenta"]);
            var filas = await FilasAsync(TipoAcceso.Usuario);
            Assert.Equal([("Nombre completo", "María López"), ("DNI", "30111222"), ("Email", "mlopez" + Sufijo), ("Estado", "Activo"), ("Grupo", "Vendedores"), ("Permiso", "AnularVenta")],
                filas.Select(f => (f.AUP_Campo, f.AUP_ValorNuevo!)));
            Assert.All(filas, f => Assert.Equal((id, "mlopez", OperacionAuditoriaLibro.Alta), (f.AUP_RegistroId, f.AUP_Nombre, f.AUP_Operacion)));
            Assert.Equal(["mlopez · 1 grupo agregado · 1 permiso agregado"], await EventosAsync(BitacoraSeguridad.UsuarioCreado));
        }

        [Fact(DisplayName = "Cambiar un usuario registra datos, grupos y permisos directos por separado")]
        public async Task CambiarUsuario()
        {
            int ventas = await GrupoAsync(), encargados = await GrupoAsync("Encargados"), id = await UsuarioAsync(ventas);
            int alta = (await FilasAsync(TipoAcceso.Usuario)).Count;
            await CambiarUsuarioAsync(id, u => (u.Telefono, u.GrupoIds, u.AccionIds) = ("341 4000000", [encargados], Ids("AnularVenta")));
            Assert.Equal(
                [(OperacionAuditoriaLibro.Modificacion, "Teléfono", null, "341 4000000"),
                 (OperacionAuditoriaPermiso.GrupoAgregado, "Grupo", null, "Encargados"), (OperacionAuditoriaPermiso.GrupoQuitado, "Grupo", "Vendedores", null),
                 (OperacionAuditoriaPermiso.PermisoAgregado, "Permiso", null, "AnularVenta")],
                (await FilasAsync(TipoAcceso.Usuario)).Skip(alta).Select(Cambio));
            Assert.Equal(["mlopez · Teléfono · 1 grupo agregado, 1 quitado · 1 permiso agregado"], await EventosAsync(BitacoraSeguridad.UsuarioModificado));
        }

        [Fact(DisplayName = "Baja y reactivación quedan registradas desde el listado y desde la ficha; repetirlas no agrega filas")]
        public async Task BajaYReactivacion()
        {
            int id = await UsuarioAsync(await GrupoAsync());
            int alta = (await FilasAsync(TipoAcceso.Usuario)).Count;
            await Usuarios.CambiarEstadoAsync(id, false);
            await Usuarios.CambiarEstadoAsync(id, false);
            await CambiarUsuarioAsync(id, u => u.Activo = true);
            await CambiarUsuarioAsync(id, u => u.Activo = false);
            await Usuarios.ReactivarAsync(id);
            (string, string, string?, string?) baja = ("Baja", "Estado", "Activo", "Inactivo"), reactivacion = ("Reactivación", "Estado", "Inactivo", "Activo");
            Assert.Equal([baja, reactivacion, baja, reactivacion], (await FilasAsync(TipoAcceso.Usuario)).Skip(alta).Select(Cambio));
            Assert.Equal(["mlopez"], await EventosAsync(BitacoraSeguridad.UsuarioDadoDeBaja));
        }

        [Fact(DisplayName = "Si el cambio no se guarda, tampoco queda su registro")]
        public async Task SinCambioSinRegistro()
        {
            int grupo = await GrupoAsync(), id = await UsuarioAsync(grupo);
            var vieja = (await Usuarios.ObtenerPorIdAsync(id))!;
            await CambiarUsuarioAsync(id, u => u.Telefono = "341 4000000");
            var antes = ((await FilasAsync(TipoAcceso.Grupo)).Count, (await FilasAsync(TipoAcceso.Usuario)).Count);

            vieja.AccionIds = Ids("AnularVenta");
            await Assert.ThrowsAsync<ConcurrenciaException>(() => Usuarios.EditarAsync(vieja));
            await Assert.ThrowsAsync<ValidacionException>(() => Grupos.EliminarAsync(grupo));
            await Assert.ThrowsAsync<ValidacionException>(() => GrupoAsync());
            Assert.Equal(antes, ((await FilasAsync(TipoAcceso.Grupo)).Count, (await FilasAsync(TipoAcceso.Usuario)).Count));
        }

        [Fact(DisplayName = "Si no se puede registrar, el cambio tampoco se guarda")]
        public async Task SinRegistroNoHayCambio()
        {
            int grupo = await GrupoAsync(), otro = await GrupoAsync("Encargados"), id = await UsuarioAsync(grupo);
            await using var db = new Libreria();
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE AuditoriaPermisos WITH NOCHECK ADD CONSTRAINT CK_Falla_Prueba CHECK (AUP_Tipo = N'x')");
            try
            {
                await Assert.ThrowsAnyAsync<Exception>(() => GrupoAsync("Nuevo"));
                await Assert.ThrowsAnyAsync<Exception>(() => CambiarGrupoAsync(grupo, g => g.AccionIds = Ids("AnularVenta")));
                await Assert.ThrowsAnyAsync<Exception>(() => Grupos.EliminarAsync(otro));
                await Assert.ThrowsAnyAsync<Exception>(() => UsuarioAsync(grupo, "nuevo"));
                await Assert.ThrowsAnyAsync<Exception>(() => CambiarUsuarioAsync(id, u => u.AccionIds = Ids("AnularVenta")));
                await Assert.ThrowsAnyAsync<Exception>(() => Usuarios.CambiarEstadoAsync(id, false));
            }
            finally
            {
                await db.Database.ExecuteSqlRawAsync("ALTER TABLE AuditoriaPermisos DROP CONSTRAINT CK_Falla_Prueba");
            }
            Assert.Equal(Ids("AbrirCaja", "AjustarStock").Order(), (await Grupos.ObtenerPorIdAsync(grupo))!.AccionIds.Order());
            Assert.NotNull(await Grupos.ObtenerPorIdAsync(otro));
            Assert.False(await Grupos.ExisteNombreAsync("Nuevo"));
            Assert.False(await Usuarios.ExisteNombreUsuarioAsync("nuevo"));
            var u = (await Usuarios.ObtenerPorIdAsync(id))!;
            Assert.Equal((true, 0), (u.Activo, u.AccionIds.Count));
        }

        [Fact(DisplayName = "Una lista larga de permisos queda completa: una fila por cada uno")]
        public async Task ListaCompleta()
        {
            int id = await Grupos.GuardarAsync(new GrupoEdicionDTO { Nombre = "Todo", Descripcion = "Prueba", EstadoId = activo, AccionIds = [.. acciones.Values] });
            Assert.Equal(acciones.Keys.Order(StringComparer.Ordinal),
                (await FilasAsync(TipoAcceso.Grupo)).Where(f => f.AUP_RegistroId == id && f.AUP_Campo == "Permiso").Select(f => f.AUP_ValorNuevo!).Order(StringComparer.Ordinal));
        }

        [Fact(DisplayName = "La consulta filtra por tipo, operación, usuario y nombre, y encuentra a quién se le dio un permiso")]
        public async Task Filtros()
        {
            int ventas = await GrupoAsync(), encargados = await GrupoAsync("Encargados"), id = await UsuarioAsync(ventas);
            await CambiarGrupoAsync(encargados, g => g.AccionIds = Ids("AbrirCaja", "AjustarStock", "AnularVenta"));
            await CambiarUsuarioAsync(id, u => u.AccionIds = Ids("AnularVenta"));
            await CambiarGrupoAsync(ventas, g => g.Nombre = "Mostrador");

            async Task<List<(string, int)>> Quienes(FiltroAuditoria f) =>
                (await Auditoria.ObtenerCambiosPermisosAsync(f)).Select(c => (c.Tipo, c.FichaId)).Distinct().Order().ToList();
            var (v, e, u) = ((TipoAcceso.Grupo, ventas), (TipoAcceso.Grupo, encargados), (TipoAcceso.Usuario, id));

            Assert.Equal([v, e, u], await Quienes(Hoy()));
            Assert.Equal([u], await Quienes(Hoy(tipo: TipoAcceso.Usuario)));
            Assert.Equal([e, u], await Quienes(Hoy(texto: "AnularVenta")));
            Assert.Equal([e, u], await Quienes(Hoy(operacion: OperacionAuditoriaPermiso.PermisoAgregado)));
            Assert.Equal([v], await Quienes(Hoy(texto: "mostrador", operacion: OperacionAuditoriaLibro.Alta)));   // por el nombre actual
            Assert.Equal([v, u], await Quienes(Hoy(texto: "vendedores")));   // por el nombre de entonces, y quién lo tiene asignado
            Assert.Empty(await Quienes(Hoy(usuario: "otro")));
            Assert.Empty(await Quienes(Hoy(texto: "María")));   // los datos personales no se buscan
        }

        [Fact(DisplayName = "El historial muestra permisos y grupos originales y actuales, aunque un grupo cambie de nombre")]
        public async Task Historial()
        {
            int ventas = await GrupoAsync(), id = await UsuarioAsync(ventas);
            await CambiarUsuarioAsync(id, u => u.AccionIds = Ids("AnularVenta"));
            await CambiarUsuarioAsync(id, u => u.AccionIds = Ids("AjustarStock"));
            await CambiarGrupoAsync(ventas, g => g.Nombre = "Mostrador");

            var t = (await Auditoria.ObtenerTrazabilidadAccesoAsync(TipoAcceso.Usuario, id))!;
            Assert.Equal(("mlopez", true), (t.Nombre, t.AltaRegistrada));
            Assert.Equal([("Grupo Mostrador", "Sí", "Sí", 0), ("Permiso AjustarStock", "No", "Sí", 1), ("Permiso AnularVenta", "No", "No", 2)],
                t.Estado.Skip(AuditoriaPermisos.CamposUsuario.Count).Select(e => (e.Campo, e.Original!, e.Actual!, e.Cambios)));
            Assert.Equal(OperacionAuditoriaPermiso.PermisoQuitado, t.Historial[0].Operacion);
            Assert.Null(await Auditoria.ObtenerTrazabilidadAccesoAsync(TipoAcceso.Usuario, int.MaxValue));
        }

        [Fact(DisplayName = "Un grupo anterior a la auditoría reconstruye sus permisos originales")]
        public async Task GrupoAnterior()
        {
            int id = await GrupoAsync();
            await using (var db = new Libreria()) await db.AuditoriaPermisos.ExecuteDeleteAsync();
            await CambiarGrupoAsync(id, g => g.AccionIds = Ids("AbrirCaja", "AnularVenta"));
            var t = (await Auditoria.ObtenerTrazabilidadAccesoAsync(TipoAcceso.Grupo, id))!;
            Assert.False(t.AltaRegistrada);
            Assert.Equal([("Permiso AbrirCaja", "Sí", "Sí"), ("Permiso AjustarStock", "Sí", "No"), ("Permiso AnularVenta", "No", "Sí")],
                t.Estado.Skip(AuditoriaPermisos.CamposGrupo.Count).Select(e => (e.Campo, e.Original!, e.Actual!)));
        }

        [Fact(DisplayName = "El buscador ofrece usuarios por nombre de cuenta o de persona, y grupos, también inactivos")]
        public async Task Buscar()
        {
            int grupo = await GrupoAsync(), id = await UsuarioAsync(grupo);
            await Usuarios.CambiarEstadoAsync(id, false);
            Assert.Equal([(id, "Usuario: mlopez — María López (inactivo)")], (await Auditoria.BuscarAccesosAsync("María L")).Select(o => (o.Id, o.Texto)));
            Assert.Equal([(grupo, "Grupo: Vendedores")], (await Auditoria.BuscarAccesosAsync("vended")).Select(o => (o.Id, o.Texto)));
            var sugerencias = await Auditoria.ObtenerSugerenciasPermisosAsync();
            Assert.All(new[] { "mlopez", "Vendedores", "AnularVenta" }, s => Assert.Contains(s, sugerencias));
        }

        [Fact(DisplayName = "Sin permiso para ver la auditoría no se consulta nada")]
        public async Task SinPermisoDeAuditoria()
        {
            Base.IniciarSesion("ModificarGrupo", "ModificarUsuario");
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.ObtenerCambiosPermisosAsync(Hoy()));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.ObtenerSugerenciasPermisosAsync());
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.BuscarAccesosAsync(""));
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => Auditoria.ObtenerTrazabilidadAccesoAsync(TipoAcceso.Grupo, 1));
        }
    }
}
