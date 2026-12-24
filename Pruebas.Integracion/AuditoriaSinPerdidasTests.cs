using Controladora;
using Controladora.Seguridad;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>
    /// Ningún evento de seguridad se pierde: los cambios se guardan junto con su evento, y los demás esperan en la PC
    /// hasta poder cargarse. Las fallas son reales: un disparador de la base rechaza toda fila nueva de la bitácora.
    /// </summary>
    public class AuditoriaSinPerdidasTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private const string Sufijo = "@bitacora.local", Clave = "Clave-Segura-9731";
        private static readonly string[] Permisos =
            ["AgregarUsuario", "ModificarUsuario", "EliminarUsuario", "ResetearClave", "AgregarGrupo", "ModificarGrupo", "EliminarGrupo",
             ControladoraMetodosPago.PermisoGestionar, AuditoriaService.PermisoVer, "AjustarStock"];

        private static UsuarioService Usuarios => UsuarioService.Instancia;
        private static GrupoService Grupos => GrupoService.Instancia;
        private static ControladoraMetodosPago Medios => ControladoraMetodosPago.Instancia;
        private int activo, permiso;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            await LimpiarAsync();
            await using var db = new Libreria();
            activo = await db.Estados_Grupos.Where(e => e.EST_GRU_Nombre == Estado_Grupo.Activo).Select(e => e.EST_GRU_ID).SingleAsync();
            if (!await db.Acciones.AnyAsync(a => a.ACC_Nombre == "AbrirCaja"))
            {
                db.Acciones.Add(new Accion { ACC_Nombre = "AbrirCaja" });
                await db.SaveChangesAsync();
            }
            permiso = await db.Acciones.Where(a => a.ACC_Nombre == "AbrirCaja").MinAsync(a => a.ACC_ID);
            Base.IniciarSesion(Permisos);
        }

        public override async Task DisposeAsync()
        {
            await LimpiarAsync();
            await base.DisposeAsync();
        }

        private static async Task LimpiarAsync()
        {
            File.Delete(EventosPendientes.Ruta);
            File.Delete(EventosPendientes.RutaIlegibles);
            await using var db = new Libreria();
            db.Personas.RemoveRange(await db.Usuarios.Where(u => u.USU_Mail.EndsWith(Sufijo)).Select(u => u.USU_Persona).ToListAsync());
            db.Usuarios.RemoveRange(await db.Usuarios.Where(u => u.USU_Mail.EndsWith(Sufijo)).ToListAsync());
            db.Grupos.RemoveRange(await db.Grupos.Where(g => g.GRU_Descripcion.StartsWith("Prueba")).ToListAsync());
            await db.SaveChangesAsync();
        }

        /// <summary>Mientras corre <paramref name="accion"/>, la base rechaza cualquier evento nuevo.</summary>
        private static async Task SinBitacoraAsync(Func<Task> accion)
        {
            await using var db = new Libreria();
            await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER TR_Falla_Prueba ON AuditoriaSeguridad INSTEAD OF INSERT AS THROW 51000, N'Falla de prueba', 1");
            try { await accion(); }
            finally { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER TR_Falla_Prueba"); }
        }

        private static Task RegistrarSinBitacoraAsync(params string[] detalles) => SinBitacoraAsync(() =>
        {
            foreach (var d in detalles) BitacoraSeguridad.Registrar(BitacoraSeguridad.LoginFallido, d, "ana");
            return Task.CompletedTask;
        });

        private static async Task<List<AuditoriaSeguridad>> EventosAsync()
        {
            await using var db = new Libreria();
            return await db.AuditoriaSeguridad.AsNoTracking().OrderBy(a => a.AUD_ID).ToListAsync();
        }

        private Task<int> GrupoAsync(string nombre = "Vendedores") =>
            Grupos.GuardarAsync(new GrupoEdicionDTO { Nombre = nombre, Descripcion = "Prueba", EstadoId = activo, AccionIds = [permiso] });

        private static async Task<int> UsuarioAsync(int grupo, string nombre = "mlopez") =>
            (await Usuarios.CrearAsync(new UsuarioEdicionDTO
            {
                Usuario = nombre, NombreCompleto = "María López", Email = nombre + Sufijo, Dni = "30111222", GrupoIds = [grupo],
            })).UsuarioId;

        /// <summary>Usuario con clave conocida, dos intentos fallidos y bloqueado, para ver si algo cambia.</summary>
        private async Task<(int Id, int Grupo)> UsuarioConClaveAsync(bool bloqueado = false)
        {
            int grupo = await GrupoAsync(), id = await UsuarioAsync(grupo);
            var hash = HasherClaves.Hashear(Clave);
            DateTime? hasta = bloqueado ? DateTime.Now.AddMinutes(10) : null;
            await using var db = new Libreria();
            await db.Usuarios.Where(u => u.USU_ID == id).ExecuteUpdateAsync(s => s.SetProperty(u => u.USU_Clave, hash)
                .SetProperty(u => u.USU_DebeCambiarClave, false).SetProperty(u => u.USU_BloqueadoHasta, hasta));
            await db.AuditoriaSeguridad.ExecuteDeleteAsync();
            return (id, grupo);
        }

        /// <summary>Todo lo que estas operaciones pueden cambiar, en un texto comparable.</summary>
        private static async Task<string> FotoAsync()
        {
            await using var db = new Libreria();
            var usuarios = await db.Usuarios.AsNoTracking().Include(u => u.USU_Persona).Where(u => u.USU_Mail.EndsWith(Sufijo)).OrderBy(u => u.USU_ID).ToListAsync();
            var medios = await db.MetodosPago.AsNoTracking().OrderBy(m => m.MP_ID).ToListAsync();
            var grupos = await db.Grupos.AsNoTracking().Where(g => g.GRU_Descripcion.StartsWith("Prueba")).OrderBy(g => g.GRU_ID).ToListAsync();
            return string.Join("\n",
                usuarios.Select(u => $"{u.USU_Nombre}|{u.USU_Clave}|{u.USU_DebeCambiarClave}|{u.USU_BloqueadoHasta:O}|{u.EST_USU_ID}|{u.USU_Persona.PER_Nombre}|{u.USU_Version}")
                    .Concat(medios.Select(m => $"{m.MP_Nombre}|{m.MP_PorcentajeAjuste}|{m.MP_Estado}"))
                    .Concat(grupos.Select(g => $"{g.GRU_Nombre}|{g.GRU_Descripcion}"))
                    .Append($"{await db.AuditoriaPermisos.CountAsync()}"));
        }

        private async Task OperarAsync(string operacion, int usuario, int grupo)
        {
            switch (operacion)
            {
                case "MedioAlta":
                    await Medios.GuardarAsync(new MetodoPagoEdicionDTO { Nombre = "Cheque", Tipo = TipoMedioPago.Otro });
                    break;
                case "MedioCambio":
                    await Medios.GuardarAsync(new MetodoPagoEdicionDTO
                        { Id = await Base.MedioAsync("Transferencia"), Nombre = "Transferencia", Tipo = TipoMedioPago.Transferencia, PorcentajeAjuste = 7m });
                    break;
                case "MedioEstado": await Medios.CambiarEstadoAsync(await Base.MedioAsync("Transferencia"), false); break;
                case "UsuarioAlta": await UsuarioAsync(grupo, "nuevo"); break;
                case "UsuarioCambio":
                    var u = (await Usuarios.ObtenerPorIdAsync(usuario))!;
                    u.NombreCompleto = "María Luz López";
                    await Usuarios.EditarAsync(u);
                    break;
                case "UsuarioBaja": await Usuarios.CambiarEstadoAsync(usuario, false); break;
                case "ClaveBlanqueo": await Usuarios.ResetearClaveAsync(usuario); break;
                case "ClavePropia": ControladoraUsuarios.Instancia.CambiarClave(usuario, Clave, "Otra-Segura-1379"); break;
                case "Desbloqueo": await Usuarios.DesbloquearAsync(usuario); break;
                case "GrupoAlta": await GrupoAsync("Encargados"); break;
                case "GrupoCambio":
                    var g = (await Grupos.ObtenerPorIdAsync(grupo))!;
                    g.Descripcion = "Prueba cambiada";
                    await Grupos.GuardarAsync(g);
                    break;
                case "GrupoBaja": await Grupos.EliminarAsync(grupo); break;
                default: throw new ArgumentOutOfRangeException(nameof(operacion));
            }
        }

        [Theory(DisplayName = "Cambio y evento van juntos: sin evento no hay cambio, y al reintentar quedan los dos")]
        [InlineData("MedioAlta", BitacoraSeguridad.MedioPagoCreado)]
        [InlineData("MedioCambio", BitacoraSeguridad.MedioPagoModificado)]
        [InlineData("MedioEstado", BitacoraSeguridad.MedioPagoModificado)]
        [InlineData("UsuarioAlta", BitacoraSeguridad.UsuarioCreado)]
        [InlineData("UsuarioCambio", BitacoraSeguridad.UsuarioModificado)]
        [InlineData("UsuarioBaja", BitacoraSeguridad.UsuarioDadoDeBaja)]
        [InlineData("ClaveBlanqueo", BitacoraSeguridad.ClaveReseteada)]
        [InlineData("ClavePropia", BitacoraSeguridad.ClaveCambiada)]
        [InlineData("Desbloqueo", BitacoraSeguridad.UsuarioDesbloqueado)]
        [InlineData("GrupoAlta", BitacoraSeguridad.GrupoCreado)]
        [InlineData("GrupoCambio", BitacoraSeguridad.GrupoModificado)]
        [InlineData("GrupoBaja", BitacoraSeguridad.GrupoEliminado)]
        public async Task CambioYEventoJuntos(string operacion, string evento)
        {
            var (usuario, grupo) = await UsuarioConClaveAsync(bloqueado: true);
            if (operacion == "GrupoBaja") grupo = await GrupoAsync("Sin usuarios");
            await using (var db = new Libreria()) await db.AuditoriaSeguridad.ExecuteDeleteAsync();
            var antes = await FotoAsync();

            await SinBitacoraAsync(async () =>
            {
                var error = await Assert.ThrowsAsync<PersistenciaException>(() => OperarAsync(operacion, usuario, grupo));
                Assert.Contains("ntentá de nuevo", error.Message);
            });
            Assert.Equal(antes, await FotoAsync());
            Assert.Empty(await EventosAsync());
            Assert.Equal(0, EventosPendientes.Contar());   // el cambio no se hizo: no hay nada que anotar

            await OperarAsync(operacion, usuario, grupo);
            Assert.NotEqual(antes, await FotoAsync());
            var fila = Assert.Single(await EventosAsync());
            Assert.Equal((evento, null), (fila.AUD_Evento, fila.AUD_Codigo));
        }

        [Fact(DisplayName = "Un evento que no se puede guardar espera en la PC y se carga con el siguiente, con su fecha, usuario y equipo")]
        public async Task EsperaYSeCarga()
        {
            var desde = DateTime.Now;
            await RegistrarSinBitacoraAsync("Intento 1 de 5", "Intento 2 de 5");
            var hasta = DateTime.Now;
            Assert.Empty(await EventosAsync());
            Assert.Equal(2, EventosPendientes.Contar());

            await Task.Delay(50);
            BitacoraSeguridad.Registrar(BitacoraSeguridad.LoginOk, null, "ana");

            var filas = await EventosAsync();
            Assert.Equal(3, filas.Count);
            var tarde = filas.Where(f => f.AUD_Codigo != null).ToList();
            Assert.Equal(["Intento 1 de 5", "Intento 2 de 5"], tarde.Select(f => f.AUD_Detalle));
            Assert.All(tarde, f =>
            {
                Assert.InRange(f.AUD_Fecha, desde, hasta);
                Assert.Equal((BitacoraSeguridad.LoginFallido, "ana", Environment.MachineName), (f.AUD_Evento, f.AUD_Usuario, f.AUD_Equipo));
            });
            Assert.Null(filas.Single(f => f.AUD_Evento == BitacoraSeguridad.LoginOk).AUD_Codigo);
            Assert.Equal(0, EventosPendientes.Contar());
            Assert.False(File.Exists(EventosPendientes.Ruta));
        }

        [Fact(DisplayName = "Mientras la base no los acepte, siguen esperando")]
        public async Task SiguenEsperando()
        {
            await RegistrarSinBitacoraAsync("uno", "dos");
            await SinBitacoraAsync(() => { Assert.Equal(2, BitacoraSeguridad.CargarPendientes()); return Task.CompletedTask; });
            Assert.Equal(2, EventosPendientes.Contar());
            Assert.Equal(0, BitacoraSeguridad.CargarPendientes());
            Assert.Equal(2, (await EventosAsync()).Count);
        }

        [Fact(DisplayName = "Si se corta la luz después de cargarlos y antes de vaciar el archivo, no se duplican")]
        public async Task NoSeDuplican()
        {
            await RegistrarSinBitacoraAsync("uno", "dos");
            var archivo = await File.ReadAllBytesAsync(EventosPendientes.Ruta);
            BitacoraSeguridad.CargarPendientes();
            await File.WriteAllBytesAsync(EventosPendientes.Ruta, archivo);

            Assert.Equal(0, BitacoraSeguridad.CargarPendientes());
            Assert.Equal(2, (await EventosAsync()).Count);
        }

        [Fact(DisplayName = "Si la base lo había guardado pero la respuesta no llegó, tampoco se duplica")]
        public async Task GuardadoSinRespuesta()
        {
            BitacoraSeguridad.Registrar(BitacoraSeguridad.LoginOk, "uno", "ana");
            var f = Assert.Single(await EventosAsync());
            Assert.True(EventosPendientes.Agregar(new(Guid.NewGuid(), f.AUD_Fecha, f.AUD_Usuario, f.AUD_Evento, f.AUD_Detalle, f.AUD_Equipo)));

            Assert.Equal(0, BitacoraSeguridad.CargarPendientes());
            Assert.Single(await EventosAsync());
        }

        [Fact(DisplayName = "Una línea cortada se aparta y no frena a las demás")]
        public async Task LineaIlegible()
        {
            await RegistrarSinBitacoraAsync("uno");
            await File.AppendAllTextAsync(EventosPendientes.Ruta, "{\"Codigo\":\"cort");
            await RegistrarSinBitacoraAsync("dos");

            Assert.Equal(0, BitacoraSeguridad.CargarPendientes());
            Assert.Equal(["uno", "dos"], (await EventosAsync()).Select(f => f.AUD_Detalle));
            Assert.Contains("cort", await File.ReadAllTextAsync(EventosPendientes.RutaIlegibles));
        }

        [Fact(DisplayName = "Varios eventos a la vez: no se pisan ni se cargan dos veces")]
        public async Task ALaVez()
        {
            await SinBitacoraAsync(() => Task.WhenAll(Enumerable.Range(1, 20).Select(i =>
                Task.Run(() => BitacoraSeguridad.Registrar(BitacoraSeguridad.LoginFallido, $"n{i}", "ana")))));
            Assert.Equal(20, EventosPendientes.Contar());

            await Task.WhenAll(Enumerable.Range(1, 4).Select(_ => Task.Run(BitacoraSeguridad.CargarPendientes)));
            BitacoraSeguridad.CargarPendientes();
            Assert.Equal(20, (await EventosAsync()).Select(f => f.AUD_Detalle).Distinct().Count());
            Assert.Equal((20, 0), ((await EventosAsync()).Count, EventosPendientes.Contar()));
        }

        [Fact(DisplayName = "Sin bitácora igual se puede entrar, y la clave nunca queda en el archivo")]
        public async Task EntrarSinBitacora()
        {
            await UsuarioConClaveAsync();
            await SinBitacoraAsync(() =>
            {
                Assert.Null(ControladoraUsuarios.Instancia.IniciarSesion("mlopez", "Equivocada-55").Usuario);
                Assert.NotNull(ControladoraUsuarios.Instancia.IniciarSesion("mlopez", Clave).Usuario);
                return Task.CompletedTask;
            });
            var texto = await File.ReadAllTextAsync(EventosPendientes.Ruta);
            Assert.DoesNotContain("Equivocada", texto);
            Assert.DoesNotContain(Clave, texto);

            BitacoraSeguridad.CargarPendientes();
            Assert.Equal([BitacoraSeguridad.LoginFallido, BitacoraSeguridad.LoginOk], (await EventosAsync()).Select(f => f.AUD_Evento));
        }

        [Fact(DisplayName = "El archivo es de la base en uso: lo de una base de prueba no va a la real")]
        public void ArchivoPorBase() => Assert.Contains("_Pruebas", Path.GetFileName(EventosPendientes.Ruta));

        [Fact(DisplayName = "Inicio: carga lo que espera, y avisa sólo a quien puede ver la auditoría")]
        public async Task AvisoEnInicio()
        {
            await RegistrarSinBitacoraAsync("uno", "dos");
            await SinBitacoraAsync(async () =>
            {
                Assert.Equal(2, await AvisosInicioService.Instancia.ContarEventosSinCargarAsync());
                Base.IniciarSesion(PermisosVenta);
                Assert.Equal(0, await AvisosInicioService.Instancia.ContarEventosSinCargarAsync());
            });
            Assert.Equal(2, EventosPendientes.Contar());

            // Un cajero no ve el aviso, pero su entrada a Inicio los carga igual.
            Assert.Equal(0, await AvisosInicioService.Instancia.ContarEventosSinCargarAsync());
            Assert.Equal(2, (await EventosAsync()).Count);
        }

        [Fact(DisplayName = "En Eventos de seguridad se distinguen los cargados después")]
        public async Task Marca()
        {
            await RegistrarSinBitacoraAsync("tarde");
            BitacoraSeguridad.Registrar(BitacoraSeguridad.LoginOk, "a tiempo", "ana");
            var filas = await AuditoriaService.Instancia.ObtenerEventosAsync(new FiltroAuditoria { Desde = DateTime.Today.AddDays(-1), Hasta = DateTime.Today });
            Assert.Equal("Cargado después", filas.Single(f => f.Detalle == "tarde").Carga);
            Assert.Equal("", filas.Single(f => f.Detalle == "a tiempo").Carga);
        }

        [Fact(DisplayName = "El ajuste de stock queda a nombre del usuario de la sesión")]
        public async Task AjusteConUsuarioDeSesion()
        {
            int libro = await Base.CrearLibroAsync(100m, 5);
            foreach (var tipo in Enum.GetValues<TipoAjusteStock>())
            {
                var r = await InventarioService.Instancia.AjustarStockAsync(new() { LibroId = libro, Tipo = tipo, Cantidad = 1, Motivo = "Prueba" });
                Assert.True(r.Exito, r.Mensaje);
            }
            await using var db = new Libreria();
            Assert.Equal([BaseDePruebas.NombreUsuario], await db.MovimientosStock.Where(m => m.LIB_ID == libro).Select(m => m.MOV_Usuario).Distinct().ToListAsync());
        }
    }
}
