-- SCRIPTUM: crea la base completa, o la actualiza, con todas las migraciones de Modelo/Migrations.
-- Generado con «dotnet ef migrations script --idempotent». Al regenerarlo hay que conservar este encabezado:
-- los índices filtrados exigen estas opciones (SSMS ya las trae así; sqlcmd no).
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Estados_Grupos] (
        [EST_GRU_ID] int NOT NULL IDENTITY,
        [EST_GRU_Nombre] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_Estados_Grupos] PRIMARY KEY ([EST_GRU_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Estados_Usuarios] (
        [EST_USU_ID] int NOT NULL IDENTITY,
        [EST_USU_Nombre] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_Estados_Usuarios] PRIMARY KEY ([EST_USU_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Generos] (
        [GEN_ID] int NOT NULL IDENTITY,
        [GEN_Nombre] nvarchar(max) NOT NULL,
        [GEN_Descripcion] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Generos] PRIMARY KEY ([GEN_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [MetodosPago] (
        [MP_ID] int NOT NULL IDENTITY,
        [MP_Nombre] nvarchar(max) NOT NULL,
        [MP_Estado] bit NOT NULL,
        CONSTRAINT [PK_MetodosPago] PRIMARY KEY ([MP_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Modulos] (
        [MOD_ID] int NOT NULL IDENTITY,
        [MOD_Nombre] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_Modulos] PRIMARY KEY ([MOD_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Personas] (
        [PER_ID] int NOT NULL IDENTITY,
        [PER_Nombre] nvarchar(60) NOT NULL,
        [PER_Mail] nvarchar(max) NOT NULL,
        [PER_Telefono] nvarchar(max) NOT NULL,
        [PER_DNI] int NOT NULL,
        CONSTRAINT [PK_Personas] PRIMARY KEY ([PER_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Grupos] (
        [GRU_ID] int NOT NULL IDENTITY,
        [GRU_Nombre] nvarchar(60) NOT NULL,
        [GRU_Descripcion] nvarchar(60) NOT NULL,
        [EST_GRU_ID] int NOT NULL,
        CONSTRAINT [PK_Grupos] PRIMARY KEY ([GRU_ID]),
        CONSTRAINT [FK_Grupos_Estados_Grupos_EST_GRU_ID] FOREIGN KEY ([EST_GRU_ID]) REFERENCES [Estados_Grupos] ([EST_GRU_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Libros] (
        [LIB_ID] int NOT NULL IDENTITY,
        [LIB_Titulo] nvarchar(max) NOT NULL,
        [LIB_Autor] nvarchar(max) NOT NULL,
        [LIB_Descripcion] nvarchar(max) NOT NULL,
        [LIB_Editorial] nvarchar(max) NOT NULL,
        [LIB_AñoPublicacion] int NOT NULL,
        [GEN_ID] int NOT NULL,
        [LIB_GeneroGEN_ID] int NOT NULL,
        CONSTRAINT [PK_Libros] PRIMARY KEY ([LIB_ID]),
        CONSTRAINT [FK_Libros_Generos_LIB_GeneroGEN_ID] FOREIGN KEY ([LIB_GeneroGEN_ID]) REFERENCES [Generos] ([GEN_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Formularios] (
        [FORM_ID] int NOT NULL IDENTITY,
        [FORM_Nombre] nvarchar(60) NOT NULL,
        [MOD_ID] int NULL,
        CONSTRAINT [PK_Formularios] PRIMARY KEY ([FORM_ID]),
        CONSTRAINT [FK_Formularios_Modulos_MOD_ID] FOREIGN KEY ([MOD_ID]) REFERENCES [Modulos] ([MOD_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Clientes] (
        [CLI_ID] int NOT NULL IDENTITY,
        [PER_ID] int NOT NULL,
        [CLI_PersonaPER_ID] int NOT NULL,
        CONSTRAINT [PK_Clientes] PRIMARY KEY ([CLI_ID]),
        CONSTRAINT [FK_Clientes_Personas_CLI_PersonaPER_ID] FOREIGN KEY ([CLI_PersonaPER_ID]) REFERENCES [Personas] ([PER_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Proveedores] (
        [PROV_ID] int NOT NULL IDENTITY,
        [PER_ID] int NOT NULL,
        [PER_ProveedorPER_ID] int NOT NULL,
        [PROV_Empresa] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Proveedores] PRIMARY KEY ([PROV_ID]),
        CONSTRAINT [FK_Proveedores_Personas_PER_ProveedorPER_ID] FOREIGN KEY ([PER_ProveedorPER_ID]) REFERENCES [Personas] ([PER_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Usuarios] (
        [USU_ID] int NOT NULL IDENTITY,
        [USU_Nombre] nvarchar(60) NOT NULL,
        [USU_Clave] nvarchar(64) NOT NULL,
        [USU_Mail] nvarchar(60) NOT NULL,
        [EST_USU_ID] int NULL,
        [PER_ID] int NOT NULL,
        [USU_PersonaPER_ID] int NOT NULL,
        CONSTRAINT [PK_Usuarios] PRIMARY KEY ([USU_ID]),
        CONSTRAINT [FK_Usuarios_Estados_Usuarios_EST_USU_ID] FOREIGN KEY ([EST_USU_ID]) REFERENCES [Estados_Usuarios] ([EST_USU_ID]),
        CONSTRAINT [FK_Usuarios_Personas_USU_PersonaPER_ID] FOREIGN KEY ([USU_PersonaPER_ID]) REFERENCES [Personas] ([PER_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Acciones] (
        [ACC_ID] int NOT NULL IDENTITY,
        [ACC_Nombre] nvarchar(60) NOT NULL,
        [FORM_ID] int NULL,
        CONSTRAINT [PK_Acciones] PRIMARY KEY ([ACC_ID]),
        CONSTRAINT [FK_Acciones_Formularios_FORM_ID] FOREIGN KEY ([FORM_ID]) REFERENCES [Formularios] ([FORM_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [Ventas] (
        [VEN_ID] int NOT NULL IDENTITY,
        [VEN_Fecha] datetime2 NOT NULL,
        [CLI_ID] int NOT NULL,
        [VEN_ClienteCLI_ID] int NOT NULL,
        [VEN_Total] decimal(18,2) NOT NULL,
        [MP_ID] int NOT NULL,
        [VEN_MetodoPagoMP_ID] int NOT NULL,
        CONSTRAINT [PK_Ventas] PRIMARY KEY ([VEN_ID]),
        CONSTRAINT [FK_Ventas_Clientes_VEN_ClienteCLI_ID] FOREIGN KEY ([VEN_ClienteCLI_ID]) REFERENCES [Clientes] ([CLI_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_Ventas_MetodosPago_VEN_MetodoPagoMP_ID] FOREIGN KEY ([VEN_MetodoPagoMP_ID]) REFERENCES [MetodosPago] ([MP_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [ProveedorLibro] (
        [PROV_ID] int NOT NULL,
        [LIB_ID] int NOT NULL,
        [Precio] decimal(10,2) NOT NULL,
        CONSTRAINT [PK_ProveedorLibro] PRIMARY KEY ([PROV_ID], [LIB_ID]),
        CONSTRAINT [FK_ProveedorLibro_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_ProveedorLibro_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [AuditoriaSesiones] (
        [AS_ID] int NOT NULL IDENTITY,
        [AS_USU_ID] int NOT NULL,
        [AS_UsuarioUSU_ID] int NOT NULL,
        [AS_FechaHoraLogin] datetime2 NOT NULL,
        [AS_FechaHoraLogout] datetime2 NULL,
        [AS_TipoLogout] nvarchar(max) NULL,
        [AS_SesionActiva] bit NOT NULL,
        [AS_TiempoSesion] int NULL,
        CONSTRAINT [PK_AuditoriaSesiones] PRIMARY KEY ([AS_ID]),
        CONSTRAINT [FK_AuditoriaSesiones_Usuarios_AS_UsuarioUSU_ID] FOREIGN KEY ([AS_UsuarioUSU_ID]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [GrupoUsuario] (
        [GruposGRU_ID] int NOT NULL,
        [UsuariosUSU_ID] int NOT NULL,
        CONSTRAINT [PK_GrupoUsuario] PRIMARY KEY ([GruposGRU_ID], [UsuariosUSU_ID]),
        CONSTRAINT [FK_GrupoUsuario_Grupos_GruposGRU_ID] FOREIGN KEY ([GruposGRU_ID]) REFERENCES [Grupos] ([GRU_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_GrupoUsuario_Usuarios_UsuariosUSU_ID] FOREIGN KEY ([UsuariosUSU_ID]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [AccionGrupo] (
        [AccionesACC_ID] int NOT NULL,
        [GruposGRU_ID] int NOT NULL,
        CONSTRAINT [PK_AccionGrupo] PRIMARY KEY ([AccionesACC_ID], [GruposGRU_ID]),
        CONSTRAINT [FK_AccionGrupo_Acciones_AccionesACC_ID] FOREIGN KEY ([AccionesACC_ID]) REFERENCES [Acciones] ([ACC_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_AccionGrupo_Grupos_GruposGRU_ID] FOREIGN KEY ([GruposGRU_ID]) REFERENCES [Grupos] ([GRU_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [AccionUsuario] (
        [AccionesACC_ID] int NOT NULL,
        [UsuariosUSU_ID] int NOT NULL,
        CONSTRAINT [PK_AccionUsuario] PRIMARY KEY ([AccionesACC_ID], [UsuariosUSU_ID]),
        CONSTRAINT [FK_AccionUsuario_Acciones_AccionesACC_ID] FOREIGN KEY ([AccionesACC_ID]) REFERENCES [Acciones] ([ACC_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_AccionUsuario_Usuarios_UsuariosUSU_ID] FOREIGN KEY ([UsuariosUSU_ID]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE TABLE [DetallesVenta] (
        [DV_ID] int NOT NULL IDENTITY,
        [VEN_ID] int NOT NULL,
        [DV_VentaVEN_ID] int NOT NULL,
        [LIB_ID] int NOT NULL,
        [DV_LibroLIB_ID] int NOT NULL,
        [DV_Cantidad] int NOT NULL,
        [DV_PrecioUnitario] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_DetallesVenta] PRIMARY KEY ([DV_ID]),
        CONSTRAINT [FK_DetallesVenta_Libros_DV_LibroLIB_ID] FOREIGN KEY ([DV_LibroLIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_DetallesVenta_Ventas_DV_VentaVEN_ID] FOREIGN KEY ([DV_VentaVEN_ID]) REFERENCES [Ventas] ([VEN_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Acciones_FORM_ID] ON [Acciones] ([FORM_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_AccionGrupo_GruposGRU_ID] ON [AccionGrupo] ([GruposGRU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_AccionUsuario_UsuariosUSU_ID] ON [AccionUsuario] ([UsuariosUSU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_AuditoriaSesiones_AS_UsuarioUSU_ID] ON [AuditoriaSesiones] ([AS_UsuarioUSU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Clientes_CLI_PersonaPER_ID] ON [Clientes] ([CLI_PersonaPER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_DetallesVenta_DV_LibroLIB_ID] ON [DetallesVenta] ([DV_LibroLIB_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_DetallesVenta_DV_VentaVEN_ID] ON [DetallesVenta] ([DV_VentaVEN_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Formularios_MOD_ID] ON [Formularios] ([MOD_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Grupos_EST_GRU_ID] ON [Grupos] ([EST_GRU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_GrupoUsuario_UsuariosUSU_ID] ON [GrupoUsuario] ([UsuariosUSU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Libros_LIB_GeneroGEN_ID] ON [Libros] ([LIB_GeneroGEN_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Proveedores_PER_ProveedorPER_ID] ON [Proveedores] ([PER_ProveedorPER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_ProveedorLibro_LIB_ID] ON [ProveedorLibro] ([LIB_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Usuarios_EST_USU_ID] ON [Usuarios] ([EST_USU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Usuarios_USU_PersonaPER_ID] ON [Usuarios] ([USU_PersonaPER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Ventas_VEN_ClienteCLI_ID] ON [Ventas] ([VEN_ClienteCLI_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    CREATE INDEX [IX_Ventas_VEN_MetodoPagoMP_ID] ON [Ventas] ([VEN_MetodoPagoMP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260501192721_Inicial'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260501192721_Inicial', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511002421_AgregarStockLibro'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_Stock] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511002421_AgregarStockLibro'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260511002421_AgregarStockLibro', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    ALTER TABLE [ProveedorLibro] DROP CONSTRAINT [FK_ProveedorLibro_Libros_LIB_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    ALTER TABLE [ProveedorLibro] DROP CONSTRAINT [FK_ProveedorLibro_Proveedores_PROV_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    ALTER TABLE [ProveedorLibro] DROP CONSTRAINT [PK_ProveedorLibro];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    EXEC sp_rename N'[ProveedorLibro]', N'ProveedoresLibros', 'OBJECT';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    EXEC sp_rename N'[ProveedoresLibros].[IX_ProveedorLibro_LIB_ID]', N'IX_ProveedoresLibros_LIB_ID', 'INDEX';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    ALTER TABLE [ProveedoresLibros] ADD CONSTRAINT [PK_ProveedoresLibros] PRIMARY KEY ([PROV_ID], [LIB_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    ALTER TABLE [ProveedoresLibros] ADD CONSTRAINT [FK_ProveedoresLibros_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    ALTER TABLE [ProveedoresLibros] ADD CONSTRAINT [FK_ProveedoresLibros_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260511021058_AgregarProveedorLibro'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260511021058_AgregarProveedorLibro', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260522210632_PrecioLibro'
)
BEGIN
    EXEC sp_rename N'[ProveedoresLibros].[Precio]', N'PL_PrecioCompra', 'COLUMN';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260522210632_PrecioLibro'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_PrecioVenta] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260522210632_PrecioLibro'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260522210632_PrecioLibro', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260607161253_OrdenReposicion'
)
BEGIN
    CREATE TABLE [OrdenesReposicion] (
        [OR_ID] int NOT NULL IDENTITY,
        [OR_LIB_ID] int NOT NULL,
        [OR_PROV_ID] int NOT NULL,
        [OR_Cantidad] int NOT NULL,
        [OR_Fecha] datetime2 NOT NULL,
        [OR_Estado] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_OrdenesReposicion] PRIMARY KEY ([OR_ID]),
        CONSTRAINT [FK_OrdenesReposicion_Libros_OR_LIB_ID] FOREIGN KEY ([OR_LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_OrdenesReposicion_Proveedores_OR_PROV_ID] FOREIGN KEY ([OR_PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260607161253_OrdenReposicion'
)
BEGIN
    CREATE INDEX [IX_OrdenesReposicion_OR_LIB_ID] ON [OrdenesReposicion] ([OR_LIB_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260607161253_OrdenReposicion'
)
BEGIN
    CREATE INDEX [IX_OrdenesReposicion_OR_PROV_ID] ON [OrdenesReposicion] ([OR_PROV_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20260607161253_OrdenReposicion'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20260607161253_OrdenReposicion', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [DetallesVenta] DROP CONSTRAINT [FK_DetallesVenta_Libros_DV_LibroLIB_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [DetallesVenta] DROP CONSTRAINT [FK_DetallesVenta_Ventas_DV_VentaVEN_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [Libros] DROP CONSTRAINT [FK_Libros_Generos_LIB_GeneroGEN_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [Ventas] DROP CONSTRAINT [FK_Ventas_Clientes_VEN_ClienteCLI_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [Ventas] DROP CONSTRAINT [FK_Ventas_MetodosPago_VEN_MetodoPagoMP_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DROP INDEX [IX_Ventas_VEN_ClienteCLI_ID] ON [Ventas];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DROP INDEX [IX_Ventas_VEN_MetodoPagoMP_ID] ON [Ventas];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DROP INDEX [IX_Libros_LIB_GeneroGEN_ID] ON [Libros];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DROP INDEX [IX_DetallesVenta_DV_LibroLIB_ID] ON [DetallesVenta];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DROP INDEX [IX_DetallesVenta_DV_VentaVEN_ID] ON [DetallesVenta];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    EXEC(N'UPDATE Ventas SET CLI_ID = VEN_ClienteCLI_ID, MP_ID = VEN_MetodoPagoMP_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    EXEC(N'UPDATE Libros SET GEN_ID = LIB_GeneroGEN_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    EXEC(N'UPDATE DetallesVenta SET LIB_ID = DV_LibroLIB_ID, VEN_ID = DV_VentaVEN_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Ventas]') AND [c].[name] = N'VEN_ClienteCLI_ID');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [Ventas] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [Ventas] DROP COLUMN [VEN_ClienteCLI_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Ventas]') AND [c].[name] = N'VEN_MetodoPagoMP_ID');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Ventas] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [Ventas] DROP COLUMN [VEN_MetodoPagoMP_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Libros]') AND [c].[name] = N'LIB_GeneroGEN_ID');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Libros] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [Libros] DROP COLUMN [LIB_GeneroGEN_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DetallesVenta]') AND [c].[name] = N'DV_LibroLIB_ID');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [DetallesVenta] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [DetallesVenta] DROP COLUMN [DV_LibroLIB_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[DetallesVenta]') AND [c].[name] = N'DV_VentaVEN_ID');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [DetallesVenta] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [DetallesVenta] DROP COLUMN [DV_VentaVEN_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    CREATE INDEX [IX_Ventas_CLI_ID] ON [Ventas] ([CLI_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    CREATE INDEX [IX_Ventas_MP_ID] ON [Ventas] ([MP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    CREATE INDEX [IX_Libros_GEN_ID] ON [Libros] ([GEN_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    CREATE INDEX [IX_DetallesVenta_LIB_ID] ON [DetallesVenta] ([LIB_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    CREATE INDEX [IX_DetallesVenta_VEN_ID] ON [DetallesVenta] ([VEN_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [DetallesVenta] ADD CONSTRAINT [FK_DetallesVenta_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [DetallesVenta] ADD CONSTRAINT [FK_DetallesVenta_Ventas_VEN_ID] FOREIGN KEY ([VEN_ID]) REFERENCES [Ventas] ([VEN_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [Libros] ADD CONSTRAINT [FK_Libros_Generos_GEN_ID] FOREIGN KEY ([GEN_ID]) REFERENCES [Generos] ([GEN_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_Clientes_CLI_ID] FOREIGN KEY ([CLI_ID]) REFERENCES [Clientes] ([CLI_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_MetodosPago_MP_ID] FOREIGN KEY ([MP_ID]) REFERENCES [MetodosPago] ([MP_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002013822_CorregirClavesForaneas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002013822_CorregirClavesForaneas', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [DetallesVenta] DROP CONSTRAINT [FK_DetallesVenta_Libros_LIB_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [Libros] DROP CONSTRAINT [FK_Libros_Generos_GEN_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [Ventas] DROP CONSTRAINT [FK_Ventas_Clientes_CLI_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [Ventas] DROP CONSTRAINT [FK_Ventas_MetodosPago_MP_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [DetallesVenta] ADD CONSTRAINT [FK_DetallesVenta_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [Libros] ADD CONSTRAINT [FK_Libros_Generos_GEN_ID] FOREIGN KEY ([GEN_ID]) REFERENCES [Generos] ([GEN_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_Clientes_CLI_ID] FOREIGN KEY ([CLI_ID]) REFERENCES [Clientes] ([CLI_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_MetodosPago_MP_ID] FOREIGN KEY ([MP_ID]) REFERENCES [MetodosPago] ([MP_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002015719_RestringirBorradoEnVentas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002015719_RestringirBorradoEnVentas', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002020046_AnulacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_Anulada] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002020046_AnulacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_FechaAnulacion] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002020046_AnulacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_MotivoAnulacion] nvarchar(250) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002020046_AnulacionVentas'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_UsuarioAnulacion] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002020046_AnulacionVentas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002020046_AnulacionVentas', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_AjusteMedioPago] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_Descuento] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_IVA] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_PorcentajeDescuento] decimal(5,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_Subtotal] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Ventas] ADD [VEN_Usuario] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_ISBN] nvarchar(20) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    CREATE TABLE [PagosVenta] (
        [PAG_ID] int NOT NULL IDENTITY,
        [VEN_ID] int NOT NULL,
        [MP_ID] int NOT NULL,
        [PAG_Monto] decimal(18,2) NOT NULL,
        [PAG_Recibido] decimal(18,2) NOT NULL,
        [PAG_Vuelto] decimal(18,2) NOT NULL,
        [PAG_Fecha] datetime2 NOT NULL,
        CONSTRAINT [PK_PagosVenta] PRIMARY KEY ([PAG_ID]),
        CONSTRAINT [FK_PagosVenta_MetodosPago_MP_ID] FOREIGN KEY ([MP_ID]) REFERENCES [MetodosPago] ([MP_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PagosVenta_Ventas_VEN_ID] FOREIGN KEY ([VEN_ID]) REFERENCES [Ventas] ([VEN_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    CREATE INDEX [IX_Libros_LIB_ISBN] ON [Libros] ([LIB_ISBN]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    CREATE INDEX [IX_PagosVenta_MP_ID] ON [PagosVenta] ([MP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    CREATE INDEX [IX_PagosVenta_VEN_ID] ON [PagosVenta] ([VEN_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN

    EXEC(N'UPDATE v SET
        VEN_Subtotal = ISNULL(d.Subtotal, v.VEN_Total),
        VEN_AjusteMedioPago = v.VEN_Total - ISNULL(d.Subtotal, v.VEN_Total)
    FROM Ventas v
    OUTER APPLY (SELECT SUM(dv.DV_Cantidad * dv.DV_PrecioUnitario) AS Subtotal
                 FROM DetallesVenta dv WHERE dv.VEN_ID = v.VEN_ID) d;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN

    INSERT INTO PagosVenta (VEN_ID, MP_ID, PAG_Monto, PAG_Recibido, PAG_Vuelto, PAG_Fecha)
    SELECT v.VEN_ID, v.MP_ID, v.VEN_Total, v.VEN_Total, 0, v.VEN_Fecha
    FROM Ventas v
    WHERE NOT EXISTS (SELECT 1 FROM PagosVenta p WHERE p.VEN_ID = v.VEN_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261002162413_PuntoDeVenta'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261002162413_PuntoDeVenta', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] DROP CONSTRAINT [FK_OrdenesReposicion_Libros_OR_LIB_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    DROP INDEX [IX_OrdenesReposicion_OR_LIB_ID] ON [OrdenesReposicion];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OrdenesReposicion]') AND [c].[name] = N'OR_Estado');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [OrdenesReposicion] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [OrdenesReposicion] ALTER COLUMN [OR_Estado] nvarchar(20) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_FechaCancelacion] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_FechaRecepcion] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_FechaSolicitud] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_MotivoCancelacion] nvarchar(250) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_Observaciones] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_Usuario] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_UsuarioCancelacion] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_UsuarioRecepcion] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_PrecioCosto] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_PuntoReposicion] int NOT NULL DEFAULT 5;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_StockMinimo] int NOT NULL DEFAULT 2;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_StockOptimo] int NOT NULL DEFAULT 10;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    CREATE TABLE [DetallesOrdenReposicion] (
        [DOR_ID] int NOT NULL IDENTITY,
        [OR_ID] int NOT NULL,
        [LIB_ID] int NOT NULL,
        [DOR_CantidadPedida] int NOT NULL,
        [DOR_CostoUnitario] decimal(18,2) NOT NULL,
        [DOR_CantidadRecibida] int NULL,
        [DOR_CostoRecibido] decimal(18,2) NULL,
        CONSTRAINT [PK_DetallesOrdenReposicion] PRIMARY KEY ([DOR_ID]),
        CONSTRAINT [FK_DetallesOrdenReposicion_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DetallesOrdenReposicion_OrdenesReposicion_OR_ID] FOREIGN KEY ([OR_ID]) REFERENCES [OrdenesReposicion] ([OR_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    CREATE TABLE [MovimientosStock] (
        [MOV_ID] int NOT NULL IDENTITY,
        [LIB_ID] int NOT NULL,
        [MOV_Fecha] datetime2 NOT NULL,
        [MOV_Tipo] nvarchar(30) NOT NULL,
        [MOV_Cantidad] int NOT NULL,
        [MOV_StockAnterior] int NOT NULL,
        [MOV_StockResultante] int NOT NULL,
        [MOV_Motivo] nvarchar(100) NULL,
        [MOV_Observacion] nvarchar(250) NULL,
        [MOV_Usuario] nvarchar(100) NULL,
        [MOV_Referencia] nvarchar(30) NULL,
        CONSTRAINT [PK_MovimientosStock] PRIMARY KEY ([MOV_ID]),
        CONSTRAINT [FK_MovimientosStock_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    CREATE INDEX [IX_OrdenesReposicion_OR_Estado] ON [OrdenesReposicion] ([OR_Estado]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    CREATE INDEX [IX_DetallesOrdenReposicion_LIB_ID] ON [DetallesOrdenReposicion] ([LIB_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    CREATE INDEX [IX_DetallesOrdenReposicion_OR_ID] ON [DetallesOrdenReposicion] ([OR_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    CREATE INDEX [IX_MovimientosStock_LIB_ID_MOV_Fecha] ON [MovimientosStock] ([LIB_ID], [MOV_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN

    EXEC(N'INSERT INTO DetallesOrdenReposicion (OR_ID, LIB_ID, DOR_CantidadPedida, DOR_CostoUnitario, DOR_CantidadRecibida, DOR_CostoRecibido)
    SELECT o.OR_ID, o.OR_LIB_ID, o.OR_Cantidad,
           ISNULL(pl.PL_PrecioCompra, 0),
           CASE WHEN o.OR_Estado = ''RECIBIDA'' THEN o.OR_Cantidad END,
           CASE WHEN o.OR_Estado = ''RECIBIDA'' THEN ISNULL(pl.PL_PrecioCompra, 0) END
    FROM OrdenesReposicion o
    LEFT JOIN ProveedoresLibros pl ON pl.PROV_ID = o.OR_PROV_ID AND pl.LIB_ID = o.OR_LIB_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    EXEC(N'UPDATE OrdenesReposicion SET OR_Estado = ''SOLICITADA'', OR_FechaSolicitud = OR_Fecha WHERE OR_Estado = ''ENVIADA'';');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    EXEC(N'UPDATE OrdenesReposicion SET OR_FechaRecepcion = OR_Fecha WHERE OR_Estado = ''RECIBIDA'';');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN

    EXEC(N'UPDATE l SET LIB_PrecioCosto = p.Minimo
    FROM Libros l
    JOIN (SELECT LIB_ID, MIN(PL_PrecioCompra) AS Minimo FROM ProveedoresLibros GROUP BY LIB_ID) p ON p.LIB_ID = l.LIB_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN

    INSERT INTO MovimientosStock (LIB_ID, MOV_Fecha, MOV_Tipo, MOV_Cantidad, MOV_StockAnterior, MOV_StockResultante, MOV_Motivo, MOV_Usuario)
    SELECT LIB_ID, SYSDATETIME(), 'ALTA_INICIAL', LIB_Stock, 0, LIB_Stock, 'Saldo inicial al habilitar el historial', 'sistema'
    FROM Libros WHERE LIB_Stock > 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    DECLARE @var6 nvarchar(max);
    SELECT @var6 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OrdenesReposicion]') AND [c].[name] = N'OR_Cantidad');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [OrdenesReposicion] DROP CONSTRAINT ' + @var6 + ';');
    ALTER TABLE [OrdenesReposicion] DROP COLUMN [OR_Cantidad];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    DECLARE @var7 nvarchar(max);
    SELECT @var7 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OrdenesReposicion]') AND [c].[name] = N'OR_LIB_ID');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [OrdenesReposicion] DROP CONSTRAINT ' + @var7 + ';');
    ALTER TABLE [OrdenesReposicion] DROP COLUMN [OR_LIB_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003042349_InventarioYReposicion'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261003042349_InventarioYReposicion', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003044021_AbmLibros'
)
BEGIN
    DROP INDEX [IX_Libros_LIB_ISBN] ON [Libros];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003044021_AbmLibros'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_Activo] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003044021_AbmLibros'
)
BEGIN
    ALTER TABLE [Libros] ADD [LIB_Version] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003044021_AbmLibros'
)
BEGIN

    WITH Repetidos AS (
        SELECT LIB_ID, ROW_NUMBER() OVER (PARTITION BY LIB_ISBN ORDER BY LIB_ID) AS Orden
        FROM Libros WHERE LIB_ISBN IS NOT NULL
    )
    UPDATE Libros SET LIB_ISBN = NULL
    WHERE LIB_ID IN (SELECT LIB_ID FROM Repetidos WHERE Orden > 1);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003044021_AbmLibros'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Libros_LIB_ISBN] ON [Libros] ([LIB_ISBN]) WHERE [LIB_ISBN] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003044021_AbmLibros'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261003044021_AbmLibros', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] DROP CONSTRAINT [FK_Clientes_Personas_CLI_PersonaPER_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] DROP CONSTRAINT [FK_Proveedores_Personas_PER_ProveedorPER_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    DROP INDEX [IX_Proveedores_PER_ProveedorPER_ID] ON [Proveedores];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    DROP INDEX [IX_Clientes_CLI_PersonaPER_ID] ON [Clientes];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    EXEC(N'UPDATE Proveedores SET PER_ID = PER_ProveedorPER_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    EXEC(N'UPDATE Clientes SET PER_ID = CLI_PersonaPER_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    DECLARE @var8 nvarchar(max);
    SELECT @var8 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Proveedores]') AND [c].[name] = N'PER_ProveedorPER_ID');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [Proveedores] DROP CONSTRAINT ' + @var8 + ';');
    ALTER TABLE [Proveedores] DROP COLUMN [PER_ProveedorPER_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    DECLARE @var9 nvarchar(max);
    SELECT @var9 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Clientes]') AND [c].[name] = N'CLI_PersonaPER_ID');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [Clientes] DROP CONSTRAINT ' + @var9 + ';');
    ALTER TABLE [Clientes] DROP COLUMN [CLI_PersonaPER_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_Version] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_Activo] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_CUIT] nvarchar(11) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_CondicionFiscal] nvarchar(30) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_Direccion] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_Observaciones] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_Version] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_Activo] bit NOT NULL DEFAULT CAST(1 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_ConsumidorFinal] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_Direccion] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_Documento] nvarchar(11) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_LimiteCredito] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_Localidad] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD [CLI_TipoDocumento] nvarchar(4) NOT NULL DEFAULT N'DNI';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN

    EXEC(N'UPDATE Clientes SET CLI_ConsumidorFinal = 1
    WHERE CLI_ID = (SELECT MIN(c.CLI_ID) FROM Clientes c
                    JOIN Personas p ON p.PER_ID = c.PER_ID
                    WHERE p.PER_DNI = 0 AND p.PER_Nombre = ''Consumidor Final'');');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN

    EXEC(N'WITH Documentos AS (
        SELECT c.CLI_ID, CAST(p.PER_DNI AS nvarchar(11)) AS Documento,
               ROW_NUMBER() OVER (PARTITION BY p.PER_DNI ORDER BY c.CLI_ID) AS Orden
        FROM Clientes c JOIN Personas p ON p.PER_ID = c.PER_ID
        WHERE p.PER_DNI BETWEEN 1000000 AND 99999999 AND c.CLI_ConsumidorFinal = 0
    )
    UPDATE c SET CLI_Documento = d.Documento
    FROM Clientes c JOIN Documentos d ON d.CLI_ID = c.CLI_ID
    WHERE d.Orden = 1;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    CREATE INDEX [IX_Proveedores_PER_ID] ON [Proveedores] ([PER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Proveedores_PROV_CUIT] ON [Proveedores] ([PROV_CUIT]) WHERE [PROV_CUIT] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Clientes_CLI_Documento] ON [Clientes] ([CLI_Documento]) WHERE [CLI_Documento] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    CREATE INDEX [IX_Clientes_PER_ID] ON [Clientes] ([PER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Clientes] ADD CONSTRAINT [FK_Clientes_Personas_PER_ID] FOREIGN KEY ([PER_ID]) REFERENCES [Personas] ([PER_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    ALTER TABLE [Proveedores] ADD CONSTRAINT [FK_Proveedores_Personas_PER_ID] FOREIGN KEY ([PER_ID]) REFERENCES [Personas] ([PER_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003132112_AbmProveedoresClientes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261003132112_AbmProveedoresClientes', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003135614_CostoEnDetalleVenta'
)
BEGIN
    ALTER TABLE [DetallesVenta] ADD [DV_CostoUnitario] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003135614_CostoEnDetalleVenta'
)
BEGIN

    EXEC(N'UPDATE dv SET DV_CostoUnitario = l.LIB_PrecioCosto
    FROM DetallesVenta dv JOIN Libros l ON l.LIB_ID = dv.LIB_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261003135614_CostoEnDetalleVenta'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261003135614_CostoEnDetalleVenta', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [AuditoriaSesiones] DROP CONSTRAINT [FK_AuditoriaSesiones_Usuarios_AS_UsuarioUSU_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    DECLARE @var10 nvarchar(max);
    SELECT @var10 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Usuarios]') AND [c].[name] = N'USU_Clave');
    IF @var10 IS NOT NULL EXEC(N'ALTER TABLE [Usuarios] DROP CONSTRAINT ' + @var10 + ';');
    ALTER TABLE [Usuarios] ALTER COLUMN [USU_Clave] nvarchar(200) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_BloqueadoHasta] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_ClaveTemporal] nvarchar(200) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_ClaveTemporalVence] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_DebeCambiarClave] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_IntentosFallidos] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    CREATE TABLE [AuditoriaSeguridad] (
        [AUD_ID] int NOT NULL IDENTITY,
        [AUD_Fecha] datetime2 NOT NULL,
        [AUD_Usuario] nvarchar(60) NULL,
        [AUD_Evento] nvarchar(40) NOT NULL,
        [AUD_Detalle] nvarchar(400) NULL,
        [AUD_Equipo] nvarchar(100) NULL,
        CONSTRAINT [PK_AuditoriaSeguridad] PRIMARY KEY ([AUD_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_USU_Nombre] ON [Usuarios] ([USU_Nombre]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    CREATE INDEX [IX_AuditoriaSeguridad_AUD_Fecha] ON [AuditoriaSeguridad] ([AUD_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    ALTER TABLE [AuditoriaSesiones] ADD CONSTRAINT [FK_AuditoriaSesiones_Usuarios_AS_UsuarioUSU_ID] FOREIGN KEY ([AS_UsuarioUSU_ID]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN

    IF NOT EXISTS (SELECT 1 FROM Estados_Usuarios WHERE EST_USU_Nombre = 'Inactivo')
        INSERT INTO Estados_Usuarios (EST_USU_Nombre) VALUES ('Inactivo');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    EXEC(N'UPDATE AuditoriaSesiones SET AS_USU_ID = AS_UsuarioUSU_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004042402_SeguridadCredenciales'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261004042402_SeguridadCredenciales', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004192520_GestionGrupos'
)
BEGIN
    UPDATE Grupos SET GRU_Nombre = LTRIM(RTRIM(GRU_Nombre));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004192520_GestionGrupos'
)
BEGIN

    UPDATE g
    SET GRU_Nombre = LEFT(g.GRU_Nombre, 60 - LEN(' (' + CAST(g.GRU_ID AS nvarchar(10)) + ')')) + ' (' + CAST(g.GRU_ID AS nvarchar(10)) + ')'
    FROM Grupos g
    WHERE EXISTS (SELECT 1 FROM Grupos o WHERE o.GRU_Nombre = g.GRU_Nombre AND o.GRU_ID < g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004192520_GestionGrupos'
)
BEGIN

    IF NOT EXISTS (SELECT 1 FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Activo')
        INSERT INTO Estados_Grupos (EST_GRU_Nombre) VALUES (N'Activo');
    IF NOT EXISTS (SELECT 1 FROM Estados_Grupos WHERE EST_GRU_Nombre = N'Inactivo')
        INSERT INTO Estados_Grupos (EST_GRU_Nombre) VALUES (N'Inactivo');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004192520_GestionGrupos'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Grupos_GRU_Nombre] ON [Grupos] ([GRU_Nombre]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004192520_GestionGrupos'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261004192520_GestionGrupos', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    ALTER TABLE [AuditoriaSesiones] DROP CONSTRAINT [FK_AuditoriaSesiones_Usuarios_AS_UsuarioUSU_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    ALTER TABLE [Usuarios] DROP CONSTRAINT [FK_Usuarios_Personas_USU_PersonaPER_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    DROP INDEX [IX_Usuarios_USU_PersonaPER_ID] ON [Usuarios];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    DROP INDEX [IX_AuditoriaSesiones_AS_UsuarioUSU_ID] ON [AuditoriaSesiones];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    EXEC(N'UPDATE Usuarios SET PER_ID = USU_PersonaPER_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    EXEC(N'UPDATE AuditoriaSesiones SET AS_USU_ID = AS_UsuarioUSU_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    DECLARE @var11 nvarchar(max);
    SELECT @var11 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[AuditoriaSesiones]') AND [c].[name] = N'AS_UsuarioUSU_ID');
    IF @var11 IS NOT NULL EXEC(N'ALTER TABLE [AuditoriaSesiones] DROP CONSTRAINT ' + @var11 + ';');
    ALTER TABLE [AuditoriaSesiones] DROP COLUMN [AS_UsuarioUSU_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    DECLARE @var12 nvarchar(max);
    SELECT @var12 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Usuarios]') AND [c].[name] = N'USU_PersonaPER_ID');
    IF @var12 IS NOT NULL EXEC(N'ALTER TABLE [Usuarios] DROP CONSTRAINT ' + @var12 + ';');
    ALTER TABLE [Usuarios] DROP COLUMN [USU_PersonaPER_ID];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_Version] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    ALTER TABLE [Usuarios] ADD [USU_UltimoAcceso] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    UPDATE Usuarios SET USU_Mail = LTRIM(RTRIM(USU_Mail));
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN

    UPDATE u
    SET USU_Mail = LEFT('duplicado-' + CAST(u.USU_ID AS nvarchar(10)) + '-' + u.USU_Mail, 60)
    FROM Usuarios u
    WHERE EXISTS (SELECT 1 FROM Usuarios o WHERE o.USU_Mail = u.USU_Mail AND o.USU_ID < u.USU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN

    IF NOT EXISTS (SELECT 1 FROM Estados_Usuarios WHERE EST_USU_Nombre = N'Activo')
        INSERT INTO Estados_Usuarios (EST_USU_Nombre) VALUES (N'Activo');
    IF NOT EXISTS (SELECT 1 FROM Estados_Usuarios WHERE EST_USU_Nombre = N'Inactivo')
        INSERT INTO Estados_Usuarios (EST_USU_Nombre) VALUES (N'Inactivo');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    CREATE INDEX [IX_Usuarios_PER_ID] ON [Usuarios] ([PER_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Usuarios_USU_Mail] ON [Usuarios] ([USU_Mail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    CREATE INDEX [IX_AuditoriaSesiones_AS_USU_ID] ON [AuditoriaSesiones] ([AS_USU_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    ALTER TABLE [AuditoriaSesiones] ADD CONSTRAINT [FK_AuditoriaSesiones_Usuarios_AS_USU_ID] FOREIGN KEY ([AS_USU_ID]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    ALTER TABLE [Usuarios] ADD CONSTRAINT [FK_Usuarios_Personas_PER_ID] FOREIGN KEY ([PER_ID]) REFERENCES [Personas] ([PER_ID]) ON DELETE CASCADE;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261004193506_GestionUsuarios'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261004193506_GestionUsuarios', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    ALTER TABLE [Ventas] ADD [CAJ_ID] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE TABLE [Cajas] (
        [CAJ_ID] int NOT NULL IDENTITY,
        [CAJ_Estado] int NOT NULL,
        [CAJ_FechaApertura] datetime2 NOT NULL,
        [CAJ_UsuarioAperturaId] int NOT NULL,
        [CAJ_MontoInicial] decimal(18,2) NOT NULL,
        [CAJ_FechaCierre] datetime2 NULL,
        [CAJ_UsuarioCierreId] int NULL,
        [CAJ_CantidadVentas] int NULL,
        [CAJ_TotalVentas] decimal(18,2) NULL,
        [CAJ_EfectivoEsperado] decimal(18,2) NULL,
        [CAJ_EfectivoContado] decimal(18,2) NULL,
        [CAJ_Diferencia] decimal(18,2) NULL,
        [CAJ_Observaciones] nvarchar(500) NULL,
        CONSTRAINT [PK_Cajas] PRIMARY KEY ([CAJ_ID]),
        CONSTRAINT [CK_Cajas_Cierre] CHECK (([CAJ_Estado] = 0 AND [CAJ_FechaCierre] IS NULL AND [CAJ_UsuarioCierreId] IS NULL) OR ([CAJ_Estado] = 1 AND [CAJ_FechaCierre] IS NOT NULL AND [CAJ_UsuarioCierreId] IS NOT NULL AND [CAJ_EfectivoContado] IS NOT NULL)),
        CONSTRAINT [CK_Cajas_EfectivoContado] CHECK ([CAJ_EfectivoContado] IS NULL OR [CAJ_EfectivoContado] >= 0),
        CONSTRAINT [CK_Cajas_MontoInicial] CHECK ([CAJ_MontoInicial] >= 0),
        CONSTRAINT [FK_Cajas_Usuarios_CAJ_UsuarioAperturaId] FOREIGN KEY ([CAJ_UsuarioAperturaId]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Cajas_Usuarios_CAJ_UsuarioCierreId] FOREIGN KEY ([CAJ_UsuarioCierreId]) REFERENCES [Usuarios] ([USU_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE TABLE [CajaTotalesMedio] (
        [CTM_ID] int NOT NULL IDENTITY,
        [CAJ_ID] int NOT NULL,
        [MP_ID] int NOT NULL,
        [CTM_MedioPago] nvarchar(60) NOT NULL,
        [CTM_EsEfectivo] bit NOT NULL,
        [CTM_Cantidad] int NOT NULL,
        [CTM_Total] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_CajaTotalesMedio] PRIMARY KEY ([CTM_ID]),
        CONSTRAINT [FK_CajaTotalesMedio_Cajas_CAJ_ID] FOREIGN KEY ([CAJ_ID]) REFERENCES [Cajas] ([CAJ_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_CajaTotalesMedio_MetodosPago_MP_ID] FOREIGN KEY ([MP_ID]) REFERENCES [MetodosPago] ([MP_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE INDEX [IX_Ventas_CAJ_ID] ON [Ventas] ([CAJ_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE INDEX [IX_Cajas_CAJ_FechaApertura] ON [Cajas] ([CAJ_FechaApertura]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE INDEX [IX_Cajas_CAJ_UsuarioAperturaId] ON [Cajas] ([CAJ_UsuarioAperturaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE INDEX [IX_Cajas_CAJ_UsuarioCierreId] ON [Cajas] ([CAJ_UsuarioCierreId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_Cajas_UnaAbierta] ON [Cajas] ([CAJ_Estado]) WHERE [CAJ_Estado] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CajaTotalesMedio_CAJ_ID_MP_ID] ON [CajaTotalesMedio] ([CAJ_ID], [MP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    CREATE INDEX [IX_CajaTotalesMedio_MP_ID] ON [CajaTotalesMedio] ([MP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_Cajas_CAJ_ID] FOREIGN KEY ([CAJ_ID]) REFERENCES [Cajas] ([CAJ_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN

    DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'AbrirCaja')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'AbrirCaja', @form);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'CerrarCaja')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'CerrarCaja', @form);

    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT nueva.ACC_ID, ag.GruposGRU_ID
    FROM AccionGrupo ag
    JOIN Acciones vender ON vender.ACC_ID = ag.AccionesACC_ID AND vender.ACC_Nombre = N'RealizarVenta'
    CROSS JOIN Acciones nueva
    WHERE nueva.ACC_Nombre IN (N'AbrirCaja', N'CerrarCaja')
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo x WHERE x.AccionesACC_ID = nueva.ACC_ID AND x.GruposGRU_ID = ag.GruposGRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012190029_ControlCaja'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261012190029_ControlCaja', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013133909_PermisoHistorialCajas'
)
BEGIN

    DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'VerHistorialCajas')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'VerHistorialCajas', @form);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261013133909_PermisoHistorialCajas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261013133909_PermisoHistorialCajas', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118212441_AuditoriaYResguardo'
)
BEGIN
    CREATE TABLE [AuditoriaLibros] (
        [AUL_ID] int NOT NULL IDENTITY,
        [LIB_ID] int NOT NULL,
        [AUL_Fecha] datetime2 NOT NULL,
        [AUL_Usuario] nvarchar(100) NOT NULL,
        [AUL_Operacion] nvarchar(60) NOT NULL,
        [AUL_Campo] nvarchar(60) NOT NULL,
        [AUL_ValorAnterior] nvarchar(500) NULL,
        [AUL_ValorNuevo] nvarchar(500) NULL,
        [AUL_Lote] uniqueidentifier NOT NULL,
        [AUL_Referencia] nvarchar(100) NULL,
        CONSTRAINT [PK_AuditoriaLibros] PRIMARY KEY ([AUL_ID]),
        CONSTRAINT [FK_AuditoriaLibros_Libros_LIB_ID] FOREIGN KEY ([LIB_ID]) REFERENCES [Libros] ([LIB_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118212441_AuditoriaYResguardo'
)
BEGIN
    CREATE INDEX [IX_AuditoriaLibros_AUL_Fecha] ON [AuditoriaLibros] ([AUL_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118212441_AuditoriaYResguardo'
)
BEGIN
    CREATE INDEX [IX_AuditoriaLibros_LIB_ID_AUL_Fecha] ON [AuditoriaLibros] ([LIB_ID], [AUL_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118212441_AuditoriaYResguardo'
)
BEGIN

    DECLARE @mod int = (SELECT TOP 1 MOD_ID FROM Modulos WHERE MOD_Nombre = N'ModuloSeguridad');
    IF NOT EXISTS (SELECT 1 FROM Formularios WHERE FORM_Nombre = N'FrmAuditoria')
        INSERT INTO Formularios (FORM_Nombre, MOD_ID) VALUES (N'FrmAuditoria', @mod);
    IF NOT EXISTS (SELECT 1 FROM Formularios WHERE FORM_Nombre = N'FrmResguardo')
        INSERT INTO Formularios (FORM_Nombre, MOD_ID) VALUES (N'FrmResguardo', @mod);
    DECLARE @aud int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmAuditoria');
    DECLARE @res int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmResguardo');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'VerAuditoria')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'VerAuditoria', @aud);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'ExportarAuditoria')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'ExportarAuditoria', @aud);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RealizarResguardo')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'RealizarResguardo', @res);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RestaurarResguardo')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'RestaurarResguardo', @res);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261118212441_AuditoriaYResguardo'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261118212441_AuditoriaYResguardo', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119180000_CompletarPermisos'
)
BEGIN

    DECLARE @ventas int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'AnularVenta')        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'AnularVenta', @ventas);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'ExportarVentas')     INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'ExportarVentas', @ventas);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'AplicarDescuento')   INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'AplicarDescuento', @ventas);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'AjustarStock')       INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'AjustarStock', @inv);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'ExportarInventario') INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'ExportarInventario', @inv);

    DECLARE @admin int = (SELECT TOP 1 GRU_ID FROM Grupos WHERE GRU_Nombre = N'Administrador');
    IF @admin IS NOT NULL
        INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
        SELECT a.ACC_ID, @admin FROM Acciones a
        WHERE NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = @admin);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261119180000_CompletarPermisos'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261119180000_CompletarPermisos', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    ALTER TABLE [Ventas] ADD [CAJ_ReintegroID] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    ALTER TABLE [MetodosPago] ADD [MP_PorcentajeAjuste] decimal(5,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    ALTER TABLE [MetodosPago] ADD [MP_Tipo] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    ALTER TABLE [Cajas] ADD [CAJ_ReintegrosEfectivo] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    CREATE INDEX [IX_Ventas_CAJ_ReintegroID] ON [Ventas] ([CAJ_ReintegroID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    EXEC(N'ALTER TABLE [MetodosPago] ADD CONSTRAINT [CK_MetodosPago_Ajuste] CHECK ([MP_PorcentajeAjuste] BETWEEN -50 AND 50)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    ALTER TABLE [Ventas] ADD CONSTRAINT [FK_Ventas_Cajas_CAJ_ReintegroID] FOREIGN KEY ([CAJ_ReintegroID]) REFERENCES [Cajas] ([CAJ_ID]) ON DELETE NO ACTION;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN

    EXEC(N'UPDATE m SET MP_Tipo = v.Tipo, MP_PorcentajeAjuste = v.Ajuste
    FROM MetodosPago m
    JOIN (VALUES (N''EFECTIVO'', 1, 0), (N''TARJETA DE DEBITO'', 2, -5), (N''TARJETA DE DÉBITO'', 2, -5),
                 (N''TARJETA DE CREDITO'', 3, 10), (N''TARJETA DE CRÉDITO'', 3, 10), (N''TRANSFERENCIA'', 4, -2)) v(Nombre, Tipo, Ajuste)
      ON UPPER(LTRIM(RTRIM(m.MP_Nombre))) = v.Nombre;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN

    DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'GestionarMediosPago')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'GestionarMediosPago', @form);
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
    WHERE a.ACC_Nombre = N'GestionarMediosPago' AND g.GRU_Nombre = N'Administrador'
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221142223_VentasControlYMediosPago'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221142223_VentasControlYMediosPago', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221210345_MovimientosDeCaja'
)
BEGIN
    ALTER TABLE [Cajas] ADD [CAJ_EgresosEfectivo] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221210345_MovimientosDeCaja'
)
BEGIN
    ALTER TABLE [Cajas] ADD [CAJ_IngresosEfectivo] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221210345_MovimientosDeCaja'
)
BEGIN
    CREATE TABLE [MovimientosCaja] (
        [MCJ_ID] int NOT NULL IDENTITY,
        [CAJ_ID] int NOT NULL,
        [MCJ_Fecha] datetime2 NOT NULL,
        [MCJ_Tipo] int NOT NULL,
        [MCJ_Concepto] int NOT NULL,
        [MCJ_Importe] decimal(18,2) NOT NULL,
        [MCJ_Detalle] nvarchar(200) NULL,
        [MCJ_Usuario] nvarchar(60) NOT NULL,
        [MCJ_Anulado] bit NOT NULL,
        [MCJ_FechaAnulacion] datetime2 NULL,
        [MCJ_MotivoAnulacion] nvarchar(250) NULL,
        [MCJ_UsuarioAnulacion] nvarchar(60) NULL,
        CONSTRAINT [PK_MovimientosCaja] PRIMARY KEY ([MCJ_ID]),
        CONSTRAINT [CK_MovimientosCaja_Importe] CHECK ([MCJ_Importe] > 0),
        CONSTRAINT [FK_MovimientosCaja_Cajas_CAJ_ID] FOREIGN KEY ([CAJ_ID]) REFERENCES [Cajas] ([CAJ_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221210345_MovimientosDeCaja'
)
BEGIN
    CREATE INDEX [IX_MovimientosCaja_CAJ_ID] ON [MovimientosCaja] ([CAJ_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221210345_MovimientosDeCaja'
)
BEGIN

    DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RegistrarMovimientoCaja')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'RegistrarMovimientoCaja', @form);
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
    WHERE a.ACC_Nombre = N'RegistrarMovimientoCaja'
      AND (g.GRU_Nombre = N'Administrador' OR EXISTS (
            SELECT 1 FROM AccionGrupo cierre JOIN Acciones c ON c.ACC_ID = cierre.AccionesACC_ID
            WHERE cierre.GruposGRU_ID = g.GRU_ID AND c.ACC_Nombre = N'CerrarCaja'))
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221210345_MovimientosDeCaja'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221210345_MovimientosDeCaja', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    ALTER TABLE [Cajas] ADD [CAJ_DevolucionesEfectivo] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE TABLE [Devoluciones] (
        [DEV_ID] int NOT NULL IDENTITY,
        [VEN_ID] int NOT NULL,
        [CAJ_ID] int NOT NULL,
        [DEV_Fecha] datetime2 NOT NULL,
        [DEV_Usuario] nvarchar(100) NOT NULL,
        [DEV_Motivo] nvarchar(250) NOT NULL,
        [DEV_Subtotal] decimal(18,2) NOT NULL,
        [DEV_Total] decimal(18,2) NOT NULL,
        [DEV_IVA] decimal(18,2) NOT NULL,
        [DEV_Anulada] bit NOT NULL,
        [DEV_FechaAnulacion] datetime2 NULL,
        [DEV_MotivoAnulacion] nvarchar(250) NULL,
        [DEV_UsuarioAnulacion] nvarchar(100) NULL,
        CONSTRAINT [PK_Devoluciones] PRIMARY KEY ([DEV_ID]),
        CONSTRAINT [CK_Devoluciones_Total] CHECK ([DEV_Total] >= 0),
        CONSTRAINT [FK_Devoluciones_Cajas_CAJ_ID] FOREIGN KEY ([CAJ_ID]) REFERENCES [Cajas] ([CAJ_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Devoluciones_Ventas_VEN_ID] FOREIGN KEY ([VEN_ID]) REFERENCES [Ventas] ([VEN_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE TABLE [DetallesDevolucion] (
        [DDV_ID] int NOT NULL IDENTITY,
        [DEV_ID] int NOT NULL,
        [DV_ID] int NOT NULL,
        [DDV_Cantidad] int NOT NULL,
        [DDV_Danados] int NOT NULL,
        [DDV_Importe] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_DetallesDevolucion] PRIMARY KEY ([DDV_ID]),
        CONSTRAINT [CK_DetallesDevolucion_Cantidad] CHECK ([DDV_Cantidad] > 0 AND [DDV_Danados] BETWEEN 0 AND [DDV_Cantidad]),
        CONSTRAINT [FK_DetallesDevolucion_DetallesVenta_DV_ID] FOREIGN KEY ([DV_ID]) REFERENCES [DetallesVenta] ([DV_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DetallesDevolucion_Devoluciones_DEV_ID] FOREIGN KEY ([DEV_ID]) REFERENCES [Devoluciones] ([DEV_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE TABLE [ReintegrosDevolucion] (
        [RDV_ID] int NOT NULL IDENTITY,
        [DEV_ID] int NOT NULL,
        [PAG_ID] int NOT NULL,
        [RDV_Monto] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_ReintegrosDevolucion] PRIMARY KEY ([RDV_ID]),
        CONSTRAINT [CK_ReintegrosDevolucion_Monto] CHECK ([RDV_Monto] > 0),
        CONSTRAINT [FK_ReintegrosDevolucion_Devoluciones_DEV_ID] FOREIGN KEY ([DEV_ID]) REFERENCES [Devoluciones] ([DEV_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_ReintegrosDevolucion_PagosVenta_PAG_ID] FOREIGN KEY ([PAG_ID]) REFERENCES [PagosVenta] ([PAG_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_DetallesDevolucion_DEV_ID] ON [DetallesDevolucion] ([DEV_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_DetallesDevolucion_DV_ID] ON [DetallesDevolucion] ([DV_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_Devoluciones_CAJ_ID] ON [Devoluciones] ([CAJ_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_Devoluciones_DEV_Fecha] ON [Devoluciones] ([DEV_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_Devoluciones_VEN_ID] ON [Devoluciones] ([VEN_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_ReintegrosDevolucion_DEV_ID] ON [ReintegrosDevolucion] ([DEV_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    CREATE INDEX [IX_ReintegrosDevolucion_PAG_ID] ON [ReintegrosDevolucion] ([PAG_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN

    DECLARE @form int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RegistrarDevolucion')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'RegistrarDevolucion', @form);
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
    WHERE a.ACC_Nombre = N'RegistrarDevolucion'
      AND (g.GRU_Nombre = N'Administrador' OR EXISTS (
            SELECT 1 FROM AccionGrupo anular JOIN Acciones v ON v.ACC_ID = anular.AccionesACC_ID
            WHERE anular.GruposGRU_ID = g.GRU_ID AND v.ACC_Nombre = N'AnularVenta'))
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221221212_DevolucionesParciales'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261221221212_DevolucionesParciales', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222013300_PagosCombinados'
)
BEGIN
    DECLARE @var13 nvarchar(max);
    SELECT @var13 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Ventas]') AND [c].[name] = N'MP_ID');
    IF @var13 IS NOT NULL EXEC(N'ALTER TABLE [Ventas] DROP CONSTRAINT ' + @var13 + ';');
    ALTER TABLE [Ventas] ALTER COLUMN [MP_ID] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222013300_PagosCombinados'
)
BEGIN
    ALTER TABLE [PagosVenta] ADD [PAG_Ajuste] decimal(18,2) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222013300_PagosCombinados'
)
BEGIN
    EXEC(N'
                    UPDATE p SET PAG_Ajuste = v.VEN_AjusteMedioPago
                    FROM PagosVenta p JOIN Ventas v ON v.VEN_ID = p.VEN_ID;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222013300_PagosCombinados'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222013300_PagosCombinados', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    ALTER TABLE [Cajas] ADD [CAJ_CobrosEfectivo] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    ALTER TABLE [Cajas] ADD [CAJ_CobrosOtrosMedios] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    CREATE TABLE [CobrosCuenta] (
        [COB_ID] int NOT NULL IDENTITY,
        [CLI_ID] int NOT NULL,
        [CAJ_ID] int NOT NULL,
        [MP_ID] int NOT NULL,
        [COB_Importe] decimal(18,2) NOT NULL,
        [COB_SaldoPosterior] decimal(18,2) NOT NULL,
        [COB_Fecha] datetime2 NOT NULL,
        [COB_Usuario] nvarchar(60) NOT NULL,
        [COB_Observacion] nvarchar(200) NULL,
        [COB_Anulado] bit NOT NULL,
        [COB_FechaAnulacion] datetime2 NULL,
        [COB_MotivoAnulacion] nvarchar(250) NULL,
        [COB_UsuarioAnulacion] nvarchar(60) NULL,
        CONSTRAINT [PK_CobrosCuenta] PRIMARY KEY ([COB_ID]),
        CONSTRAINT [CK_CobrosCuenta_Importe] CHECK ([COB_Importe] > 0),
        CONSTRAINT [FK_CobrosCuenta_Cajas_CAJ_ID] FOREIGN KEY ([CAJ_ID]) REFERENCES [Cajas] ([CAJ_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CobrosCuenta_Clientes_CLI_ID] FOREIGN KEY ([CLI_ID]) REFERENCES [Clientes] ([CLI_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CobrosCuenta_MetodosPago_MP_ID] FOREIGN KEY ([MP_ID]) REFERENCES [MetodosPago] ([MP_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    CREATE INDEX [IX_CobrosCuenta_CAJ_ID] ON [CobrosCuenta] ([CAJ_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    CREATE INDEX [IX_CobrosCuenta_CLI_ID_COB_Fecha] ON [CobrosCuenta] ([CLI_ID], [COB_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    CREATE INDEX [IX_CobrosCuenta_MP_ID] ON [CobrosCuenta] ([MP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN

    INSERT INTO MetodosPago (MP_Nombre, MP_Estado, MP_Tipo, MP_PorcentajeAjuste)
    SELECT CASE WHEN EXISTS (SELECT 1 FROM MetodosPago WHERE LTRIM(RTRIM(MP_Nombre)) = N'Cuenta corriente')
                THEN N'Cuenta corriente (fiado)' ELSE N'Cuenta corriente' END, 0, 5, 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN

    DECLARE @ventas int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarVentas');
    DECLARE @clientes int = COALESCE((SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarClientes'), @ventas);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'VenderCuentaCorriente')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'VenderCuentaCorriente', @ventas);
    IF NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'CobrarCuentaCorriente')
        INSERT INTO Acciones (ACC_Nombre, FORM_ID) VALUES (N'CobrarCuentaCorriente', @clientes);
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID
    FROM (VALUES (N'VenderCuentaCorriente', N'RealizarVenta'), (N'CobrarCuentaCorriente', N'RegistrarMovimientoCaja')) AS n(Nueva, Base)
    JOIN Acciones a ON a.ACC_Nombre = n.Nueva
    CROSS JOIN Grupos g
    WHERE (g.GRU_Nombre = N'Administrador' OR EXISTS (
            SELECT 1 FROM AccionGrupo tiene JOIN Acciones v ON v.ACC_ID = tiene.AccionesACC_ID
            WHERE tiene.GruposGRU_ID = g.GRU_ID AND v.ACC_Nombre = n.Base))
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222141642_CuentaCorriente'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261222141642_CuentaCorriente', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223000205_OrdenesControles'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_FechaEnvioCorreo] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223000205_OrdenesControles'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_Version] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223000205_OrdenesControles'
)
BEGIN

    DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
    INSERT INTO Acciones (ACC_Nombre, FORM_ID)
    SELECT n.Nombre, @inv FROM (VALUES (N'GenerarOrdenReposicion'), (N'RegistrarRecepcionOrden'), (N'CancelarOrden')) AS n(Nombre)
    WHERE NOT EXISTS (SELECT 1 FROM Acciones a WHERE a.ACC_Nombre = n.Nombre);
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
    WHERE a.ACC_Nombre IN (N'GenerarOrdenReposicion', N'RegistrarRecepcionOrden', N'CancelarOrden') AND g.GRU_Nombre = N'Administrador'
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223000205_OrdenesControles'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223000205_OrdenesControles', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_MotivoCierre] nvarchar(250) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    CREATE TABLE [RecepcionesOrden] (
        [REC_ID] int NOT NULL IDENTITY,
        [OR_ID] int NOT NULL,
        [REC_Fecha] datetime2 NOT NULL,
        [REC_Usuario] nvarchar(100) NULL,
        [REC_Remito] nvarchar(30) NULL,
        CONSTRAINT [PK_RecepcionesOrden] PRIMARY KEY ([REC_ID]),
        CONSTRAINT [FK_RecepcionesOrden_OrdenesReposicion_OR_ID] FOREIGN KEY ([OR_ID]) REFERENCES [OrdenesReposicion] ([OR_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    CREATE TABLE [DetallesRecepcion] (
        [DRE_ID] int NOT NULL IDENTITY,
        [REC_ID] int NOT NULL,
        [DOR_ID] int NOT NULL,
        [DRE_Cantidad] int NOT NULL,
        [DRE_Costo] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_DetallesRecepcion] PRIMARY KEY ([DRE_ID]),
        CONSTRAINT [CK_DetallesRecepcion_Cantidad] CHECK ([DRE_Cantidad] > 0),
        CONSTRAINT [CK_DetallesRecepcion_Costo] CHECK ([DRE_Costo] >= 0),
        CONSTRAINT [FK_DetallesRecepcion_DetallesOrdenReposicion_DOR_ID] FOREIGN KEY ([DOR_ID]) REFERENCES [DetallesOrdenReposicion] ([DOR_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DetallesRecepcion_RecepcionesOrden_REC_ID] FOREIGN KEY ([REC_ID]) REFERENCES [RecepcionesOrden] ([REC_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    CREATE INDEX [IX_DetallesRecepcion_DOR_ID] ON [DetallesRecepcion] ([DOR_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    CREATE INDEX [IX_DetallesRecepcion_REC_ID] ON [DetallesRecepcion] ([REC_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    CREATE INDEX [IX_RecepcionesOrden_OR_ID] ON [RecepcionesOrden] ([OR_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    EXEC(N'
    UPDATE OrdenesReposicion SET OR_MotivoCierre = N''Cerrada con faltante (versión anterior)''
    WHERE OR_Estado = N''RECIBIDA'' AND EXISTS (SELECT 1 FROM DetallesOrdenReposicion d
        WHERE d.OR_ID = OrdenesReposicion.OR_ID AND ISNULL(d.DOR_CantidadRecibida, 0) < d.DOR_CantidadPedida);

    INSERT INTO RecepcionesOrden (OR_ID, REC_Fecha, REC_Usuario)
    SELECT o.OR_ID, ISNULL(o.OR_FechaRecepcion, o.OR_Fecha), o.OR_UsuarioRecepcion FROM OrdenesReposicion o
    WHERE EXISTS (SELECT 1 FROM DetallesOrdenReposicion d WHERE d.OR_ID = o.OR_ID AND d.DOR_CantidadRecibida > 0)
    ORDER BY ISNULL(o.OR_FechaRecepcion, o.OR_Fecha), o.OR_ID;

    INSERT INTO DetallesRecepcion (REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo)
    SELECT r.REC_ID, d.DOR_ID, d.DOR_CantidadRecibida, ISNULL(d.DOR_CostoRecibido, d.DOR_CostoUnitario)
    FROM DetallesOrdenReposicion d JOIN RecepcionesOrden r ON r.OR_ID = d.OR_ID
    WHERE d.DOR_CantidadRecibida > 0;

    -- Una entrega parcial que quedó como solicitada al volver a la versión anterior.
    UPDATE OrdenesReposicion SET OR_Estado = N''RECIBIDA_PARCIAL''
    WHERE OR_Estado = N''SOLICITADA'' AND EXISTS (SELECT 1 FROM RecepcionesOrden r WHERE r.OR_ID = OrdenesReposicion.OR_ID);

    IF (SELECT ISNULL(SUM(DOR_CantidadRecibida), 0) FROM DetallesOrdenReposicion) <> (SELECT ISNULL(SUM(DRE_Cantidad), 0) FROM DetallesRecepcion)
       OR (SELECT ISNULL(SUM(DOR_CantidadRecibida * ISNULL(DOR_CostoRecibido, DOR_CostoUnitario)), 0) FROM DetallesOrdenReposicion)
          <> (SELECT ISNULL(SUM(DRE_Cantidad * DRE_Costo), 0) FROM DetallesRecepcion)
        THROW 50000, N''Las recepciones copiadas no coinciden con las unidades o los montos originales: no se modificó nada.'', 1;

    ALTER TABLE DetallesOrdenReposicion DROP COLUMN DOR_CantidadRecibida, DOR_CostoRecibido;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223001027_OrdenesEntregasParciales'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223001027_OrdenesEntregasParciales', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223171104_AnularRecepciones'
)
BEGIN
    ALTER TABLE [RecepcionesOrden] ADD [REC_Anulada] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223171104_AnularRecepciones'
)
BEGIN
    ALTER TABLE [RecepcionesOrden] ADD [REC_FechaAnulacion] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223171104_AnularRecepciones'
)
BEGIN
    ALTER TABLE [RecepcionesOrden] ADD [REC_MotivoAnulacion] nvarchar(250) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223171104_AnularRecepciones'
)
BEGIN
    ALTER TABLE [RecepcionesOrden] ADD [REC_UsuarioAnulacion] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223171104_AnularRecepciones'
)
BEGIN

    DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
    INSERT INTO Acciones (ACC_Nombre, FORM_ID)
    SELECT N'AnularRecepcionOrden', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'AnularRecepcionOrden');
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
    WHERE a.ACC_Nombre = N'AnularRecepcionOrden' AND g.GRU_Nombre = N'Administrador'
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223171104_AnularRecepciones'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223171104_AnularRecepciones', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    ALTER TABLE [Proveedores] ADD [PROV_PlazoEntregaDias] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_FechaPrometida] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_FechaPrometidaOriginal] date NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_MotivoCambioFecha] nvarchar(250) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    ALTER TABLE [OrdenesReposicion] ADD [OR_UsuarioCambioFecha] nvarchar(100) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    EXEC(N'ALTER TABLE [Proveedores] ADD CONSTRAINT [CK_Proveedores_PlazoEntrega] CHECK ([PROV_PlazoEntregaDias] BETWEEN 1 AND 365)');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223175920_FechaPrometida'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223175920_FechaPrometida', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223185545_HistorialEnviosOrden'
)
BEGIN
    CREATE TABLE [EnviosOrden] (
        [ENV_ID] int NOT NULL IDENTITY,
        [OR_ID] int NOT NULL,
        [ENV_Fecha] datetime2 NOT NULL,
        [ENV_Tipo] nvarchar(10) NOT NULL,
        [ENV_Usuario] nvarchar(100) NULL,
        [ENV_Email] nvarchar(320) NULL,
        [ENV_Nota] nvarchar(500) NULL,
        CONSTRAINT [PK_EnviosOrden] PRIMARY KEY ([ENV_ID]),
        CONSTRAINT [CK_EnviosOrden_Tipo] CHECK ([ENV_Tipo] IN (N'PEDIDO', N'RECLAMO')),
        CONSTRAINT [FK_EnviosOrden_OrdenesReposicion_OR_ID] FOREIGN KEY ([OR_ID]) REFERENCES [OrdenesReposicion] ([OR_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223185545_HistorialEnviosOrden'
)
BEGIN
    CREATE INDEX [IX_EnviosOrden_OR_ID] ON [EnviosOrden] ([OR_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223185545_HistorialEnviosOrden'
)
BEGIN
    EXEC(N'INSERT INTO [EnviosOrden] ([OR_ID], [ENV_Fecha], [ENV_Tipo])
    SELECT [OR_ID], [OR_FechaEnvioCorreo], N''PEDIDO'' FROM [OrdenesReposicion] WHERE [OR_FechaEnvioCorreo] IS NOT NULL ORDER BY [OR_FechaEnvioCorreo], [OR_ID]');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223185545_HistorialEnviosOrden'
)
BEGIN
    DECLARE @var14 nvarchar(max);
    SELECT @var14 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[OrdenesReposicion]') AND [c].[name] = N'OR_FechaEnvioCorreo');
    IF @var14 IS NOT NULL EXEC(N'ALTER TABLE [OrdenesReposicion] DROP CONSTRAINT ' + @var14 + ';');
    ALTER TABLE [OrdenesReposicion] DROP COLUMN [OR_FechaEnvioCorreo];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223185545_HistorialEnviosOrden'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223185545_HistorialEnviosOrden', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223224529_ProveedorHabitual'
)
BEGIN
    ALTER TABLE [ProveedoresLibros] ADD [PL_Habitual] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223224529_ProveedorHabitual'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ProveedoresLibros_UnHabitual] ON [ProveedoresLibros] ([LIB_ID]) WHERE [PL_Habitual] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223224529_ProveedorHabitual'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261223224529_ProveedorHabitual', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    CREATE TABLE [DevolucionesProveedor] (
        [DPR_ID] int NOT NULL IDENTITY,
        [PROV_ID] int NOT NULL,
        [DPR_Fecha] datetime2 NOT NULL,
        [DPR_Usuario] nvarchar(100) NOT NULL,
        [DPR_Motivo] nvarchar(20) NOT NULL,
        [DPR_Observaciones] nvarchar(250) NULL,
        [DPR_Estado] nvarchar(20) NOT NULL,
        [DPR_FechaCierre] datetime2 NULL,
        [DPR_UsuarioCierre] nvarchar(100) NULL,
        [DPR_MotivoCierre] nvarchar(250) NULL,
        [DPR_NotaCredito] nvarchar(30) NULL,
        [DPR_ImporteAcreditado] decimal(18,2) NULL,
        [DPR_Reingreso] bit NOT NULL,
        CONSTRAINT [PK_DevolucionesProveedor] PRIMARY KEY ([DPR_ID]),
        CONSTRAINT [CK_DevolucionesProveedor_Credito] CHECK (([DPR_Estado] = N'ACREDITADA' AND [DPR_NotaCredito] IS NOT NULL AND [DPR_ImporteAcreditado] IS NOT NULL AND [DPR_ImporteAcreditado] > 0) OR ([DPR_Estado] <> N'ACREDITADA' AND [DPR_NotaCredito] IS NULL AND [DPR_ImporteAcreditado] IS NULL)),
        CONSTRAINT [CK_DevolucionesProveedor_Estado] CHECK ([DPR_Estado] IN (N'PENDIENTE', N'REPUESTA', N'ACREDITADA', N'RECHAZADA', N'ANULADA')),
        CONSTRAINT [CK_DevolucionesProveedor_Motivo] CHECK ([DPR_Motivo] IN (N'FALLADO', N'EQUIVOCADO', N'SIN_VENDER')),
        CONSTRAINT [FK_DevolucionesProveedor_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    CREATE TABLE [DetallesDevolucionProveedor] (
        [DDP_ID] int NOT NULL IDENTITY,
        [DPR_ID] int NOT NULL,
        [DRE_ID] int NOT NULL,
        [DDP_Cantidad] int NOT NULL,
        CONSTRAINT [PK_DetallesDevolucionProveedor] PRIMARY KEY ([DDP_ID]),
        CONSTRAINT [CK_DetallesDevolucionProveedor_Cantidad] CHECK ([DDP_Cantidad] > 0),
        CONSTRAINT [FK_DetallesDevolucionProveedor_DetallesRecepcion_DRE_ID] FOREIGN KEY ([DRE_ID]) REFERENCES [DetallesRecepcion] ([DRE_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DetallesDevolucionProveedor_DevolucionesProveedor_DPR_ID] FOREIGN KEY ([DPR_ID]) REFERENCES [DevolucionesProveedor] ([DPR_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_DetallesDevolucionProveedor_DPR_ID_DRE_ID] ON [DetallesDevolucionProveedor] ([DPR_ID], [DRE_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    CREATE INDEX [IX_DetallesDevolucionProveedor_DRE_ID] ON [DetallesDevolucionProveedor] ([DRE_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    CREATE INDEX [IX_DevolucionesProveedor_DPR_Estado] ON [DevolucionesProveedor] ([DPR_Estado]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    CREATE INDEX [IX_DevolucionesProveedor_PROV_ID] ON [DevolucionesProveedor] ([PROV_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN

    DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
    INSERT INTO Acciones (ACC_Nombre, FORM_ID)
    SELECT N'DevolverProveedor', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'DevolverProveedor');
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT nueva.ACC_ID, ag.GruposGRU_ID
    FROM Acciones nueva CROSS JOIN Acciones recibir INNER JOIN AccionGrupo ag ON ag.AccionesACC_ID = recibir.ACC_ID
    WHERE nueva.ACC_Nombre = N'DevolverProveedor' AND recibir.ACC_Nombre = N'RegistrarRecepcionOrden'
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ya WHERE ya.AccionesACC_ID = nueva.ACC_ID AND ya.GruposGRU_ID = ag.GruposGRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224003058_DevolucionesProveedor'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224003058_DevolucionesProveedor', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    ALTER TABLE [RecepcionesOrden] ADD [REC_PreviaAFacturas] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    CREATE TABLE [FacturasProveedor] (
        [FAP_ID] int NOT NULL IDENTITY,
        [PROV_ID] int NOT NULL,
        [FAP_Numero] nvarchar(20) NOT NULL,
        [FAP_Fecha] date NOT NULL,
        [FAP_Vencimiento] date NULL,
        [FAP_Total] decimal(18,2) NOT NULL,
        [FAP_OtrosImportes] decimal(18,2) NOT NULL,
        [FAP_Observaciones] nvarchar(250) NULL,
        [FAP_FechaRegistro] datetime2 NOT NULL,
        [FAP_Usuario] nvarchar(100) NOT NULL,
        [FAP_Anulada] bit NOT NULL,
        [FAP_FechaAnulacion] datetime2 NULL,
        [FAP_UsuarioAnulacion] nvarchar(100) NULL,
        [FAP_MotivoAnulacion] nvarchar(250) NULL,
        CONSTRAINT [PK_FacturasProveedor] PRIMARY KEY ([FAP_ID]),
        CONSTRAINT [CK_FacturasProveedor_Total] CHECK ([FAP_Total] > 0),
        CONSTRAINT [CK_FacturasProveedor_Vencimiento] CHECK ([FAP_Vencimiento] IS NULL OR [FAP_Vencimiento] >= [FAP_Fecha]),
        CONSTRAINT [FK_FacturasProveedor_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    CREATE TABLE [EntregasFacturadas] (
        [EFA_ID] int NOT NULL IDENTITY,
        [FAP_ID] int NOT NULL,
        [REC_ID] int NOT NULL,
        CONSTRAINT [PK_EntregasFacturadas] PRIMARY KEY ([EFA_ID]),
        CONSTRAINT [FK_EntregasFacturadas_FacturasProveedor_FAP_ID] FOREIGN KEY ([FAP_ID]) REFERENCES [FacturasProveedor] ([FAP_ID]) ON DELETE CASCADE,
        CONSTRAINT [FK_EntregasFacturadas_RecepcionesOrden_REC_ID] FOREIGN KEY ([REC_ID]) REFERENCES [RecepcionesOrden] ([REC_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_EntregasFacturadas_FAP_ID_REC_ID] ON [EntregasFacturadas] ([FAP_ID], [REC_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    CREATE INDEX [IX_EntregasFacturadas_REC_ID] ON [EntregasFacturadas] ([REC_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_FacturasProveedor_PROV_ID_FAP_Numero] ON [FacturasProveedor] ([PROV_ID], [FAP_Numero]) WHERE [FAP_Anulada] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    EXEC(N'UPDATE RecepcionesOrden SET REC_PreviaAFacturas = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN

    DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
    INSERT INTO Acciones (ACC_Nombre, FORM_ID)
    SELECT N'RegistrarFacturaProveedor', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'RegistrarFacturaProveedor');
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT nueva.ACC_ID, ag.GruposGRU_ID
    FROM Acciones nueva CROSS JOIN Acciones recibir INNER JOIN AccionGrupo ag ON ag.AccionesACC_ID = recibir.ACC_ID
    WHERE nueva.ACC_Nombre = N'RegistrarFacturaProveedor' AND recibir.ACC_Nombre = N'RegistrarRecepcionOrden'
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ya WHERE ya.AccionesACC_ID = nueva.ACC_ID AND ya.GruposGRU_ID = ag.GruposGRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224134615_FacturasProveedor'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224134615_FacturasProveedor', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE TABLE [NotasCreditoProveedor] (
        [NCP_ID] int NOT NULL IDENTITY,
        [PROV_ID] int NOT NULL,
        [DPR_ID] int NULL,
        [NCP_Numero] nvarchar(30) NOT NULL,
        [NCP_Fecha] date NOT NULL,
        [NCP_Importe] decimal(18,2) NOT NULL,
        [NCP_Motivo] nvarchar(250) NULL,
        [NCP_FechaRegistro] datetime2 NOT NULL,
        [NCP_Usuario] nvarchar(100) NOT NULL,
        [NCP_Anulada] bit NOT NULL,
        [NCP_FechaAnulacion] datetime2 NULL,
        [NCP_UsuarioAnulacion] nvarchar(100) NULL,
        [NCP_MotivoAnulacion] nvarchar(250) NULL,
        CONSTRAINT [PK_NotasCreditoProveedor] PRIMARY KEY ([NCP_ID]),
        CONSTRAINT [CK_NotasCreditoProveedor_Importe] CHECK ([NCP_Importe] > 0),
        CONSTRAINT [FK_NotasCreditoProveedor_DevolucionesProveedor_DPR_ID] FOREIGN KEY ([DPR_ID]) REFERENCES [DevolucionesProveedor] ([DPR_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_NotasCreditoProveedor_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE TABLE [PagosProveedor] (
        [PAP_ID] int NOT NULL IDENTITY,
        [PROV_ID] int NOT NULL,
        [PAP_Fecha] date NOT NULL,
        [PAP_Medio] int NULL,
        [PAP_Importe] decimal(18,2) NOT NULL,
        [PAP_Referencia] nvarchar(60) NULL,
        [MCJ_ID] int NULL,
        [PAP_FechaRegistro] datetime2 NOT NULL,
        [PAP_Usuario] nvarchar(100) NOT NULL,
        [PAP_Anulado] bit NOT NULL,
        [PAP_FechaAnulacion] datetime2 NULL,
        [PAP_UsuarioAnulacion] nvarchar(100) NULL,
        [PAP_MotivoAnulacion] nvarchar(250) NULL,
        CONSTRAINT [PK_PagosProveedor] PRIMARY KEY ([PAP_ID]),
        CONSTRAINT [CK_PagosProveedor_Caja] CHECK (([PAP_Medio] = 1 AND [MCJ_ID] IS NOT NULL) OR (ISNULL([PAP_Medio], 0) <> 1 AND [MCJ_ID] IS NULL)),
        CONSTRAINT [CK_PagosProveedor_Medio] CHECK (([PAP_Importe] = 0 AND [PAP_Medio] IS NULL) OR ([PAP_Importe] > 0 AND [PAP_Medio] IS NOT NULL)),
        CONSTRAINT [FK_PagosProveedor_MovimientosCaja_MCJ_ID] FOREIGN KEY ([MCJ_ID]) REFERENCES [MovimientosCaja] ([MCJ_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PagosProveedor_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE TABLE [CreditosPago] (
        [CRP_ID] int NOT NULL IDENTITY,
        [PAP_ID] int NOT NULL,
        [NCP_ID] int NOT NULL,
        [CRP_Importe] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_CreditosPago] PRIMARY KEY ([CRP_ID]),
        CONSTRAINT [CK_CreditosPago_Importe] CHECK ([CRP_Importe] > 0),
        CONSTRAINT [FK_CreditosPago_NotasCreditoProveedor_NCP_ID] FOREIGN KEY ([NCP_ID]) REFERENCES [NotasCreditoProveedor] ([NCP_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CreditosPago_PagosProveedor_PAP_ID] FOREIGN KEY ([PAP_ID]) REFERENCES [PagosProveedor] ([PAP_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE TABLE [PagosFactura] (
        [PFA_ID] int NOT NULL IDENTITY,
        [PAP_ID] int NOT NULL,
        [FAP_ID] int NOT NULL,
        [PFA_Importe] decimal(18,2) NOT NULL,
        CONSTRAINT [PK_PagosFactura] PRIMARY KEY ([PFA_ID]),
        CONSTRAINT [CK_PagosFactura_Importe] CHECK ([PFA_Importe] > 0),
        CONSTRAINT [FK_PagosFactura_FacturasProveedor_FAP_ID] FOREIGN KEY ([FAP_ID]) REFERENCES [FacturasProveedor] ([FAP_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_PagosFactura_PagosProveedor_PAP_ID] FOREIGN KEY ([PAP_ID]) REFERENCES [PagosProveedor] ([PAP_ID]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE INDEX [IX_CreditosPago_NCP_ID] ON [CreditosPago] ([NCP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_CreditosPago_PAP_ID_NCP_ID] ON [CreditosPago] ([PAP_ID], [NCP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NotasCreditoProveedor_DPR_ID] ON [NotasCreditoProveedor] ([DPR_ID]) WHERE [DPR_ID] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_NotasCreditoProveedor_PROV_ID_NCP_Numero] ON [NotasCreditoProveedor] ([PROV_ID], [NCP_Numero]) WHERE [NCP_Anulada] = 0 AND [DPR_ID] IS NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE INDEX [IX_PagosFactura_FAP_ID] ON [PagosFactura] ([FAP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PagosFactura_PAP_ID_FAP_ID] ON [PagosFactura] ([PAP_ID], [FAP_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PagosProveedor_MCJ_ID] ON [PagosProveedor] ([MCJ_ID]) WHERE [MCJ_ID] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    CREATE INDEX [IX_PagosProveedor_PROV_ID] ON [PagosProveedor] ([PROV_ID]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN

    INSERT INTO NotasCreditoProveedor (PROV_ID, DPR_ID, NCP_Numero, NCP_Fecha, NCP_Importe, NCP_FechaRegistro, NCP_Usuario, NCP_Anulada)
    SELECT PROV_ID, DPR_ID, DPR_NotaCredito, COALESCE(DPR_FechaCierre, DPR_Fecha), DPR_ImporteAcreditado, COALESCE(DPR_FechaCierre, DPR_Fecha), COALESCE(DPR_UsuarioCierre, DPR_Usuario), 0
    FROM DevolucionesProveedor WHERE DPR_Estado = N'ACREDITADA' AND DPR_NotaCredito IS NOT NULL AND DPR_ImporteAcreditado > 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN

    DECLARE @inv int = (SELECT TOP 1 FORM_ID FROM Formularios WHERE FORM_Nombre = N'FrmGestionarInventario');
    INSERT INTO Acciones (ACC_Nombre, FORM_ID)
    SELECT N'PagarProveedor', @inv WHERE NOT EXISTS (SELECT 1 FROM Acciones WHERE ACC_Nombre = N'PagarProveedor');
    INSERT INTO AccionGrupo (AccionesACC_ID, GruposGRU_ID)
    SELECT a.ACC_ID, g.GRU_ID FROM Acciones a CROSS JOIN Grupos g
    WHERE a.ACC_Nombre = N'PagarProveedor' AND g.GRU_Nombre = N'Administrador'
      AND NOT EXISTS (SELECT 1 FROM AccionGrupo ag WHERE ag.AccionesACC_ID = a.ACC_ID AND ag.GruposGRU_ID = g.GRU_ID);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224143635_PagosProveedor'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224143635_PagosProveedor', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224155940_PreciosAlRecibir'
)
BEGIN
    ALTER TABLE [DetallesRecepcion] ADD [DRE_CostoAnterior] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224155940_PreciosAlRecibir'
)
BEGIN
    ALTER TABLE [DetallesRecepcion] ADD [DRE_PrecioAnterior] decimal(18,2) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224155940_PreciosAlRecibir'
)
BEGIN
    EXEC(N'ALTER TABLE [DetallesRecepcion] ADD CONSTRAINT [CK_DetallesRecepcion_Anteriores] CHECK (([DRE_CostoAnterior] IS NULL AND [DRE_PrecioAnterior] IS NULL) OR ([DRE_CostoAnterior] IS NOT NULL AND [DRE_PrecioAnterior] IS NOT NULL))');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224155940_PreciosAlRecibir'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224155940_PreciosAlRecibir', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181816_AuditoriaFichas'
)
BEGIN
    CREATE TABLE [AuditoriaFichas] (
        [AUF_ID] int NOT NULL IDENTITY,
        [CLI_ID] int NULL,
        [PROV_ID] int NULL,
        [AUF_Fecha] datetime2 NOT NULL,
        [AUF_Usuario] nvarchar(100) NOT NULL,
        [AUF_Operacion] nvarchar(60) NOT NULL,
        [AUF_Campo] nvarchar(60) NOT NULL,
        [AUF_ValorAnterior] nvarchar(500) NULL,
        [AUF_ValorNuevo] nvarchar(500) NULL,
        [AUF_Lote] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AuditoriaFichas] PRIMARY KEY ([AUF_ID]),
        CONSTRAINT [CK_AuditoriaFichas_Ficha] CHECK (([CLI_ID] IS NOT NULL AND [PROV_ID] IS NULL) OR ([CLI_ID] IS NULL AND [PROV_ID] IS NOT NULL)),
        CONSTRAINT [FK_AuditoriaFichas_Clientes_CLI_ID] FOREIGN KEY ([CLI_ID]) REFERENCES [Clientes] ([CLI_ID]) ON DELETE NO ACTION,
        CONSTRAINT [FK_AuditoriaFichas_Proveedores_PROV_ID] FOREIGN KEY ([PROV_ID]) REFERENCES [Proveedores] ([PROV_ID]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181816_AuditoriaFichas'
)
BEGIN
    CREATE INDEX [IX_AuditoriaFichas_AUF_Fecha] ON [AuditoriaFichas] ([AUF_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181816_AuditoriaFichas'
)
BEGIN
    CREATE INDEX [IX_AuditoriaFichas_CLI_ID_AUF_Fecha] ON [AuditoriaFichas] ([CLI_ID], [AUF_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181816_AuditoriaFichas'
)
BEGIN
    CREATE INDEX [IX_AuditoriaFichas_PROV_ID_AUF_Fecha] ON [AuditoriaFichas] ([PROV_ID], [AUF_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224181816_AuditoriaFichas'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224181816_AuditoriaFichas', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224202510_AuditoriaPermisos'
)
BEGIN
    CREATE TABLE [AuditoriaPermisos] (
        [AUP_ID] int NOT NULL IDENTITY,
        [AUP_Tipo] nvarchar(20) NOT NULL,
        [AUP_RegistroId] int NOT NULL,
        [AUP_Nombre] nvarchar(60) NOT NULL,
        [AUP_Fecha] datetime2 NOT NULL,
        [AUP_Usuario] nvarchar(100) NOT NULL,
        [AUP_Operacion] nvarchar(60) NOT NULL,
        [AUP_Campo] nvarchar(60) NOT NULL,
        [AUP_ElementoId] int NULL,
        [AUP_ValorAnterior] nvarchar(500) NULL,
        [AUP_ValorNuevo] nvarchar(500) NULL,
        [AUP_Lote] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_AuditoriaPermisos] PRIMARY KEY ([AUP_ID]),
        CONSTRAINT [CK_AuditoriaPermisos_Tipo] CHECK ([AUP_Tipo] IN (N'Usuario', N'Grupo'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224202510_AuditoriaPermisos'
)
BEGIN
    CREATE INDEX [IX_AuditoriaPermisos_AUP_Fecha] ON [AuditoriaPermisos] ([AUP_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224202510_AuditoriaPermisos'
)
BEGIN
    CREATE INDEX [IX_AuditoriaPermisos_AUP_Tipo_AUP_RegistroId_AUP_Fecha] ON [AuditoriaPermisos] ([AUP_Tipo], [AUP_RegistroId], [AUP_Fecha]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224202510_AuditoriaPermisos'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224202510_AuditoriaPermisos', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224212124_AuditoriaEventosPendientes'
)
BEGIN
    ALTER TABLE [AuditoriaSeguridad] ADD [AUD_Codigo] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224212124_AuditoriaEventosPendientes'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_AuditoriaSeguridad_AUD_Codigo] ON [AuditoriaSeguridad] ([AUD_Codigo]) WHERE [AUD_Codigo] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224212124_AuditoriaEventosPendientes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261224212124_AuditoriaEventosPendientes', N'10.0.8');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225155840_AuditoriaSellos'
)
BEGIN
    CREATE TABLE [SellosAuditoria] (
        [SEL_ID] int NOT NULL,
        [SEL_Tabla] nvarchar(40) NOT NULL,
        [SEL_RegistroId] int NOT NULL,
        [SEL_Fecha] datetime2 NOT NULL,
        [SEL_Huella] binary(32) NOT NULL,
        [SEL_Codigo] binary(32) NOT NULL,
        CONSTRAINT [PK_SellosAuditoria] PRIMARY KEY ([SEL_ID])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225155840_AuditoriaSellos'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SellosAuditoria_SEL_Tabla_SEL_RegistroId] ON [SellosAuditoria] ([SEL_Tabla], [SEL_RegistroId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225155840_AuditoriaSellos'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261225155840_AuditoriaSellos', N'10.0.8');
END;

COMMIT;
GO

