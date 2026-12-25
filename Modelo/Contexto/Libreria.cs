using Microsoft.EntityFrameworkCore;    
using Microsoft.EntityFrameworkCore.SqlServer;
using Modelo.Seguridad;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection.Emit;
using System.Text;

namespace Modelo.Contexto
{
    public class Libreria : DbContext
    {
        // Sin instancia global: cada operación crea y descarta su propio contexto
        // (`using var db = new Libreria();`). DbContext no es thread-safe y su ChangeTracker crece sin límite.
        public  Libreria() { }
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            var connectionString = ConfigurationHelper.GetConnectionString("DefaultConnection");
            optionsBuilder.UseSqlServer(connectionString);

        }

        public virtual DbSet<Accion> Acciones { get; set; }
        public virtual DbSet<Estado_Grupo> Estados_Grupos { get; set; }
        public virtual DbSet<Estado_Usuario> Estados_Usuarios { get; set; }
        public virtual DbSet<Formulario> Formularios { get; set; }
        public virtual DbSet<Grupo> Grupos { get; set; }
        public virtual DbSet<Modulo> Modulos { get; set; }
        public virtual DbSet<Persona> Personas { get; set; }
        public virtual DbSet<Usuario> Usuarios { get; set; }
        public virtual DbSet<AuditoriaSesion> AuditoriaSesiones { get; set; }
        public virtual DbSet<Cliente> Clientes { get; set; }
        public virtual DbSet<Libro> Libros { get; set; }
        public virtual DbSet<Genero> Generos { get; set; }
        public virtual DbSet<Proveedor> Proveedores { get; set; }
        public virtual DbSet<Venta> Ventas { get; set; }
        public virtual DbSet<DetalleVenta> DetallesVenta { get; set; }
        public virtual DbSet<MetodoPago> MetodosPago { get; set; }
        public virtual DbSet<ProveedorLibro> ProveedoresLibros {  get; set; }
        public virtual DbSet<OrdenReposicion> OrdenesReposicion { get; set; }
        public virtual DbSet<PagoVenta> PagosVenta { get; set; }
        public virtual DbSet<DetalleOrdenReposicion> DetallesOrdenReposicion { get; set; }

        public virtual DbSet<RecepcionOrden> RecepcionesOrden { get; set; }
        public virtual DbSet<EnvioOrden> EnviosOrden { get; set; }
        public virtual DbSet<DevolucionProveedor> DevolucionesProveedor { get; set; }
        public virtual DbSet<DetalleDevolucionProveedor> DetallesDevolucionProveedor { get; set; }
        public virtual DbSet<FacturaProveedor> FacturasProveedor { get; set; }
        public virtual DbSet<EntregaFacturada> EntregasFacturadas { get; set; }
        public virtual DbSet<PagoProveedor> PagosProveedor { get; set; }
        public virtual DbSet<PagoFactura> PagosFactura { get; set; }
        public virtual DbSet<NotaCreditoProveedor> NotasCreditoProveedor { get; set; }
        public virtual DbSet<CreditoPago> CreditosPago { get; set; }

        public virtual DbSet<DetalleRecepcion> DetallesRecepcion { get; set; }
        public virtual DbSet<MovimientoStock> MovimientosStock { get; set; }
        public virtual DbSet<AuditoriaSeguridad> AuditoriaSeguridad { get; set; }
        public virtual DbSet<Caja> Cajas { get; set; }
        public virtual DbSet<CajaTotalMedio> CajaTotalesMedio { get; set; }
        public virtual DbSet<MovimientoCaja> MovimientosCaja { get; set; }
        public virtual DbSet<CobroCuenta> CobrosCuenta { get; set; }
        public virtual DbSet<Devolucion> Devoluciones { get; set; }
        public virtual DbSet<DetalleDevolucion> DetallesDevolucion { get; set; }
        public virtual DbSet<ReintegroDevolucion> ReintegrosDevolucion { get; set; }
        public virtual DbSet<AuditoriaLibro> AuditoriaLibros { get; set; }
        public virtual DbSet<AuditoriaFicha> AuditoriaFichas { get; set; }
        public virtual DbSet<AuditoriaPermiso> AuditoriaPermisos { get; set; }
        public virtual DbSet<SelloAuditoria> SellosAuditoria { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // El login busca por nombre de usuario: tiene que ser único.
            modelBuilder.Entity<Usuario>()
                .HasIndex(u => u.USU_Nombre)
                .IsUnique();

            modelBuilder.Entity<Usuario>()
                .HasIndex(u => u.USU_Mail)
                .IsUnique();

            // Usuarios: PER_ID es la FK real hacia Persona (antes EF usaba la columna sombra USU_PersonaPER_ID).
            modelBuilder.Entity<Usuario>()
                .HasOne(u => u.USU_Persona)
                .WithMany(p => p.Usuarios)
                .HasForeignKey(u => u.PER_ID);

            // Borrar un usuario no puede borrar su historial de sesiones (antes era Cascade). AS_USU_ID es la FK
            // real (antes se guardaba aparte de la columna sombra AS_UsuarioUSU_ID, con el mismo valor).
            modelBuilder.Entity<AuditoriaSesion>()
                .HasOne(a => a.AS_Usuario)
                .WithMany()
                .HasForeignKey(a => a.AS_USU_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AuditoriaSeguridad>()
                .HasIndex(a => a.AUD_Fecha);

            // Un evento en espera no se carga dos veces.
            modelBuilder.Entity<AuditoriaSeguridad>()
                .HasIndex(a => a.AUD_Codigo)
                .IsUnique();

            // El nombre del grupo es único: además de evitar duplicados, impide que otro grupo se llame
            // "Administrador" y herede el acceso total que PermisoService le da a ese nombre.
            modelBuilder.Entity<Grupo>()
                .HasIndex(g => g.GRU_Nombre)
                .IsUnique();

            // Clientes y proveedores: PER_ID es la FK real hacia Persona (antes EF usaba columnas sombra).
            modelBuilder.Entity<Cliente>()
                .HasOne(c => c.CLI_Persona)
                .WithMany(p => p.Clientes)
                .HasForeignKey(c => c.PER_ID);

            modelBuilder.Entity<Cliente>()
                .HasIndex(c => c.CLI_Documento)
                .IsUnique()
                .HasFilter("[CLI_Documento] IS NOT NULL");

            modelBuilder.Entity<Proveedor>()
                .ToTable(t => t.HasCheckConstraint("CK_Proveedores_PlazoEntrega", "[PROV_PlazoEntregaDias] BETWEEN 1 AND 365"));

            modelBuilder.Entity<Proveedor>()
                .HasOne(p => p.PER_Proveedor)
                .WithMany(p => p.Profesores)
                .HasForeignKey(p => p.PER_ID);

            modelBuilder.Entity<Proveedor>()
                .HasIndex(p => p.PROV_CUIT)
                .IsUnique()
                .HasFilter("[PROV_CUIT] IS NOT NULL");

            // Búsqueda por código de barras en el punto de venta.
            modelBuilder.Entity<Libro>()
                .HasIndex(l => l.LIB_ISBN)
                .IsUnique()
                .HasFilter("[LIB_ISBN] IS NOT NULL");   // único sólo entre los libros que tienen ISBN

            // Los pagos pertenecen a la venta (cascada); el medio de pago es un maestro (Restrict).
            modelBuilder.Entity<PagoVenta>()
                .HasOne(p => p.PAG_Venta)
                .WithMany(v => v.VEN_Pagos)
                .HasForeignKey(p => p.VEN_ID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PagoVenta>()
                .HasOne(p => p.PAG_MetodoPago)
                .WithMany()
                .HasForeignKey(p => p.MP_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ProveedorLibro>()
            .HasKey(pl => new { pl.PROV_ID, pl.LIB_ID });

            modelBuilder.Entity<ProveedorLibro>()
                .HasOne(pl => pl.PL_Proveedor)
                .WithMany(p => p.PROV_Libros)
                .HasForeignKey(pl => pl.PROV_ID);

            modelBuilder.Entity<ProveedorLibro>()
                .HasOne(pl => pl.PL_Libro)
                .WithMany(l => l.LIB_Proveedores)
                .HasForeignKey(pl => pl.LIB_ID);

            // Un solo proveedor habitual por libro, aunque dos puestos lo elijan a la vez.
            modelBuilder.Entity<ProveedorLibro>().HasIndex(pl => pl.LIB_ID);
            modelBuilder.Entity<ProveedorLibro>()
                .HasIndex(pl => pl.LIB_ID, "UX_ProveedoresLibros_UnHabitual")
                .IsUnique()
                .HasFilter("[PL_Habitual] = 1");

            // ── Control de caja ──────────────────────────────────────────────────────────
            modelBuilder.Entity<Caja>(caja =>
            {
                caja.HasOne(c => c.CAJ_UsuarioApertura)
                    .WithMany()
                    .HasForeignKey(c => c.CAJ_UsuarioAperturaId)
                    .OnDelete(DeleteBehavior.Restrict);

                caja.HasOne(c => c.CAJ_UsuarioCierre)
                    .WithMany()
                    .HasForeignKey(c => c.CAJ_UsuarioCierreId)
                    .OnDelete(DeleteBehavior.Restrict);

                // Nunca más de una caja abierta: lo garantiza la base aunque dos puestos abran a la vez.
                caja.HasIndex(c => c.CAJ_Estado)
                    .IsUnique()
                    .HasFilter("[CAJ_Estado] = 0")
                    .HasDatabaseName("UX_Cajas_UnaAbierta");

                caja.HasIndex(c => c.CAJ_FechaApertura);

                caja.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_Cajas_MontoInicial", "[CAJ_MontoInicial] >= 0");
                    t.HasCheckConstraint("CK_Cajas_EfectivoContado", "[CAJ_EfectivoContado] IS NULL OR [CAJ_EfectivoContado] >= 0");
                    // Abierta: sin datos de cierre. Cerrada: con fecha, usuario y efectivo contado.
                    t.HasCheckConstraint("CK_Cajas_Cierre",
                        "([CAJ_Estado] = 0 AND [CAJ_FechaCierre] IS NULL AND [CAJ_UsuarioCierreId] IS NULL) OR " +
                        "([CAJ_Estado] = 1 AND [CAJ_FechaCierre] IS NOT NULL AND [CAJ_UsuarioCierreId] IS NOT NULL AND [CAJ_EfectivoContado] IS NOT NULL)");
                });
            });

            modelBuilder.Entity<CajaTotalMedio>(total =>
            {
                total.HasOne(t => t.CTM_Caja)
                    .WithMany(c => c.CAJ_TotalesPorMedio)
                    .HasForeignKey(t => t.CAJ_ID)
                    .OnDelete(DeleteBehavior.Cascade);

                total.HasOne(t => t.CTM_MetodoPago)
                    .WithMany()
                    .HasForeignKey(t => t.MP_ID)
                    .OnDelete(DeleteBehavior.Restrict);

                total.HasIndex(t => new { t.CAJ_ID, t.MP_ID }).IsUnique();
            });

            modelBuilder.Entity<MovimientoCaja>(movimiento =>
            {
                movimiento.HasOne(m => m.MCJ_Caja)
                    .WithMany()
                    .HasForeignKey(m => m.CAJ_ID)
                    .OnDelete(DeleteBehavior.Restrict);

                movimiento.ToTable(t => t.HasCheckConstraint("CK_MovimientosCaja_Importe", "[MCJ_Importe] > 0"));
            });

            // Nada cae en cascada: un cliente, una caja o un medio con cobros no se pueden borrar.
            modelBuilder.Entity<CobroCuenta>(cobro =>
            {
                cobro.HasOne(c => c.COB_Cliente).WithMany().HasForeignKey(c => c.CLI_ID).OnDelete(DeleteBehavior.Restrict);
                cobro.HasOne(c => c.COB_Caja).WithMany().HasForeignKey(c => c.CAJ_ID).OnDelete(DeleteBehavior.Restrict);
                cobro.HasOne(c => c.COB_MetodoPago).WithMany().HasForeignKey(c => c.MP_ID).OnDelete(DeleteBehavior.Restrict);
                cobro.HasIndex(c => new { c.CLI_ID, c.COB_Fecha });
                cobro.ToTable(t => t.HasCheckConstraint("CK_CobrosCuenta_Importe", "[COB_Importe] > 0"));
            });

            // ── Devoluciones ─────────────────────────────────────────────────────────────
            // Sólo los detalles y reintegros caen con su devolución; una venta devuelta no se puede borrar.
            modelBuilder.Entity<Devolucion>(devolucion =>
            {
                devolucion.HasOne(d => d.DEV_Venta)
                    .WithMany(v => v.VEN_Devoluciones)
                    .HasForeignKey(d => d.VEN_ID)
                    .OnDelete(DeleteBehavior.Restrict);

                devolucion.HasOne(d => d.DEV_Caja)
                    .WithMany()
                    .HasForeignKey(d => d.CAJ_ID)
                    .OnDelete(DeleteBehavior.Restrict);

                devolucion.HasIndex(d => d.DEV_Fecha);
                devolucion.ToTable(t => t.HasCheckConstraint("CK_Devoluciones_Total", "[DEV_Total] >= 0"));
            });

            modelBuilder.Entity<DetalleDevolucion>(detalle =>
            {
                detalle.HasOne(d => d.DDV_Devolucion)
                    .WithMany(d => d.DEV_Detalles)
                    .HasForeignKey(d => d.DEV_ID)
                    .OnDelete(DeleteBehavior.Cascade);

                detalle.HasOne(d => d.DDV_DetalleVenta)
                    .WithMany()
                    .HasForeignKey(d => d.DV_ID)
                    .OnDelete(DeleteBehavior.Restrict);

                detalle.ToTable(t => t.HasCheckConstraint("CK_DetallesDevolucion_Cantidad",
                    "[DDV_Cantidad] > 0 AND [DDV_Danados] BETWEEN 0 AND [DDV_Cantidad]"));
            });

            modelBuilder.Entity<ReintegroDevolucion>(reintegro =>
            {
                reintegro.HasOne(r => r.RDV_Devolucion)
                    .WithMany(d => d.DEV_Reintegros)
                    .HasForeignKey(r => r.DEV_ID)
                    .OnDelete(DeleteBehavior.Cascade);

                reintegro.HasOne(r => r.RDV_Pago)
                    .WithMany()
                    .HasForeignKey(r => r.PAG_ID)
                    .OnDelete(DeleteBehavior.Restrict);

                reintegro.ToTable(t => t.HasCheckConstraint("CK_ReintegrosDevolucion_Monto", "[RDV_Monto] > 0"));
            });

            // Una caja con ventas no se puede borrar (el historial de ventas manda).
            modelBuilder.Entity<Venta>()
                .HasOne(v => v.VEN_Caja)
                .WithMany(c => c.CAJ_Ventas)
                .HasForeignKey(v => v.CAJ_ID)
                .OnDelete(DeleteBehavior.Restrict);

            // Caja que pagó el reintegro de una venta anulada (ver FacadeVentas.AnularVentaAsync).
            modelBuilder.Entity<Venta>()
                .HasOne(v => v.VEN_CajaReintegro)
                .WithMany()
                .HasForeignKey(v => v.CAJ_ReintegroID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MetodoPago>().ToTable(t =>
                t.HasCheckConstraint("CK_MetodosPago_Ajuste", "[MP_PorcentajeAjuste] BETWEEN -50 AND 50"));

            // Las propiedades CLI_ID, MP_ID, VEN_ID, LIB_ID y GEN_ID no siguen la convención de nombres de EF
            // (<Navegación><PK>), así que hay que declararlas como FK explícitamente; si no, EF crea columnas sombra.
            // Borrado: Restrict en todo lo que apunta a datos maestros, para que eliminar un cliente, libro,
            // método de pago o género nunca arrastre ventas del historial. Sólo los detalles cascadean con su venta.
            modelBuilder.Entity<Venta>()
                .HasOne(v => v.VEN_Cliente)
                .WithMany()
                .HasForeignKey(v => v.CLI_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Venta>()
                .HasOne(v => v.VEN_MetodoPago)
                .WithMany()
                .HasForeignKey(v => v.MP_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<DetalleVenta>()
                .HasOne(d => d.DV_Venta)
                .WithMany(v => v.VEN_Detalles)
                .HasForeignKey(d => d.VEN_ID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DetalleVenta>()
                .HasOne(d => d.DV_Libro)
                .WithMany()
                .HasForeignKey(d => d.LIB_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Libro>()
                .HasOne(l => l.LIB_Genero)
                .WithMany(g => g.GEN_Libros)
                .HasForeignKey(l => l.GEN_ID)
                .OnDelete(DeleteBehavior.Restrict);

            // Órdenes de reposición: el proveedor y los libros son maestros (Restrict);
            // los detalles pertenecen a la orden (cascada).
            modelBuilder.Entity<OrdenReposicion>()
                .HasOne(o => o.OR_Proveedor)
                .WithMany()
                .HasForeignKey(o => o.OR_PROV_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OrdenReposicion>()
                .HasIndex(o => o.OR_Estado);

            modelBuilder.Entity<DetalleOrdenReposicion>()
                .HasOne(d => d.DOR_Orden)
                .WithMany(o => o.OR_Detalles)
                .HasForeignKey(d => d.OR_ID)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<DetalleOrdenReposicion>()
                .HasOne(d => d.DOR_Libro)
                .WithMany()
                .HasForeignKey(d => d.LIB_ID)
                .OnDelete(DeleteBehavior.Restrict);

            // Entregas: una orden o un ítem con mercadería recibida no se borra.
            modelBuilder.Entity<RecepcionOrden>()
                .HasOne(r => r.REC_Orden)
                .WithMany(o => o.OR_Recepciones)
                .HasForeignKey(r => r.OR_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<EnvioOrden>(envio =>
            {
                envio.HasOne(e => e.ENV_Orden).WithMany(o => o.OR_Envios).HasForeignKey(e => e.OR_ID).OnDelete(DeleteBehavior.Cascade);
                envio.ToTable(t => t.HasCheckConstraint("CK_EnviosOrden_Tipo", "[ENV_Tipo] IN (N'PEDIDO', N'RECLAMO')"));
            });

            modelBuilder.Entity<DetalleRecepcion>(detalle =>
            {
                detalle.HasOne(d => d.DRE_Recepcion).WithMany(r => r.REC_Detalles).HasForeignKey(d => d.REC_ID).OnDelete(DeleteBehavior.Cascade);
                detalle.HasOne(d => d.DRE_Item).WithMany(i => i.DOR_Recepciones).HasForeignKey(d => d.DOR_ID).OnDelete(DeleteBehavior.Restrict);
                detalle.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_DetallesRecepcion_Cantidad", "[DRE_Cantidad] > 0");
                    t.HasCheckConstraint("CK_DetallesRecepcion_Costo", "[DRE_Costo] >= 0");
                    t.HasCheckConstraint("CK_DetallesRecepcion_Anteriores",
                        "([DRE_CostoAnterior] IS NULL AND [DRE_PrecioAnterior] IS NULL) OR ([DRE_CostoAnterior] IS NOT NULL AND [DRE_PrecioAnterior] IS NOT NULL)");
                });
            });

            // Devoluciones a proveedores: salen de renglones de entregas, que no se borran mientras tengan alguna.
            modelBuilder.Entity<DevolucionProveedor>(devolucion =>
            {
                devolucion.HasOne(d => d.DPR_Proveedor).WithMany().HasForeignKey(d => d.PROV_ID).OnDelete(DeleteBehavior.Restrict);
                devolucion.HasIndex(d => d.DPR_Estado);
                devolucion.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_DevolucionesProveedor_Motivo", "[DPR_Motivo] IN (N'FALLADO', N'EQUIVOCADO', N'SIN_VENDER')");
                    t.HasCheckConstraint("CK_DevolucionesProveedor_Estado",
                        "[DPR_Estado] IN (N'PENDIENTE', N'REPUESTA', N'ACREDITADA', N'RECHAZADA', N'ANULADA')");
                    t.HasCheckConstraint("CK_DevolucionesProveedor_Credito",
                        "([DPR_Estado] = N'ACREDITADA' AND [DPR_NotaCredito] IS NOT NULL AND [DPR_ImporteAcreditado] IS NOT NULL AND [DPR_ImporteAcreditado] > 0) " +
                        "OR ([DPR_Estado] <> N'ACREDITADA' AND [DPR_NotaCredito] IS NULL AND [DPR_ImporteAcreditado] IS NULL)");
                });
            });

            modelBuilder.Entity<DetalleDevolucionProveedor>(detalle =>
            {
                detalle.HasOne(d => d.DDP_Devolucion).WithMany(d => d.DPR_Detalles).HasForeignKey(d => d.DPR_ID).OnDelete(DeleteBehavior.Cascade);
                detalle.HasOne(d => d.DDP_Recibido).WithMany(r => r.DRE_Devoluciones).HasForeignKey(d => d.DRE_ID).OnDelete(DeleteBehavior.Restrict);
                detalle.HasIndex(d => new { d.DPR_ID, d.DRE_ID }).IsUnique();
                detalle.ToTable(t => t.HasCheckConstraint("CK_DetallesDevolucionProveedor_Cantidad", "[DDP_Cantidad] > 0"));
            });

            // Facturas de proveedores: cubren entregas enteras, que no se borran mientras tengan alguna.
            modelBuilder.Entity<FacturaProveedor>(factura =>
            {
                factura.HasOne(f => f.FAP_Proveedor).WithMany().HasForeignKey(f => f.PROV_ID).OnDelete(DeleteBehavior.Restrict);
                factura.HasIndex(f => new { f.PROV_ID, f.FAP_Numero }).IsUnique().HasFilter("[FAP_Anulada] = 0");
                factura.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_FacturasProveedor_Total", "[FAP_Total] > 0");
                    t.HasCheckConstraint("CK_FacturasProveedor_Vencimiento", "[FAP_Vencimiento] IS NULL OR [FAP_Vencimiento] >= [FAP_Fecha]");
                });
            });

            modelBuilder.Entity<EntregaFacturada>(entrega =>
            {
                entrega.HasOne(e => e.EFA_Factura).WithMany(f => f.FAP_Entregas).HasForeignKey(e => e.FAP_ID).OnDelete(DeleteBehavior.Cascade);
                entrega.HasOne(e => e.EFA_Recepcion).WithMany(r => r.REC_Facturas).HasForeignKey(e => e.REC_ID).OnDelete(DeleteBehavior.Restrict);
                entrega.HasIndex(e => new { e.FAP_ID, e.REC_ID }).IsUnique();
            });

            // Pagos a proveedores: con dinero lleva medio, y sólo en efectivo tiene su egreso de caja.
            modelBuilder.Entity<PagoProveedor>(pago =>
            {
                pago.HasOne(p => p.PAP_Proveedor).WithMany().HasForeignKey(p => p.PROV_ID).OnDelete(DeleteBehavior.Restrict);
                pago.HasOne(p => p.PAP_MovimientoCaja).WithOne().HasForeignKey<PagoProveedor>(p => p.MCJ_ID).OnDelete(DeleteBehavior.Restrict);
                pago.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_PagosProveedor_Medio", "([PAP_Importe] = 0 AND [PAP_Medio] IS NULL) OR ([PAP_Importe] > 0 AND [PAP_Medio] IS NOT NULL)");
                    t.HasCheckConstraint("CK_PagosProveedor_Caja", "([PAP_Medio] = 1 AND [MCJ_ID] IS NOT NULL) OR (ISNULL([PAP_Medio], 0) <> 1 AND [MCJ_ID] IS NULL)");
                });
            });

            modelBuilder.Entity<PagoFactura>(parte =>
            {
                parte.HasOne(p => p.PFA_Pago).WithMany(p => p.PAP_Facturas).HasForeignKey(p => p.PAP_ID).OnDelete(DeleteBehavior.Cascade);
                parte.HasOne(p => p.PFA_Factura).WithMany(f => f.FAP_Pagos).HasForeignKey(p => p.FAP_ID).OnDelete(DeleteBehavior.Restrict);
                parte.HasIndex(p => new { p.PAP_ID, p.FAP_ID }).IsUnique();
                parte.ToTable(t => t.HasCheckConstraint("CK_PagosFactura_Importe", "[PFA_Importe] > 0"));
            });

            // Una misma nota puede acreditar varias devoluciones; las que se cargan aparte no repiten el número.
            modelBuilder.Entity<NotaCreditoProveedor>(nota =>
            {
                nota.HasOne(n => n.NCP_Proveedor).WithMany().HasForeignKey(n => n.PROV_ID).OnDelete(DeleteBehavior.Restrict);
                nota.HasOne(n => n.NCP_Devolucion).WithOne().HasForeignKey<NotaCreditoProveedor>(n => n.DPR_ID).OnDelete(DeleteBehavior.Restrict);
                nota.HasIndex(n => new { n.PROV_ID, n.NCP_Numero }).IsUnique().HasFilter("[NCP_Anulada] = 0 AND [DPR_ID] IS NULL");
                nota.ToTable(t => t.HasCheckConstraint("CK_NotasCreditoProveedor_Importe", "[NCP_Importe] > 0"));
            });

            modelBuilder.Entity<CreditoPago>(uso =>
            {
                uso.HasOne(u => u.CRP_Pago).WithMany(p => p.PAP_Creditos).HasForeignKey(u => u.PAP_ID).OnDelete(DeleteBehavior.Cascade);
                uso.HasOne(u => u.CRP_Nota).WithMany(n => n.NCP_Usos).HasForeignKey(u => u.NCP_ID).OnDelete(DeleteBehavior.Restrict);
                uso.HasIndex(u => new { u.PAP_ID, u.NCP_ID }).IsUnique();
                uso.ToTable(t => t.HasCheckConstraint("CK_CreditosPago_Importe", "[CRP_Importe] > 0"));
            });

            // Historial de stock: nunca se borra junto con el libro.
            modelBuilder.Entity<MovimientoStock>()
                .HasOne(m => m.MOV_Libro)
                .WithMany()
                .HasForeignKey(m => m.LIB_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<MovimientoStock>()
                .HasIndex(m => new { m.LIB_ID, m.MOV_Fecha });

            // Trazabilidad de libros: no se borra con el libro (los libros tienen baja lógica igual).
            modelBuilder.Entity<AuditoriaLibro>()
                .HasOne(a => a.AUL_Libro)
                .WithMany()
                .HasForeignKey(a => a.LIB_ID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<AuditoriaLibro>()
                .HasIndex(a => new { a.LIB_ID, a.AUL_Fecha });

            modelBuilder.Entity<AuditoriaLibro>()
                .HasIndex(a => a.AUL_Fecha);

            // Trazabilidad de clientes y proveedores: cada fila es de uno solo de los dos.
            modelBuilder.Entity<AuditoriaFicha>(f =>
            {
                f.ToTable(t => t.HasCheckConstraint("CK_AuditoriaFichas_Ficha",
                    "([CLI_ID] IS NOT NULL AND [PROV_ID] IS NULL) OR ([CLI_ID] IS NULL AND [PROV_ID] IS NOT NULL)"));
                f.HasOne(a => a.AUF_Cliente).WithMany().HasForeignKey(a => a.CLI_ID).OnDelete(DeleteBehavior.Restrict);
                f.HasOne(a => a.AUF_Proveedor).WithMany().HasForeignKey(a => a.PROV_ID).OnDelete(DeleteBehavior.Restrict);
                f.HasIndex(a => new { a.CLI_ID, a.AUF_Fecha });
                f.HasIndex(a => new { a.PROV_ID, a.AUF_Fecha });
                f.HasIndex(a => a.AUF_Fecha);
            });

            // Trazabilidad de usuarios y grupos: sin FK, para que el historial de un grupo quede cuando se lo elimina.
            modelBuilder.Entity<AuditoriaPermiso>(p =>
            {
                p.ToTable(t => t.HasCheckConstraint("CK_AuditoriaPermisos_Tipo", "[AUP_Tipo] IN (N'Usuario', N'Grupo')"));
                p.HasIndex(a => new { a.AUP_Tipo, a.AUP_RegistroId, a.AUP_Fecha });
                p.HasIndex(a => a.AUP_Fecha);
            });

            // Un sello por registro. Sin FK: si se borra el registro, el sello tiene que quedar para delatarlo.
            modelBuilder.Entity<SelloAuditoria>(s =>
            {
                s.HasIndex(x => new { x.SEL_Tabla, x.SEL_RegistroId }).IsUnique();
                s.Property(x => x.SEL_Huella).HasColumnType("binary(32)");
                s.Property(x => x.SEL_Codigo).HasColumnType("binary(32)");
            });
        }
    }

}
