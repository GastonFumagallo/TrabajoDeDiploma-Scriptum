using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Servicios;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Lo que se cambia o se borra directamente en la base, sin pasar por el programa, queda a la vista al verificar.</summary>
    public class IntegridadAuditoriaTests(BaseDePruebas b) : PruebaConBase(b)
    {
        private int libro;

        public override async Task InitializeAsync()
        {
            await base.InitializeAsync();
            File.Delete(EventosPendientes.Ruta);
            await using var db = new Libreria();
            await db.AuditoriaSesiones.ExecuteDeleteAsync();
            libro = await Base.CrearLibroAsync(1000m, 5);
            Base.IniciarSesion(AuditoriaService.PermisoVer);
        }

        public override async Task DisposeAsync()
        {
            File.Delete(IntegridadAuditoria.RutaMarca);
            await using (var db = new Libreria()) await db.AuditoriaSesiones.ExecuteDeleteAsync();
            await base.DisposeAsync();
        }

        private static async Task SqlAsync(string sql)
        {
            await using var db = new Libreria();
            await db.Database.ExecuteSqlRawAsync(sql);
        }

        private static async Task<List<SelloAuditoria>> SellosAsync()
        {
            await using var db = new Libreria();
            return await db.SellosAuditoria.AsNoTracking().OrderBy(s => s.SEL_ID).ToListAsync();
        }

        private static MovimientoStock Movimiento(int libro, string motivo = "Rotura") => new()
        {
            LIB_ID = libro, MOV_Fecha = DateTime.Now, MOV_Tipo = TipoMovimientoStock.AjusteEgreso, MOV_Cantidad = -1, MOV_StockAnterior = 5,
            MOV_StockResultante = 4, MOV_Motivo = motivo, MOV_Usuario = "ana",
        };

        /// <summary>Un registro de cada clase, con todos sus campos.</summary>
        private async Task CargarAsync()
        {
            await using var db = new Libreria();
            var cliente = await db.Clientes.FirstAsync();
            var usuario = await db.Usuarios.Where(u => u.USU_Nombre == BaseDePruebas.NombreUsuario).Select(u => u.USU_ID).SingleAsync();
            db.AuditoriaLibros.Add(new AuditoriaLibro { LIB_ID = libro, AUL_Usuario = "ana", AUL_Operacion = "Modificación", AUL_Campo = "Precio de venta", AUL_ValorAnterior = "$ 900,00", AUL_ValorNuevo = "$ 1.000,00", AUL_Lote = Guid.NewGuid() });
            db.AuditoriaFichas.Add(new AuditoriaFicha { CLI_ID = cliente.CLI_ID, AUF_Usuario = "ana", AUF_Operacion = "Modificación", AUF_Campo = "Teléfono", AUF_ValorNuevo = "341", AUF_Lote = Guid.NewGuid() });
            db.AuditoriaPermisos.Add(new AuditoriaPermiso { AUP_Tipo = TipoAcceso.Grupo, AUP_RegistroId = 7, AUP_Nombre = "Vendedores", AUP_Usuario = "ana", AUP_Operacion = OperacionAuditoriaPermiso.PermisoAgregado, AUP_Campo = "Permiso", AUP_ValorNuevo = "AnularVenta", AUP_Lote = Guid.NewGuid() });
            db.AuditoriaSeguridad.Add(BitacoraSeguridad.Crear(BitacoraSeguridad.LoginFallido, "Intento 1 de 5", "ana"));
            db.MovimientosStock.Add(Movimiento(libro));
            db.AuditoriaSesiones.Add(new AuditoriaSesion { AS_USU_ID = usuario, AS_FechaHoraLogin = DateTime.Now.AddHours(-1), AS_FechaHoraLogout = DateTime.Now, AS_TipoLogout = "Normal", AS_TiempoSesion = 3600 });
            await db.SaveChangesAsync();
        }

        [Fact(DisplayName = "Cada registro se sella una sola vez, y sin cambios no hay problemas")]
        public async Task SinCambios()
        {
            await CargarAsync();
            Assert.Equal(6, await IntegridadAuditoria.SellarAsync());
            Assert.Equal(0, await IntegridadAuditoria.SellarAsync());
            Assert.Equal(Enumerable.Range(1, 6), (await SellosAsync()).Select(s => s.SEL_ID));

            var r = await IntegridadAuditoria.VerificarAsync();
            Assert.Empty(r.Problemas);
            Assert.Equal(6, r.Revisados);
            Assert.NotNull(r.ProtegidoDesde);
            Assert.Null(r.Restauracion);

            // La verificación también se registra y queda protegida.
            await using var db = new Libreria();
            var evento = await db.AuditoriaSeguridad.SingleAsync(e => e.AUD_Evento == "AUDITORIA_VERIFICADA");
            Assert.Equal((BaseDePruebas.NombreUsuario, "6 registros · sin problemas"), (evento.AUD_Usuario, evento.AUD_Detalle));
            Assert.Equal(7, (await IntegridadAuditoria.VerificarAsync()).Revisados);
        }

        [Theory(DisplayName = "Se detecta un cambio en cualquier clase de registro")]
        [InlineData("AuditoriaLibros", "AUL_ValorNuevo = N'$ 950,00'", "Cambios de libros")]
        [InlineData("AuditoriaLibros", "AUL_Usuario = N'Ana'", "Cambios de libros")]
        [InlineData("AuditoriaFichas", "AUF_ValorAnterior = N''", "Cambios de clientes y proveedores")]
        [InlineData("AuditoriaPermisos", "AUP_Usuario = N'otro'", "Cambios de usuarios y permisos")]
        [InlineData("AuditoriaSeguridad", "AUD_Fecha = DATEADD(second, 1, AUD_Fecha)", "Eventos de seguridad")]
        [InlineData("MovimientosStock", "MOV_Cantidad = -2", "Movimientos de stock")]
        [InlineData("AuditoriaSesiones", "AS_TipoLogout = N'Inactividad'", "Sesiones")]
        [InlineData("AuditoriaSesiones", "AS_SesionActiva = 1", "Sesiones")]
        public async Task Modificado(string tabla, string cambio, string registro)
        {
            await CargarAsync();
            await IntegridadAuditoria.SellarAsync();
            await SqlAsync($"UPDATE {tabla} SET {cambio}");

            var p = Assert.Single((await IntegridadAuditoria.VerificarAsync()).Problemas);
            Assert.Equal((registro, "Modificado después de sellarse"), (p.Registro, p.Problema));
            Assert.NotNull(p.Numero);
            // No se "arregla" solo: se sigue informando.
            Assert.Single((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "Un registro borrado se informa con su número")]
        public async Task Borrado()
        {
            await CargarAsync();
            await IntegridadAuditoria.SellarAsync();
            int id;
            await using (var db = new Libreria()) id = await db.MovimientosStock.Select(m => m.MOV_ID).SingleAsync();
            await SqlAsync("DELETE MovimientosStock");

            var r = await IntegridadAuditoria.VerificarAsync();
            var p = Assert.Single(r.Problemas);
            Assert.Equal(("Movimientos de stock", id, "Borrado"), (p.Registro, p.Numero, p.Problema));
            await using var db2 = new Libreria();
            Assert.Contains($"1 problema: Movimientos de stock n.º {id}: borrado",
                (await db2.AuditoriaSeguridad.SingleAsync(e => e.AUD_Evento == "AUDITORIA_VERIFICADA")).AUD_Detalle);
        }

        [Fact(DisplayName = "Borrar el registro junto con su sello deja un salto en la numeración")]
        public async Task SelloBorrado()
        {
            await CargarAsync();
            await IntegridadAuditoria.SellarAsync();
            await SqlAsync("DELETE MovimientosStock; DELETE SellosAuditoria WHERE SEL_Tabla = 'MovimientosStock'");
            var p = Assert.Single((await IntegridadAuditoria.VerificarAsync()).Problemas);
            Assert.Equal(("Sellos", "Falta un sello"), (p.Registro, p.Problema));
        }

        [Fact(DisplayName = "Rehacer la huella de un sello corta la cadena")]
        public async Task SelloAlterado()
        {
            await CargarAsync();
            await IntegridadAuditoria.SellarAsync();
            await SqlAsync("UPDATE SellosAuditoria SET SEL_Huella = 0x01 WHERE SEL_ID = 3");
            Assert.Contains((await IntegridadAuditoria.VerificarAsync()).Problemas, p => p is { Registro: "Sellos", Numero: 3, Problema: "Sello alterado" });
        }

        [Fact(DisplayName = "Borrar lo último, con sus sellos, se nota por la marca de esta PC, aunque después se siga sellando")]
        public async Task ColaBorrada()
        {
            await CargarAsync();
            await IntegridadAuditoria.SellarAsync();
            await SqlAsync("DELETE AuditoriaSeguridad; DELETE SellosAuditoria");
            await IntegridadAuditoria.SellarAsync();
            await IntegridadAuditoria.SellarAsync();

            var p = Assert.Single((await IntegridadAuditoria.VerificarAsync()).Problemas);
            Assert.Equal(("Sellos", 6), (p.Registro, p.Numero));
            Assert.StartsWith("Falta o cambió el último sello", p.Problema);
            Assert.Single((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "Después de restaurar un resguardo desde el programa no hay falsa alarma, y se aclara")]
        public async Task Restaurada()
        {
            await CargarAsync();
            await IntegridadAuditoria.SellarAsync();
            // La base vuelve a un estado anterior y el programa deja constancia.
            await SqlAsync("DELETE AuditoriaSeguridad WHERE AUD_ID = (SELECT SEL_RegistroId FROM SellosAuditoria WHERE SEL_ID = 4 AND SEL_Tabla = 'AuditoriaSeguridad'); " +
                           "DELETE AuditoriaSesiones; DELETE MovimientosStock; DELETE SellosAuditoria WHERE SEL_ID >= 4");
            BitacoraSeguridad.Registrar(BitacoraSeguridad.BaseRestaurada, "Desde x.bak");

            var r = await IntegridadAuditoria.VerificarAsync();
            Assert.Empty(r.Problemas);
            Assert.Contains(BaseDePruebas.NombreUsuario, r.Restauracion);

            // La marca volvió a avanzar: un borrado posterior se detecta.
            await SqlAsync("DELETE SellosAuditoria");
            await IntegridadAuditoria.SellarAsync();
            Assert.Single((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "Una marca ilegible en la PC no impide sellar ni verificar")]
        public async Task MarcaIlegible()
        {
            await CargarAsync();
            Directory.CreateDirectory(Path.GetDirectoryName(IntegridadAuditoria.RutaMarca)!);
            File.WriteAllText(IntegridadAuditoria.RutaMarca, "{ cortado");
            Assert.Equal(6, await IntegridadAuditoria.SellarAsync());
            Assert.Empty((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "Varias PC sellando a la vez no duplican ni saltean sellos")]
        public async Task Simultaneos()
        {
            await using (var db = new Libreria())
            {
                db.MovimientosStock.AddRange(Enumerable.Range(0, 300).Select(i => Movimiento(libro, $"n {i}")));
                await db.SaveChangesAsync();
            }
            var sellados = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => Task.Run(() => IntegridadAuditoria.SellarAsync())));
            await IntegridadAuditoria.SellarAsync();
            Assert.Equal(300, sellados.Sum());
            Assert.Equal(Enumerable.Range(1, 300), (await SellosAsync()).Select(s => s.SEL_ID));
            Assert.Empty((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "Una operación a medio guardar no frena el sellado: se sella cuando termina")]
        public async Task OperacionEnCurso()
        {
            await using var lenta = new Libreria();
            await using var tx = await lenta.Database.BeginTransactionAsync();
            lenta.MovimientosStock.Add(Movimiento(libro, "lenta"));
            await lenta.SaveChangesAsync();
            await using (var otra = new Libreria())
            {
                otra.MovimientosStock.Add(Movimiento(libro, "rápida"));
                await otra.SaveChangesAsync();
            }

            Assert.Equal(1, await IntegridadAuditoria.SellarAsync().WaitAsync(TimeSpan.FromSeconds(10)));
            await tx.CommitAsync();
            Assert.Equal(1, await IntegridadAuditoria.SellarAsync());
            Assert.Empty((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "Una sesión abierta no se sella hasta que se cierra, y una cerrada no se vuelve a escribir")]
        public async Task Sesiones()
        {
            var sesiones = ControladoraSesiones.Instancia;
            int primera = sesiones.RegistrarLogin(Sesion.Instancia.Usuario!);
            Assert.Equal(0, await IntegridadAuditoria.SellarAsync());

            // El mismo usuario entra en otra PC: ésta queda cerrada en forma forzada.
            await SqlAsync($"UPDATE AuditoriaSesiones SET AS_SesionActiva = 0, AS_TipoLogout = N'Cierre forzado' WHERE AS_ID = {primera}");
            Assert.Equal(1, await IntegridadAuditoria.SellarAsync());
            sesiones.RegistrarLogout();

            await using var db = new Libreria();
            var s = await db.AuditoriaSesiones.SingleAsync();
            Assert.Equal(("Cierre forzado", (DateTime?)null), (s.AS_TipoLogout, s.AS_FechaHoraLogout));
            Assert.Empty((await IntegridadAuditoria.VerificarAsync()).Problemas);
        }

        [Fact(DisplayName = "El cierre normal y el forzado siguen guardando sus datos")]
        public async Task CierresDeSesion()
        {
            var sesiones = ControladoraSesiones.Instancia;
            int primera = sesiones.RegistrarLogin(Sesion.Instancia.Usuario!);
            int segunda = sesiones.RegistrarLogin(Sesion.Instancia.Usuario!);
            sesiones.RegistrarLogout("Inactividad");

            await using var db = new Libreria();
            var a = await db.AuditoriaSesiones.SingleAsync(s => s.AS_ID == primera);
            var z = await db.AuditoriaSesiones.SingleAsync(s => s.AS_ID == segunda);
            Assert.Equal((false, "Cierre forzado", (DateTime?)null, (int?)null), (a.AS_SesionActiva, a.AS_TipoLogout, a.AS_FechaHoraLogout, a.AS_TiempoSesion));
            Assert.Equal((false, "Inactividad"), (z.AS_SesionActiva, z.AS_TipoLogout));
            Assert.NotNull(z.AS_FechaHoraLogout);
            Assert.InRange(z.AS_TiempoSesion!.Value, 0, 60);
        }

        [Fact(DisplayName = "Verificar exige el permiso de ver la auditoría")]
        public async Task Permiso()
        {
            Base.IniciarSesion();
            await Assert.ThrowsAsync<AccesoDenegadoException>(() => IntegridadAuditoria.VerificarAsync());
        }
    }
}
