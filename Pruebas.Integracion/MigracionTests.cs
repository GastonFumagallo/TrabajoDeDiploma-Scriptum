using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Modelo;
using Modelo.Contexto;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Actualiza una base con datos previos, en una base propia que se crea y se borra en la prueba.</summary>
    [Collection("Base")]
    public class MigracionTests
    {
        private const string MigracionAnterior = "20261119180000_CompletarPermisos";

        private static async Task<Libreria> BaseVaciaAsync()
        {
            var cadena = new SqlConnectionStringBuilder(ConfigurationHelper.GetConnectionString("DefaultConnection"))
            {
                InitialCatalog = "Libreria_Migracion_Pruebas",
            }.ConnectionString;
            BaseDePruebas.ExigirBaseDePruebas(cadena);

            var db = new Libreria();
            db.Database.SetConnectionString(cadena);
            await db.Database.EnsureDeletedAsync();
            return db;
        }

        [Fact(DisplayName = "El permiso de movimientos de caja lo recibe quien ya podía cerrar la caja")]
        public async Task DaElPermisoAQuienCierraLaCaja()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync("20261221142223_VentasControlYMediosPago");
                await db.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Mostrador', N'Depósito');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Mostrador', N'', @estado), (N'Depósito', N'', @estado);
                    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
                    WHERE a.ACC_Nombre = N'CerrarCaja' AND g.GRU_Nombre = N'Mostrador';");

                await migrador.MigrateAsync();

                var grupos = await db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == "RegistrarMovimientoCaja"))
                    .Select(g => g.GRU_Nombre).OrderBy(n => n).ToListAsync();
                Assert.Equal(new[] { "Administrador", "Mostrador" }, grupos);
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Devoluciones: el permiso lo recibe quien ya anulaba ventas, y las cajas y ventas anteriores no cambian")]
        public async Task Devoluciones_PermisoYDatosAnteriores()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync("20261221210345_MovimientosDeCaja");
                await db.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Mostrador', N'Depósito');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Mostrador', N'', @estado), (N'Depósito', N'', @estado);
                    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
                    WHERE a.ACC_Nombre = N'AnularVenta' AND g.GRU_Nombre = N'Mostrador';");

                db.Personas.Add(new Modelo.Seguridad.Persona { PER_Nombre = "x", PER_Mail = "", PER_Telefono = "" });
                await db.SaveChangesAsync();
                await db.Database.ExecuteSqlRawAsync(@"
                    DECLARE @persona int = (SELECT MAX(PER_ID) FROM Personas);
                    INSERT INTO Clientes (PER_ID, CLI_Activo, CLI_ConsumidorFinal) VALUES (@persona, 1, 0);
                    DECLARE @cliente int = SCOPE_IDENTITY();
                    INSERT INTO MetodosPago (MP_Nombre, MP_Estado, MP_Tipo, MP_PorcentajeAjuste) VALUES (N'Efectivo', 1, 1, 0);
                    DECLARE @medio int = SCOPE_IDENTITY();
                    DECLARE @usuario int = (SELECT TOP 1 USU_ID FROM Usuarios);
                    IF @usuario IS NULL
                    BEGIN
                        INSERT INTO Usuarios (USU_Nombre, USU_Clave, USU_Mail, PER_ID) VALUES (N'x', N'x', N'x@x', @persona);
                        SET @usuario = SCOPE_IDENTITY();
                    END
                    INSERT INTO Cajas (CAJ_Estado, CAJ_FechaApertura, CAJ_UsuarioAperturaId, CAJ_MontoInicial, CAJ_FechaCierre,
                                       CAJ_UsuarioCierreId, CAJ_EfectivoEsperado, CAJ_EfectivoContado, CAJ_Diferencia)
                    VALUES (1, '20261201', @usuario, 100, '20261202', @usuario, 1100, 1100, 0);
                    INSERT INTO Ventas (VEN_Fecha, CLI_ID, MP_ID, CAJ_ID, VEN_Subtotal, VEN_PorcentajeDescuento, VEN_Descuento,
                                        VEN_AjusteMedioPago, VEN_IVA, VEN_Total, VEN_Anulada)
                    VALUES ('20261201', @cliente, @medio, SCOPE_IDENTITY(), 1000, 0, 0, 0, 0, 1000, 0);");

                await migrador.MigrateAsync();

                var grupos = await db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == "RegistrarDevolucion"))
                    .Select(g => g.GRU_Nombre).OrderBy(n => n).ToListAsync();
                Assert.Equal(new[] { "Administrador", "Mostrador" }, grupos);

                var caja = await db.Cajas.AsNoTracking().SingleAsync();
                Assert.Equal((1_100m, 1_100m, (decimal?)null), (caja.CAJ_EfectivoEsperado, caja.CAJ_EfectivoContado, caja.CAJ_DevolucionesEfectivo));
                var venta = await db.Ventas.AsNoTracking().SingleAsync();
                Assert.Equal((1_000m, 1_000m, false), (venta.VEN_Subtotal, venta.VEN_Total, venta.VEN_Anulada));
                Assert.False(await db.Devoluciones.AnyAsync());
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Pagos combinados: cada pago toma el ajuste de su venta, y no se puede volver atrás si hay alguno")]
        public async Task PagosCombinados_AjusteYVueltaAtras()
        {
            const string anterior = "20261221221212_DevolucionesParciales";
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Clientes (PER_ID, CLI_Activo, CLI_ConsumidorFinal) VALUES (SCOPE_IDENTITY(), 1, 0);
                    DECLARE @cliente int = SCOPE_IDENTITY();
                    INSERT INTO MetodosPago (MP_Nombre, MP_Estado, MP_Tipo, MP_PorcentajeAjuste) VALUES (N'Crédito', 1, 3, 10);
                    DECLARE @medio int = SCOPE_IDENTITY();
                    INSERT INTO Ventas (VEN_Fecha, CLI_ID, MP_ID, VEN_Subtotal, VEN_PorcentajeDescuento, VEN_Descuento,
                                        VEN_AjusteMedioPago, VEN_IVA, VEN_Total, VEN_Anulada)
                    VALUES ('20261201', @cliente, @medio, 10000, 0, 0, 1000, 0, 11000, 0);
                    INSERT INTO PagosVenta (VEN_ID, MP_ID, PAG_Monto, PAG_Recibido, PAG_Vuelto, PAG_Fecha)
                    VALUES (SCOPE_IDENTITY(), @medio, 11000, 11000, 0, '20261201');");

                await migrador.MigrateAsync();
                await VerificarAsync();
                await migrador.MigrateAsync(anterior);   // sin ventas combinadas se puede volver
                await migrador.MigrateAsync();
                await VerificarAsync();

                await db.Ventas.ExecuteUpdateAsync(s => s.SetProperty(v => v.MP_ID, (int?)null));
                var error = await Assert.ThrowsAsync<SqlException>(() => migrador.MigrateAsync(anterior));
                Assert.Contains("pagos combinados", error.Message);
                Assert.Equal(1_000m, (await db.PagosVenta.AsNoTracking().SingleAsync()).PAG_Ajuste);

                async Task VerificarAsync()
                {
                    var pago = await db.PagosVenta.AsNoTracking().Include(p => p.PAG_Venta).SingleAsync();
                    Assert.Equal((11_000m, 1_000m, 11_000m, pago.MP_ID),
                        (pago.PAG_Monto, pago.PAG_Ajuste, pago.PAG_Venta.VEN_Total, pago.PAG_Venta.MP_ID));
                }
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Cuenta corriente: agrega el medio desactivado y los permisos, no toca lo cargado y no se vuelve atrás con datos")]
        public async Task CuentaCorriente_MedioPermisosYVueltaAtras()
        {
            const string anterior = "20261222013300_PagosCombinados";
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Mostrador', N'Encargados', N'Depósito');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Mostrador', N'', @estado), (N'Encargados', N'', @estado), (N'Depósito', N'', @estado);
                    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RealizarVenta')   -- viene de la carga inicial
                        INSERT INTO Acciones (ACC_Nombre, FORM_ID) SELECT N'RealizarVenta', FORM_ID FROM Acciones WHERE ACC_Nombre = N'CerrarCaja';
                    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
                    WHERE (a.ACC_Nombre = N'RealizarVenta' AND g.GRU_Nombre = N'Mostrador')
                       OR (a.ACC_Nombre = N'RegistrarMovimientoCaja' AND g.GRU_Nombre = N'Encargados');
                    INSERT INTO MetodosPago (MP_Nombre, MP_Estado, MP_Tipo, MP_PorcentajeAjuste) VALUES (N' cuenta corriente', 1, 0, 3);
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Clientes (PER_ID, CLI_Activo, CLI_ConsumidorFinal, CLI_LimiteCredito) VALUES (SCOPE_IDENTITY(), 1, 0, 5000);");

                await migrador.MigrateAsync();
                await migrador.MigrateAsync(anterior);   // sin ventas fiadas ni cobros se puede volver
                Assert.Equal(1, await db.MetodosPago.CountAsync());
                await migrador.MigrateAsync();

                var medios = await db.MetodosPago.AsNoTracking().OrderBy(m => m.MP_ID)
                    .Select(m => new { m.MP_Nombre, m.MP_Tipo, m.MP_Estado, m.MP_PorcentajeAjuste }).ToListAsync();
                Assert.Equal(new[]
                {
                    new { MP_Nombre = " cuenta corriente", MP_Tipo = TipoMedioPago.Otro, MP_Estado = true, MP_PorcentajeAjuste = 3m },
                    new { MP_Nombre = "Cuenta corriente (fiado)", MP_Tipo = TipoMedioPago.CuentaCorriente, MP_Estado = false, MP_PorcentajeAjuste = 0m },
                }, medios);
                Assert.Equal(5_000m, (await db.Clientes.AsNoTracking().SingleAsync()).CLI_LimiteCredito);

                foreach (var (permiso, grupo) in new[] { ("VenderCuentaCorriente", "Mostrador"), ("CobrarCuentaCorriente", "Encargados") })
                    Assert.Equal(new[] { "Administrador", grupo }, await db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == permiso))
                        .Select(g => g.GRU_Nombre).OrderBy(n => n).ToListAsync());

                await db.Database.ExecuteSqlRawAsync(@"
                    DECLARE @medio int = (SELECT MP_ID FROM MetodosPago WHERE MP_Tipo = 5);
                    INSERT INTO Ventas (VEN_Fecha, CLI_ID, MP_ID, VEN_Subtotal, VEN_PorcentajeDescuento, VEN_Descuento,
                                        VEN_AjusteMedioPago, VEN_IVA, VEN_Total, VEN_Anulada)
                    SELECT '20261201', CLI_ID, @medio, 1000, 0, 0, 0, 0, 1000, 0 FROM Clientes;
                    INSERT INTO PagosVenta (VEN_ID, MP_ID, PAG_Monto, PAG_Ajuste, PAG_Recibido, PAG_Vuelto, PAG_Fecha)
                    VALUES (SCOPE_IDENTITY(), @medio, 1000, 0, 1000, 0, '20261201');");
                Assert.Contains("cuenta corriente", (await Assert.ThrowsAsync<SqlException>(() => migrador.MigrateAsync(anterior))).Message);
                Assert.Equal(1, await db.PagosVenta.CountAsync());
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Theory(DisplayName = "Órdenes: los permisos se crean si faltan, sólo para Administrador, y si existían se conservan")]
        [InlineData(false)]
        [InlineData(true)]
        public async Task OrdenesControles_Permisos(bool existian)
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync("20261222141642_CuentaCorriente");
                await db.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Mostrador');
                    DELETE FROM Acciones WHERE ACC_Nombre IN (N'GenerarOrdenReposicion', N'RegistrarRecepcionOrden', N'CancelarOrden');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Mostrador', N'', @estado);");
                if (existian)
                    await db.Database.ExecuteSqlRawAsync(@"
                        INSERT INTO Acciones (ACC_Nombre, FORM_ID)
                        SELECT n.Nombre, (SELECT FORM_ID FROM Acciones WHERE ACC_Nombre = N'AjustarStock')
                        FROM (VALUES (N'GenerarOrdenReposicion'), (N'RegistrarRecepcionOrden'), (N'CancelarOrden')) n(Nombre);
                        INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                        SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
                        WHERE a.ACC_Nombre IN (N'GenerarOrdenReposicion', N'RegistrarRecepcionOrden', N'CancelarOrden') AND g.GRU_Nombre = N'Mostrador';");

                await migrador.MigrateAsync();

                foreach (var permiso in BaseDePruebas.PermisosOrden)
                {
                    var accion = await db.Acciones.AsNoTracking().SingleAsync(a => a.ACC_Nombre == permiso);
                    Assert.Equal(await db.Acciones.Where(a => a.ACC_Nombre == "AjustarStock").Select(a => a.FORM_ID).SingleAsync(), accion.FORM_ID);
                    Assert.Equal(existian ? new[] { "Administrador", "Mostrador" } : new[] { "Administrador" },
                        await db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == permiso)).Select(g => g.GRU_Nombre).OrderBy(n => n).ToListAsync());
                }
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Historial de envíos: conserva las fechas ya guardadas, sin inventar quién ni a dónde, y se puede volver atrás")]
        public async Task HistorialEnvios_ConservaLasFechas()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                string anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_FechaPrometida"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'x@x.local', N'', 0);
                    INSERT INTO Proveedores (PER_ID, PROV_Empresa, PROV_Activo, PROV_Version) VALUES (SCOPE_IDENTITY(), N'Sur', 1, 0);
                    DECLARE @prov int = SCOPE_IDENTITY();
                    INSERT INTO OrdenesReposicion (OR_PROV_ID, OR_Fecha, OR_Estado, OR_Version, OR_Usuario, OR_FechaEnvioCorreo)
                    VALUES (@prov, '20261201', N'SOLICITADA', 0, N'ana', '20261202 10:15'), (@prov, '20261203', N'SOLICITADA', 0, N'ana', NULL);");

                await migrador.MigrateAsync();
                int conEnvio = await db.OrdenesReposicion.Where(o => o.OR_Fecha == new DateTime(2026, 12, 1)).Select(o => o.OR_ID).SingleAsync();
                async Task VerificarAsync()
                {
                    var e = await db.EnviosOrden.AsNoTracking().SingleAsync();
                    Assert.Equal((conEnvio, new DateTime(2026, 12, 2, 10, 15, 0), TipoEnvioOrden.Pedido, null, null, null),
                        (e.OR_ID, e.ENV_Fecha, e.ENV_Tipo, e.ENV_Usuario, e.ENV_Email, e.ENV_Nota));
                }
                await VerificarAsync();
                await Assert.ThrowsAsync<SqlException>(() => db.EnviosOrden.ExecuteUpdateAsync(s => s.SetProperty(e => e.ENV_Tipo, "OTRO")));

                // Al volver atrás queda la fecha del último pedido; un reclamo no cuenta como envío del pedido.
                db.EnviosOrden.Add(new EnvioOrden { OR_ID = conEnvio, ENV_Fecha = new DateTime(2026, 12, 9), ENV_Tipo = TipoEnvioOrden.Reclamo });
                await db.SaveChangesAsync();
                await migrador.MigrateAsync(anterior);
                await migrador.MigrateAsync();
                await VerificarAsync();
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Fecha prometida: las órdenes existentes quedan sin fecha y el plazo va de 1 a 365 días")]
        public async Task FechaPrometida_NoInventaFechas()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                string anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_AnularRecepciones"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Proveedores (PER_ID, PROV_Empresa, PROV_Activo, PROV_Version) VALUES (SCOPE_IDENTITY(), N'Sur', 1, 0);
                    INSERT INTO OrdenesReposicion (OR_PROV_ID, OR_Fecha, OR_FechaSolicitud, OR_Estado, OR_Version)
                    VALUES (SCOPE_IDENTITY(), '20261201', '20261201', N'SOLICITADA', 0);");

                await migrador.MigrateAsync();
                await migrador.MigrateAsync(anterior);
                await migrador.MigrateAsync();

                var o = await db.OrdenesReposicion.AsNoTracking().SingleAsync();
                Assert.Equal((null, null, null, null), (o.OR_FechaPrometida, o.OR_FechaPrometidaOriginal, o.OR_MotivoCambioFecha, o.OR_UsuarioCambioFecha));
                Assert.Null(await db.Proveedores.Select(p => p.PROV_PlazoEntregaDias).SingleAsync());
                foreach (int plazo in new[] { 1, 365 })
                    await db.Proveedores.ExecuteUpdateAsync(p => p.SetProperty(x => x.PROV_PlazoEntregaDias, plazo));
                foreach (int plazo in new[] { 0, 366 })
                    await Assert.ThrowsAsync<SqlException>(() => db.Proveedores.ExecuteUpdateAsync(p => p.SetProperty(x => x.PROV_PlazoEntregaDias, plazo)));
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Anular recepciones: el permiso es sólo de Administrador, y al volver atrás no reaparecen las anuladas")]
        public async Task AnularRecepciones_PermisoYVuelta()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                string anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_OrdenesEntregasParciales"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Mostrador');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Mostrador', N'', @estado);
                    INSERT INTO Generos (GEN_Nombre, GEN_Descripcion) VALUES (N'Novela', N'');
                    DECLARE @genero int = SCOPE_IDENTITY();
                    INSERT INTO Libros (LIB_Titulo, LIB_Autor, LIB_Descripcion, LIB_Editorial, LIB_Stock, LIB_AñoPublicacion, GEN_ID, LIB_PrecioVenta,
                                        LIB_StockMinimo, LIB_PuntoReposicion, LIB_StockOptimo, LIB_PrecioCosto, LIB_Activo, LIB_Version)
                    VALUES (N'Rayuela', N'', N'', N'', 6, 1963, @genero, 200, 2, 5, 10, 100, 1, 0);
                    DECLARE @libro int = SCOPE_IDENTITY();
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Proveedores (PER_ID, PROV_Empresa, PROV_Activo, PROV_Version) VALUES (SCOPE_IDENTITY(), N'Sur', 1, 0);
                    INSERT INTO OrdenesReposicion (OR_PROV_ID, OR_Fecha, OR_Estado, OR_Version)
                    VALUES (SCOPE_IDENTITY(), '20261201', N'RECIBIDA_PARCIAL', 0);
                    INSERT INTO DetallesOrdenReposicion (OR_ID, LIB_ID, DOR_CantidadPedida, DOR_CostoUnitario) VALUES (SCOPE_IDENTITY(), @libro, 10, 100);
                    DECLARE @item int = SCOPE_IDENTITY(), @orden int = (SELECT OR_ID FROM OrdenesReposicion);
                    INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha) VALUES (@orden, '20261202');
                    INSERT INTO DetallesRecepcion (REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo) VALUES (SCOPE_IDENTITY(), @item, 6, 100);
                    INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha) VALUES (@orden, '20261203');
                    INSERT INTO DetallesRecepcion (REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo) VALUES (SCOPE_IDENTITY(), @item, 4, 100);");

                await migrador.MigrateAsync();
                Assert.Equal(new[] { false, false }, await db.RecepcionesOrden.Select(r => r.REC_Anulada).ToListAsync());
                var accion = await db.Acciones.AsNoTracking().SingleAsync(a => a.ACC_Nombre == "AnularRecepcionOrden");
                Assert.Equal(await db.Acciones.Where(a => a.ACC_Nombre == "AjustarStock").Select(a => a.FORM_ID).SingleAsync(), accion.FORM_ID);
                Assert.Equal(new[] { "Administrador" },
                    await db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_ID == accion.ACC_ID)).Select(g => g.GRU_Nombre).ToListAsync());

                await db.Database.ExecuteSqlRawAsync("UPDATE RecepcionesOrden SET REC_Anulada = 1 WHERE REC_Fecha = '20261203'");
                await migrador.MigrateAsync(anterior);
                Assert.Equal(new[] { 6 }, await db.DetallesRecepcion.Select(d => d.DRE_Cantidad).ToListAsync());

                // Al aplicarla otra vez, el permiso no se repite.
                await migrador.MigrateAsync();
                Assert.False(await db.RecepcionesOrden.Select(r => r.REC_Anulada).SingleAsync());
                Assert.Equal(1, await db.Acciones.CountAsync(a => a.ACC_Nombre == "AnularRecepcionOrden"));
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Devoluciones a proveedores: el permiso va a los grupos que registran entregas, una sola vez, y se puede volver")]
        public async Task DevolucionesProveedor_Permiso()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                string anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_ProveedorHabitual"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Deposito', N'Mostrador');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID) VALUES (N'Deposito', N'', @estado), (N'Mostrador', N'', @estado);
                    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g WHERE a.ACC_Nombre = N'RegistrarRecepcionOrden' AND g.GRU_Nombre = N'Deposito';");

                await migrador.MigrateAsync();
                Task<List<string>> GruposAsync(string accion) => db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == accion))
                    .Select(g => g.GRU_Nombre).OrderBy(n => n).ToListAsync();
                var esperados = await GruposAsync("RegistrarRecepcionOrden");
                Assert.Contains("Deposito", esperados);
                Assert.DoesNotContain("Mostrador", esperados);
                Assert.Equal(esperados, await GruposAsync("DevolverProveedor"));

                await migrador.MigrateAsync(anterior);
                await migrador.MigrateAsync();
                Assert.Equal(1, await db.Acciones.CountAsync(a => a.ACC_Nombre == "DevolverProveedor"));
                Assert.Equal(esperados, await GruposAsync("DevolverProveedor"));
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Facturas de proveedores: permiso a los grupos que registran entregas, lo ya recibido no se reclama, y no se vuelve atrás con facturas")]
        public async Task FacturasProveedor_Migracion()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                string anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_DevolucionesProveedor"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID) VALUES (N'Prueba recibe', N'', @estado), (N'Prueba vende', N'', @estado);
                    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g WHERE a.ACC_Nombre = N'RegistrarRecepcionOrden' AND g.GRU_Nombre = N'Prueba recibe';
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Proveedores (PER_ID, PROV_Empresa, PROV_Activo, PROV_Version) VALUES (SCOPE_IDENTITY(), N'Sur', 1, 0);
                    INSERT INTO OrdenesReposicion (OR_PROV_ID, OR_Fecha, OR_Estado, OR_Version) VALUES (SCOPE_IDENTITY(), GETDATE(), N'RECIBIDA', 0);
                    INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha, REC_Anulada) VALUES (SCOPE_IDENTITY(), GETDATE(), 0);");

                await migrador.MigrateAsync();
                Task<List<string>> GruposAsync(string accion) => db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == accion))
                    .Select(g => g.GRU_Nombre).OrderBy(n => n).ToListAsync();
                var esperados = await GruposAsync("RegistrarRecepcionOrden");
                Assert.Contains("Prueba recibe", esperados);
                Assert.DoesNotContain("Prueba vende", esperados);
                Assert.Equal(esperados, await GruposAsync("RegistrarFacturaProveedor"));
                Assert.True((await db.RecepcionesOrden.AsNoTracking().SingleAsync()).REC_PreviaAFacturas);

                await migrador.MigrateAsync(anterior);
                await migrador.MigrateAsync();
                Assert.Equal(1, await db.Acciones.CountAsync(a => a.ACC_Nombre == "RegistrarFacturaProveedor"));
                Assert.Equal(esperados, await GruposAsync("RegistrarFacturaProveedor"));

                await db.Database.ExecuteSqlRawAsync(@"INSERT INTO FacturasProveedor (PROV_ID, FAP_Numero, FAP_Fecha, FAP_Total, FAP_OtrosImportes, FAP_FechaRegistro, FAP_Usuario, FAP_Anulada)
                    SELECT PROV_ID, N'A 0001-00000001', GETDATE(), 1, 0, GETDATE(), N'x', 0 FROM Proveedores;");
                Assert.Contains("hay facturas", (await Assert.ThrowsAsync<SqlException>(() => migrador.MigrateAsync(anterior))).Message);
                Assert.Equal(1, await db.FacturasProveedor.CountAsync());
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Pagos a proveedores: permiso sólo a Administrador, las devoluciones acreditadas quedan con su nota, y no se vuelve atrás con pagos")]
        public async Task PagosProveedor_Migracion()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                string anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_FacturasProveedor"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID) VALUES (N'Prueba factura', N'', @estado), (N'Administrador', N'', @estado);
                    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
                    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g WHERE a.ACC_Nombre = N'RegistrarFacturaProveedor' AND g.GRU_Nombre = N'Prueba factura';
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Proveedores (PER_ID, PROV_Empresa, PROV_Activo, PROV_Version) VALUES (SCOPE_IDENTITY(), N'Sur', 1, 0);
                    DECLARE @proveedor int = SCOPE_IDENTITY();
                    INSERT INTO DevolucionesProveedor (PROV_ID, DPR_Fecha, DPR_Usuario, DPR_Motivo, DPR_Estado, DPR_FechaCierre, DPR_UsuarioCierre, DPR_NotaCredito, DPR_ImporteAcreditado, DPR_Reingreso) VALUES
                        (@proveedor, '20261201', N'ana', N'FALLADO', N'ACREDITADA', '20261205 10:30', N'beto', N'NC-7', 180.5, 0),
                        (@proveedor, '20261201', N'ana', N'FALLADO', N'ACREDITADA', '20261206', N'beto', N'NC-7', 20, 0),
                        (@proveedor, '20261202', N'ana', N'FALLADO', N'PENDIENTE', NULL, NULL, NULL, NULL, 0);");

                async Task ControlarAsync()
                {
                    var notas = await db.NotasCreditoProveedor.AsNoTracking().OrderBy(n => n.DPR_ID).ToListAsync();
                    Assert.Equal([180.5m, 20m], notas.Select(n => n.NCP_Importe));
                    Assert.Equal(("NC-7", new DateTime(2026, 12, 5), "beto", false), (notas[0].NCP_Numero, notas[0].NCP_Fecha, notas[0].NCP_Usuario, notas[0].NCP_Anulada));
                    Assert.Equal(1, await db.Acciones.CountAsync(a => a.ACC_Nombre == "PagarProveedor"));
                    Assert.Equal(["Administrador"], await db.Grupos.Where(g => g.Acciones.Any(a => a.ACC_Nombre == "PagarProveedor")).Select(g => g.GRU_Nombre).ToListAsync());
                }
                await migrador.MigrateAsync();
                await ControlarAsync();
                await migrador.MigrateAsync(anterior);
                await migrador.MigrateAsync();
                await ControlarAsync();

                await db.Database.ExecuteSqlRawAsync("UPDATE TOP (1) NotasCreditoProveedor SET NCP_Anulada = 1;");
                Assert.Contains("hay pagos o notas", (await Assert.ThrowsAsync<SqlException>(() => migrador.MigrateAsync(anterior))).Message);
                await db.Database.ExecuteSqlRawAsync(@"UPDATE NotasCreditoProveedor SET NCP_Anulada = 0;
                    INSERT INTO PagosProveedor (PROV_ID, PAP_Fecha, PAP_Importe, PAP_FechaRegistro, PAP_Usuario, PAP_Anulado) SELECT PROV_ID, GETDATE(), 0, GETDATE(), N'x', 1 FROM Proveedores;");
                Assert.Contains("hay pagos o notas", (await Assert.ThrowsAsync<SqlException>(() => migrador.MigrateAsync(anterior))).Message);
                Assert.Equal(2, await db.NotasCreditoProveedor.CountAsync());
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "Entregas parciales: las órdenes recibidas se convierten sin cambiar unidades, montos ni stock, y se puede volver")]
        public async Task OrdenesEntregasParciales_Conversion()
        {
            string anterior;
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                anterior = db.Database.GetMigrations().Single(m => m.EndsWith("_OrdenesControles"));
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO Generos (GEN_Nombre, GEN_Descripcion) VALUES (N'Novela', N'');
                    DECLARE @genero int = SCOPE_IDENTITY();
                    INSERT INTO Libros (LIB_Titulo, LIB_Autor, LIB_Descripcion, LIB_Editorial, LIB_Stock, LIB_AñoPublicacion, GEN_ID, LIB_PrecioVenta,
                                        LIB_StockMinimo, LIB_PuntoReposicion, LIB_StockOptimo, LIB_PrecioCosto, LIB_Activo, LIB_Version)
                    VALUES (N'Rayuela', N'', N'', N'', 18, 1963, @genero, 200, 2, 5, 10, 100, 1, 0);
                    DECLARE @libro int = SCOPE_IDENTITY();
                    INSERT INTO Personas (PER_Nombre, PER_Mail, PER_Telefono, PER_DNI) VALUES (N'x', N'', N'', 0);
                    INSERT INTO Proveedores (PER_ID, PROV_Empresa, PROV_Activo, PROV_Version) VALUES (SCOPE_IDENTITY(), N'Sur', 1, 0);
                    DECLARE @proveedor int = SCOPE_IDENTITY();
                    SET IDENTITY_INSERT OrdenesReposicion ON;
                    INSERT INTO OrdenesReposicion (OR_ID, OR_PROV_ID, OR_Fecha, OR_Estado, OR_FechaRecepcion, OR_UsuarioRecepcion) VALUES
                        (1, @proveedor, '20261201', N'RECIBIDA', '20261205', N'ana'), (2, @proveedor, '20261202', N'RECIBIDA', '20261206', N'beto'),
                        (3, @proveedor, '20261203', N'SOLICITADA', NULL, NULL), (4, @proveedor, '20261204', N'RECIBIDA', NULL, NULL);
                    SET IDENTITY_INSERT OrdenesReposicion OFF;
                    INSERT INTO DetallesOrdenReposicion (OR_ID, LIB_ID, DOR_CantidadPedida, DOR_CostoUnitario, DOR_CantidadRecibida, DOR_CostoRecibido) VALUES
                        (1, @libro, 10, 100, 10, 110), (2, @libro, 10, 100, 8, NULL), (3, @libro, 10, 100, NULL, NULL), (4, @libro, 10, 100, 0, 100);");

                await migrador.MigrateAsync();

                var recepciones = await db.RecepcionesOrden.AsNoTracking().OrderBy(r => r.OR_ID)
                    .Select(r => new { r.OR_ID, r.REC_Fecha, r.REC_Usuario, Linea = r.REC_Detalles.Select(d => new { d.DRE_Cantidad, d.DRE_Costo }).Single() }).ToListAsync();
                Assert.Equal(new[]
                {
                    new { OR_ID = 1, REC_Fecha = new DateTime(2026, 12, 5), REC_Usuario = (string?)"ana", Linea = new { DRE_Cantidad = 10, DRE_Costo = 110m } },
                    new { OR_ID = 2, REC_Fecha = new DateTime(2026, 12, 6), REC_Usuario = (string?)"beto", Linea = new { DRE_Cantidad = 8, DRE_Costo = 100m } },
                }, recepciones);
                const string faltante = "Cerrada con faltante (versión anterior)";
                Assert.Equal(new[] { null, faltante, null, faltante },
                    await db.OrdenesReposicion.AsNoTracking().OrderBy(o => o.OR_ID).Select(o => o.OR_MotivoCierre).ToListAsync());
                Assert.Equal((18, 0), (await db.Libros.Select(l => l.LIB_Stock).SingleAsync(), await db.MovimientosStock.CountAsync()));

                // La 3 recibe dos entregas a distinto costo; al volver atrás queda el total con el costo promedio.
                await db.Database.ExecuteSqlRawAsync(@"
                    DECLARE @item int = (SELECT DOR_ID FROM DetallesOrdenReposicion WHERE OR_ID = 3);
                    UPDATE OrdenesReposicion SET OR_Estado = N'RECIBIDA_PARCIAL' WHERE OR_ID = 3;
                    INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha) VALUES (3, '20261210');
                    INSERT INTO DetallesRecepcion (REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo) VALUES (SCOPE_IDENTITY(), @item, 2, 100);
                    INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha) VALUES (3, '20261211');
                    INSERT INTO DetallesRecepcion (REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo) VALUES (SCOPE_IDENTITY(), @item, 2, 120);");
                const string consultaAnterior = @"SELECT CONCAT(o.OR_ID, '|', o.OR_Estado, '|', d.DOR_CantidadRecibida, '|', d.DOR_CostoRecibido) AS Value
                    FROM OrdenesReposicion o JOIN DetallesOrdenReposicion d ON d.OR_ID = o.OR_ID";
                await migrador.MigrateAsync(anterior);

                Assert.Equal(new[] { "1|RECIBIDA|10|110.00", "2|RECIBIDA|8|100.00", "3|SOLICITADA|4|110.00", "4|RECIBIDA||" },
                    await db.Database.SqlQueryRaw<string>(consultaAnterior).OrderBy(v => v).ToListAsync());

                // Volver a aplicarla recupera la entrega parcial.
                await migrador.MigrateAsync();
                Assert.Equal(new[] { "RECIBIDA", "RECIBIDA", "RECIBIDA_PARCIAL", "RECIBIDA" },
                    await db.OrdenesReposicion.AsNoTracking().OrderBy(o => o.OR_ID).Select(o => o.OR_Estado).ToListAsync());
                Assert.Equal(22, await db.DetallesRecepcion.SumAsync(d => d.DRE_Cantidad));

                // Si lo copiado no coincide con lo original, no cambia nada.
                await migrador.MigrateAsync(anterior);
                await db.Database.ExecuteSqlRawAsync("UPDATE DetallesOrdenReposicion SET DOR_CantidadRecibida = -1 WHERE OR_ID = 4");
                var error = await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => migrador.MigrateAsync());
                Assert.Contains("no coinciden", error.Message);
                Assert.Equal(new[] { "1|RECIBIDA|10|110.00", "2|RECIBIDA|8|100.00", "3|SOLICITADA|4|110.00", "4|RECIBIDA|-1|" },
                    await db.Database.SqlQueryRaw<string>(consultaAnterior).OrderBy(v => v).ToListAsync());
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "La migración conserva los ajustes que cobraba cada medio de pago")]
        public async Task ConservaLosAjustesActuales()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync(MigracionAnterior);
                await db.Database.ExecuteSqlRawAsync(@"
                    INSERT INTO MetodosPago (MP_Nombre, MP_Estado) VALUES
                        (N'Efectivo', 1), (N' tarjeta de debito ', 1), (N'Tarjeta de crédito', 1),
                        (N'TRANSFERENCIA', 0), (N'Mercado Pago', 1);
                    DELETE FROM Grupos WHERE GRU_Nombre IN (N'Administrador', N'Cajeros');
                    DECLARE @estado int = (SELECT TOP 1 EST_GRU_ID FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo');
                    INSERT INTO Grupos (GRU_Nombre, GRU_Descripcion, EST_GRU_ID)
                    VALUES (N'Administrador', N'', @estado), (N'Cajeros', N'', @estado);");

                await migrador.MigrateAsync();

                var medios = await db.MetodosPago.AsNoTracking().Where(m => m.MP_Tipo != TipoMedioPago.CuentaCorriente).OrderBy(m => m.MP_ID)
                    .Select(m => new { Nombre = m.MP_Nombre, m.MP_Tipo, m.MP_PorcentajeAjuste, m.MP_Estado }).ToListAsync();
                Assert.Equal(new[]
                {
                    new { Nombre = "Efectivo", MP_Tipo = TipoMedioPago.Efectivo, MP_PorcentajeAjuste = 0m, MP_Estado = true },
                    new { Nombre = " tarjeta de debito ", MP_Tipo = TipoMedioPago.Debito, MP_PorcentajeAjuste = -5m, MP_Estado = true },
                    new { Nombre = "Tarjeta de crédito", MP_Tipo = TipoMedioPago.Credito, MP_PorcentajeAjuste = 10m, MP_Estado = true },
                    new { Nombre = "TRANSFERENCIA", MP_Tipo = TipoMedioPago.Transferencia, MP_PorcentajeAjuste = -2m, MP_Estado = false },
                    new { Nombre = "Mercado Pago", MP_Tipo = TipoMedioPago.Otro, MP_PorcentajeAjuste = 0m, MP_Estado = true },
                }, medios);

                var gruposConPermiso = await db.Grupos
                    .Where(g => g.Acciones.Any(a => a.ACC_Nombre == "GestionarMediosPago"))
                    .Select(g => g.GRU_Nombre).ToListAsync();
                Assert.Equal(new[] { "Administrador" }, gruposConPermiso);
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        [Fact(DisplayName = "scripts/crear-base-de-datos.sql deja la misma base que las migraciones y se puede repetir")]
        public async Task ScriptDeCreacion_IgualQueLasMigraciones()
        {
            await using var db = await BaseVaciaAsync();
            try
            {
                await db.Database.MigrateAsync();
                var esperado = await EsquemaAsync(db);
                await db.Database.EnsureDeletedAsync();

                await db.GetService<IRelationalDatabaseCreator>().CreateAsync();
                await EjecutarScriptDeCreacionAsync(db);
                Assert.Equal(db.Database.GetMigrations(), await db.Database.GetAppliedMigrationsAsync());
                Assert.Equal(esperado, await EsquemaAsync(db));

                await EjecutarScriptDeCreacionAsync(db);
                Assert.Equal(esperado, await EsquemaAsync(db));
            }
            finally
            {
                await db.Database.EnsureDeletedAsync();
            }
        }

        /// <summary>Ejecuta el script lote por lote, con QUOTED_IDENTIFIER apagado al empezar, como hace sqlcmd.</summary>
        private static async Task EjecutarScriptDeCreacionAsync(Libreria db)
        {
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "crear-base-de-datos.sql"));
            await using var conexion = new SqlConnection(db.Database.GetConnectionString());
            await conexion.OpenAsync();
            foreach (var lote in Regex.Split(script, @"^GO\s*$", RegexOptions.Multiline).Prepend("SET QUOTED_IDENTIFIER OFF;"))
            {
                if (string.IsNullOrWhiteSpace(lote)) continue;
                await using var comando = new SqlCommand(lote, conexion);
                await comando.ExecuteNonQueryAsync();
            }
        }

        /// <summary>Columnas, índices, claves foráneas y cantidad de filas, sin los nombres que inventa SQL Server.</summary>
        private static async Task<List<string>> EsquemaAsync(Libreria db) => (await db.Database.SqlQueryRaw<string>(@"
            SELECT CONCAT('columna ', t.name, '.', c.column_id, ' ', c.name, ' ', TYPE_NAME(c.user_type_id), ' ', c.max_length, ' ',
                          c.precision, ' ', c.scale, ' nulo=', c.is_nullable, ' identidad=', c.is_identity, ' defecto=', d.definition) COLLATE DATABASE_DEFAULT AS Value
            FROM sys.tables t JOIN sys.columns c ON c.object_id = t.object_id
            LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id
            UNION ALL
            SELECT CONCAT('indice ', t.name, '.', i.name, ' unico=', i.is_unique, ' pk=', i.is_primary_key, ' filtro=', i.filter_definition, ' ',
                          (SELECT STRING_AGG(CONCAT(COL_NAME(ic.object_id, ic.column_id), ':', ic.is_descending_key, ic.is_included_column), ',')
                                  WITHIN GROUP (ORDER BY ic.index_column_id)
                           FROM sys.index_columns ic WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id)) COLLATE DATABASE_DEFAULT
            FROM sys.tables t JOIN sys.indexes i ON i.object_id = t.object_id
            UNION ALL
            SELECT CONCAT('fk ', f.name, ' ', OBJECT_NAME(f.parent_object_id), '->', OBJECT_NAME(f.referenced_object_id), ' ',
                          f.delete_referential_action_desc, ' ',
                          (SELECT STRING_AGG(CONCAT(COL_NAME(k.parent_object_id, k.parent_column_id), '->',
                                                    COL_NAME(k.referenced_object_id, k.referenced_column_id)), ',')
                                  WITHIN GROUP (ORDER BY k.constraint_column_id)
                           FROM sys.foreign_key_columns k WHERE k.constraint_object_id = f.object_id)) COLLATE DATABASE_DEFAULT
            FROM sys.foreign_keys f
            UNION ALL
            SELECT CONCAT('check ', c.name, ' ', c.definition) COLLATE DATABASE_DEFAULT FROM sys.check_constraints c
            UNION ALL
            SELECT CONCAT('filas ', t.name, ' ', SUM(p.rows)) COLLATE DATABASE_DEFAULT
            FROM sys.tables t JOIN sys.partitions p ON p.object_id = t.object_id AND p.index_id IN (0, 1) GROUP BY t.name")
            .ToListAsync()).Order(StringComparer.Ordinal).ToList();
    }
}
