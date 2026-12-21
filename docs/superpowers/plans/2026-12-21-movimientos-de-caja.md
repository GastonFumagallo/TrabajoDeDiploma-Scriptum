# Ingresos y egresos de caja — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** registrar los ingresos y egresos de efectivo del turno y reflejarlos en el arqueo.

**Architecture:** una entidad `MovimientoCaja` y un `MovimientosCajaService` que bloquea la caja con el mismo método
que ventas y cierre. `CajaService.TotalizarAsync` suma los movimientos, así que el arqueo, el cierre y el saldo que
usa la anulación de ventas salen de un único cálculo.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-21-movimientos-de-caja-design.md`

## Global Constraints

- Importe > 0, `decimal(18,2)`, tope `CajaService.MontoMaximo`. Detalle ≤ 200. Motivo de anulación de 5 a 250.
- Orden de bloqueo: caja → resto. Siempre con `CajaService.BloquearCajaAbiertaAsync`.
- Las cajas cerradas no cambian. Los totales nuevos admiten null y se leen como 0.
- Ninguna prueba escribe en `Libreria`; las de integración exigen una base terminada en `_Pruebas`.
- Nunca `dotnet ef migrations remove -f` ni `migrations add --no-build`.
- Aplicar la migración en `Libreria` requiere resguardo y visto bueno del usuario. No es parte de este plan.
- No tocar `.docx`, PDF, `entrega/` ni archivos sin seguimiento. No commitear `Vista/appsettings.local.json`.

## Review Focus

1. **Doble clic en Guardar**: un solo movimiento (Tarea 3).
2. **La caja se cerró y se abrió otra con la pantalla abierta**: se rechaza, no va a la caja nueva (Tarea 2).
3. **Egreso y anulación de venta simultáneos por el mismo efectivo**: sólo uno gana, nunca saldo negativo (Tarea 2).
4. **Cierre mientras se registra un movimiento**: entra en el arqueo o se rechaza (Tarea 2).
5. **Caja cerrada antes de la migración**: el historial muestra 0 y el mismo esperado (Tarea 1).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Modelo/MovimientoCaja.cs` (nuevo) | Entidad, enums, conceptos y DTOs |
| `Modelo/Caja.cs`, `Modelo/CajaDTOs.cs`, `Modelo/Contexto/Libreria.cs` | Totales, arqueo y mapeo |
| `Controladora/MovimientosCajaService.cs` (nuevo) | Registrar, anular y listar |
| `Controladora/CajaService.cs` | Arqueo, cierre, saldo e historial |
| `Vista/ControlCaja/FrmMovimientosCaja.*`, `FrmMovimientoCaja.*` (nuevos) | Lista y alta |
| `Vista/FrmGestionarVentas.*`, `FrmCierreCaja.*`, `FrmHistorialCajas.*` | Botón y totales |

---

### Task 1: Modelo, migración y arqueo

**Files:** Create `Modelo/MovimientoCaja.cs`, migración `MovimientosDeCaja`, `Pruebas/ConceptosCajaTests.cs`,
`Pruebas.Integracion/MovimientosCajaTests.cs`. Modify `Modelo/Caja.cs`, `Modelo/CajaDTOs.cs`,
`Modelo/Contexto/Libreria.cs`, `Controladora/CajaService.cs`, `Pruebas.Integracion/{BaseDePruebas,MigracionTests}.cs`,
`scripts/crear-base-de-datos.sql`.

**Interfaces — Produces:**
- `enum TipoMovimientoCaja { Ingreso = 1, Egreso = 2 }`
- `enum ConceptoMovimientoCaja { Cambio = 1, Aporte = 2, OtroIngreso = 3, Retiro = 11, Gasto = 12, PagoProveedor = 13, OtroEgreso = 14 }`
- `MovimientoCaja`: `MCJ_ID`, `CAJ_ID`, `MCJ_Caja`, `MCJ_Fecha`, `MCJ_Tipo`, `MCJ_Concepto`, `MCJ_Importe`,
  `MCJ_Detalle?`, `MCJ_Usuario`, `MCJ_Anulado`, `MCJ_FechaAnulacion?`, `MCJ_MotivoAnulacion?`, `MCJ_UsuarioAnulacion?`
- `static class ConceptosCaja`: `Tipo(concepto)`, `Describir(concepto)`, `ExigeDetalle(concepto)`, `De(tipo)`
- `Caja.CAJ_IngresosEfectivo`, `Caja.CAJ_EgresosEfectivo : decimal?`
- `ArqueoCajaDTO` y `CajaHistorialDTO`: `IngresosEfectivo`, `EgresosEfectivo : decimal`

- [ ] **Step 1: Pruebas**

```csharp
// ConceptosCajaTests
CadaConceptoTieneTipoYDescripcion    // todos los valores del enum
SoloCambioYRetiroNoExigenDetalle
// MovimientosCajaTests (insertando filas directamente)
ElArqueoSumaIngresosYRestaEgresos    // fondo 20.000 + venta 10.000 + 5.000 − 3.000 → Esperado 32.000
LosAnuladosNoSuman
ElCierreGuardaLosTotales             // CAJ_IngresosEfectivo 5.000, CAJ_EgresosEfectivo 3.000; el historial devuelve lo mismo
CajaVieja_TotalesNull_SeLeenComoCero
UnEgresoDejaSinFondosAUnReintegro    // AnularVentaAsync → "efectivo suficiente"
// MigracionTests
DaElPermisoAQuienCierraLaCaja        // Administrador y el grupo con CerrarCaja lo reciben; uno sin CerrarCaja, no
```

- [ ] **Step 2: Verificar que fallan** — no compila: falta `MovimientoCaja`.
- [ ] **Step 3: Implementar modelo y mapeo.** FK a `Cajas` con `Restrict`, índice por `CAJ_ID`, CHECK
  `CK_MovimientosCaja_Importe` (`MCJ_Importe > 0`).
- [ ] **Step 4: Implementar el arqueo.** `TotalizarAsync` devuelve un `record` privado en lugar de la tupla, con
  `EfectivoEsperado(montoInicial)` como única fórmula para la vista previa, el cierre y `EfectivoDisponibleAsync`.
- [ ] **Step 5: Crear la migración** y agregar el permiso `RegistrarMovimientoCaja` a Administrador y a los grupos con
  `CerrarCaja`. `Down` lo quita. El SQL que use columnas nuevas va en `EXEC`.
- [ ] **Step 6: Regenerar el script** con `dotnet ef migrations script --idempotent`. El diff sólo debe agregar líneas.
- [ ] **Step 7: Verificar** — `Pruebas` y `Pruebas.Integracion` en PASS.
- [ ] **Step 8: Commit** — `Movimientos de caja en el modelo y en el arqueo`

### Task 2: Servicio

**Files:** Create `Controladora/MovimientosCajaService.cs`. Test `Pruebas.Integracion/MovimientosCajaTests.cs`.

**Interfaces**
- Consumes: Tarea 1, `CajaService.BloquearCajaAbiertaAsync`, `CajaService.EfectivoDisponibleAsync`.
- Produces:
  - `const string MovimientosCajaService.Permiso = "RegistrarMovimientoCaja"`
  - `record NuevoMovimientoCaja(int CajaId, ConceptoMovimientoCaja Concepto, decimal Importe, string? Detalle)`
  - `Task<int> RegistrarAsync(NuevoMovimientoCaja m, CancellationToken ct = default)`
  - `Task AnularAsync(int movimientoId, string motivo, CancellationToken ct = default)`
  - `Task<MovimientosCajaDTO> ObtenerAsync(int cajaId, CancellationToken ct = default)` con
    `EfectivoDisponible` y `Movimientos : IReadOnlyList<MovimientoCajaDTO>`

- [ ] **Step 1: Pruebas**

```csharp
Registrar_GuardaUsuarioDeLaSesionYTipoDelConcepto
SinPermisoOSinSesion_SeDeniega           // registrar y anular; no queda nada guardado
ImporteInvalido_SeRechaza                // 0, −1, 1,005 y mayor al máximo → ValidacionException "Importe"
DetalleFaltanteOLargo_SeRechaza          // gasto sin detalle; 201 caracteres → "Detalle"
EgresoMayorAlEfectivo_SeRechaza          // fondo 1.000: 1.000,01 no; 1.000 sí → disponible 0
CajaCerradaUOtraCajaAbierta_SeRechaza    // cerrar la 1, abrir la 2, registrar contra la 1 → nada en la 2
Anular_ConservaElMovimientoYDevuelveElSaldo
AnularDosVeces_SeRechaza
AnularIngresoYaGastado_SeRechaza         // fondo 0, ingreso 1.000, egreso 1.000 → anular el ingreso falla
AnularDeCajaCerrada_SeRechaza
DosEgresosALaVez_SoloUnoGana             // fondo 1.000, dos de 1.000 → un éxito, disponible 0
EgresoYAnulacionDeVentaALaVez_NuncaQuedaNegativo
CerrarDuranteUnMovimiento_NoQuedaAfuera  // 5 vueltas, como en AnulacionYCajaTests
```

- [ ] **Step 2: Verificar que fallan.**
- [ ] **Step 3: Implementar.** Los errores de regla son `ReglaNegocioException`:
  - *"La caja #N ya no está abierta. Actualizá la pantalla."*
  - *"En la caja hay $X. No se puede registrar un egreso mayor."*
  - *"No se puede anular: ese efectivo ya salió de la caja."*
  - *"El movimiento ya estaba anulado."*
- [ ] **Step 4: Verificar** — `Pruebas.Integracion` tres veces seguidas en PASS, por las concurrentes.
- [ ] **Step 5: Commit** — `Registrar y anular movimientos de caja`

### Task 3: Pantallas

**Files:** Create `Vista/ControlCaja/FrmMovimientosCaja.*` y `FrmMovimientoCaja.*`. Modify
`Vista/FrmGestionarVentas.*`, `Vista/ControlCaja/FrmCierreCaja.*`, `Vista/ControlCaja/FrmHistorialCajas.*`.

**Interfaces — Consumes:** Tarea 2, `ArqueoCajaDTO.IngresosEfectivo/EgresosEfectivo`.

- [ ] **Step 1: Alta** (`FrmMovimientoCaja(int cajaId, TipoMovimientoCaja tipo, decimal disponible)`): concepto, importe
  y detalle, con `ValidadorFormulario`. Una bandera `ocupado` evita el doble envío y el cierre a mitad de guardado,
  como en `FrmMetodosPago`.
- [ ] **Step 2: Lista** (`FrmMovimientosCaja(int cajaId)`): se recarga después de cada cambio. Anular pide motivo y
  confirmación. Los anulados van en gris y tachados, con el motivo en el tooltip.
- [ ] **Step 3: Ventas:** botón en (912, 6), y `lblCaja` pasa a (1038, 6) con 247 px de ancho.
- [ ] **Step 4: Cierre:** fila "Ingresos / egresos de caja" en y=296; lo de abajo y el formulario crecen 26 px.
  `Resumir` agrega la línea si hubo movimientos. El título del esperado pasa a "Efectivo esperado en caja".
- [ ] **Step 5: Historial:** totales junto a los reintegros y un botón "Ver movimientos" que abre la lista en sólo
  lectura. El servicio admite `VerHistorialCajas` para consultar cajas cerradas.
- [ ] **Step 6: Revisar** con capturas contra una base descartable `_Pruebas`: alta, saldo insuficiente, anulación,
  cierre, historial, usuario sin permiso y doble clic.
- [ ] **Step 7: Commit** — `Pantallas de ingresos y egresos de caja`

### Task 4: Documentación y verificación

- [ ] **Step 1:** `docs/Entrega-Final-SCRIPTUM.md`: quitar la exclusión, ampliar RF10, sumar la inclusión y la pantalla
  6. `docs/diagramadeclases.puml`: `MovimientoCaja` y sus enums. `docs/SEGURIDAD.md`: el permiso nuevo.
  `docs/CU-01-registrar-venta.md`: observación 2, que hoy dice que no existe una entidad de movimientos de caja.
- [ ] **Step 2:** `dotnet build LIBRERÍA.slnx` con 0 errores y las dos suites en PASS.
- [ ] **Step 3:** confirmar que `Libreria` no tiene `MovimientosDeCaja` en `__EFMigrationsHistory`.
- [ ] **Step 4: Commit** — `Documentación de movimientos de caja`
