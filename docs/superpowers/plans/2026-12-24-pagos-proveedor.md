# Pagos y saldo de proveedores: plan

**Diseño:** [pagos-proveedor-design](../specs/2026-12-24-pagos-proveedor-design.md). Cada paso empieza por sus pruebas.

- [x] **Modelo.** `PagoProveedor` (`Repartir(total, pendientes)`, `Anular`), `PagoFactura`, `NotaCreditoProveedor` (`Anular`), `CreditoPago`, sus DTO,
  y `ConceptosCaja.De` sin "Pago a proveedor". Pruebas: `Pruebas/PagoProveedorTests.cs`, `ConceptosCajaTests.cs`, `AvisosReposicionTests.cs`.
- [x] **Migración.** Tablas, notas de lo ya acreditado, permiso a Administrador; no se vuelve atrás con pagos o notas cargadas a mano.
  Actualizar los dos scripts. Prueba: `MigracionTests`.
- [x] **Servicio.** `CuentaProveedorService`: cuentas, movimientos, datos para pagar, registrar pago y nota, anular ambos. Cambian
  `DevolucionProveedorService` (crea la nota), `FacturaProveedorService` (falta pagar, no anula con pagos), `MovimientosCajaService` (no
  registra ni anula pagos a proveedor) y `AvisosInicioService`. Pruebas: `Pruebas.Integracion/CuentaProveedorTests.cs`.
- [x] **Pantallas.** `PanelCuentasProveedor`, `FrmPagoProveedor`, `DlgNotaCredito`, la columna en Facturas y el destino del aviso.
- [x] **Cierre.** Todas las pruebas, recorrido en una base descartable, revisión de los cambios y documentación (`CU-07`, `SEGURIDAD`,
  `Entrega-Final`, `CU-05`, `CU-06`).

**Atención en la revisión:** pagar lo mismo desde dos puestos; anular la factura o la nota mientras se paga; cerrar la caja mientras se
paga en efectivo; una nota mayor que la deuda; centavos al repartir.
