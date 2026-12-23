using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
    }
}
