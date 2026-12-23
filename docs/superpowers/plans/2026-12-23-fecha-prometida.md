# Fecha prometida y atrasos: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** saber cuándo debe llegar cada orden, cuáles están atrasadas y qué proveedores cumplen.

**Architecture:** la fecha se guarda en la orden y sus reglas viven en el patrón State. El atraso se calcula en las consultas con una
única expresión compartida. El plazo del proveedor sólo sirve para proponer la fecha en la pantalla.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-23-fecha-prometida-design.md`

## Global Constraints
- Textos y comentarios en español. Archivos CRLF.
- Bases descartables terminadas en `_Pruebas`; no tocar `Libreria` ni abrir `Vista/appsettings.local.json`.
- No incluir en commits `IMetodoPagoStrategy.cs` ni los documentos sin seguimiento. Agregar archivos por nombre. No subir nada.
- Orden de bloqueo: orden, después libros por `LIB_ID` ascendente.
- Fechas prometidas sin hora (`date`). "Hoy" es `DateTime.Today`.

## Review Focus
1. **El día prometido es hoy:** no figura atrasada (Tarea 1 y 2).
2. **Se reprograma una orden atrasada:** deja de figurar atrasada, pero el reporte la cuenta fuera de término (Tarea 2).
3. **Falla el correo y se marca igual como solicitada:** conserva la fecha elegida, sin volver a pedirla (Tarea 3).
4. **La lista está filtrada por "Recibidas":** la pestaña sigue mostrando cuántas hay atrasadas (Tarea 2 y 3).
5. **Proveedor sin ninguna orden con fecha:** el reporte muestra "—" y no 0 % (Tarea 2).

---

### Task 1: Datos y reglas

**Files:** Modify `Modelo/{OrdenReposicion,Proveedor}.cs`, `Modelo/EstadosOrden/{EstadoOrdenBase,EstadoPendiente,EstadoSolicitada,EstadoRecibidaParcial}.cs`,
`scripts/crear-base-de-datos.sql`; Create migración `FechaPrometida`; Test `Pruebas/EstadosOrdenTests.cs`, `Pruebas.Integracion/MigracionTests.cs`.

**Interfaces — Produces:**
- `OrdenReposicion`: las 4 columnas del diseño; `Emitir(DateTime ahora, DateTime? fechaPrometida)`;
  `CambiarFechaPrometida(DateTime fecha, DateTime ahora, string usuario, string? motivo)`: `string?`;
  `static Expression<Func<OrdenReposicion, bool>> EstaAtrasada(DateTime hoy)`; `static int DiasDeAtraso(string estado, DateTime? prometida, DateTime hoy)`.
- `EstadoOrdenBase`: `PuedeCambiarFecha`, `CambiarFechaPrometida(orden, fecha, ahora, usuario, motivo)`.
- `Proveedor.PROV_PlazoEntregaDias` (`int?`), `const int MaximoPlazoEntrega = 365`.

- [ ] **Step 1: pruebas** en `EstadosOrdenTests`:
  - `TablaDeTransiciones`: columna "cambiar fecha", `true` sólo en *Solicitada* y *Recibida parcialmente*.
  - `Emitir_GuardaLaFecha`: con hoy+7, original y vigente = hoy+7; con `null`, ambas `null`; con ayer, `"La fecha prometida no puede ser anterior a hoy."` y sigue *Pendiente*.
  - `RevertirEmision_BorraLasFechas`.
  - `Reprogramar`: cambia la vigente, conserva la original, guarda motivo sin espacios y usuario. Rechazos sin cambiar nada: ayer; la misma fecha (`"La fecha es la misma que ya tenía la orden."`); motivo `"abc"` (`"Indique el motivo del cambio de fecha (al menos 5 caracteres)."`).
  - `PrimeraCarga`: sin motivo define las dos; acepta una fecha pasada; anterior al pedido, `"La fecha prometida no puede ser anterior al pedido."`.
  - `DiasDeAtraso`: ayer → 1; hoy → 0; `null` → 0; *Pendiente* y *Recibida* con fecha de ayer → 0.
- [ ] **Step 2:** `dotnet test Pruebas --filter EstadosOrdenTests`. Esperado: no compila por los miembros nuevos.
- [ ] **Step 3:** implementar. El pedido es `OR_FechaSolicitud ?? OR_Fecha`. Repetir el paso 2. Esperado: pasa.
- [ ] **Step 4: prueba** `MigracionTests.FechaPrometida_NoInventaFechas`: una orden *Solicitada* previa queda con las cuatro columnas en `null`; `PROV_PlazoEntregaDias` rechaza 0 y 366; ida, vuelta e ida sin error. Esperado: falla.
- [ ] **Step 5:** `dotnet ef migrations add FechaPrometida --project Modelo --startup-project Vista`; regenerar el script con su encabezado y correrlo dos veces en una base `_Pruebas` nueva. `--filter MigracionTests`. Esperado: pasa.
- [ ] **Step 6: commit** «Guardar la fecha prometida de las órdenes y el plazo de cada proveedor».

### Task 2: Servicio y consultas

**Files:** Modify `Modelo/{InventarioDTOs,ReporteDTOs}.cs`, `Controladora/{OrdenReposicionService,ReporteService}.cs`, `Controladora/Abm/ProveedorService.cs` y sus DTO,
`scripts/datos-de-prueba.sql`; Create `Pruebas.Integracion/OrdenesFechaPrometidaTests.cs`; Test `ReportesOrdenesTests`, `PruebaOrdenes`, pruebas de proveedores.

**Interfaces — Produces:**
- `EmitirAsync(int ordenId, int version, bool enviarEmail, DateTime? fechaPrometida = null, CancellationToken ct = default)`.
- `CambiarFechaPrometidaAsync(int ordenId, int version, DateTime fecha, string? motivo, CancellationToken ct = default)`: `ResultadoOperacion`.
- `ContarAtrasadasAsync(CancellationToken ct = default)`: `int`. `FiltroOrdenes.Estado = "ATRASADAS"`.
- `OrdenReposicionDTO` y `OrdenReposicionDetalleDTO`: `FechaPrometida`, `DiasAtraso`; el detalle suma `FechaPrometidaOriginal`, `MotivoCambioFecha`, `UsuarioCambioFecha`. `ProveedorContactoDTO.PlazoEntregaDias`.
- `ComprasProveedorDTO.ATiempo` (`decimal?`), columna "A tiempo".

- [ ] **Step 1: pruebas** en `OrdenesFechaPrometidaTests`:
  - `EmitirConFecha` y `EmitirSinFecha`; `EmitirConFechaPasada` no emite ni manda el correo.
  - `FallaElCorreo_BorraLaFecha`.
  - `Reprogramar`, `VersionVieja` (se rechaza), `SinPermiso` (`AccesoDenegadoException`).
  - `FiltroYCantidad`: ayer, hoy, mañana, sin fecha, borrador y recibida → sólo la de ayer, con 1 día; con filtro "Recibidas" `ContarAtrasadasAsync` da 1.
  - `AnularEntregaReabreAtrasada`: conserva la fecha y vuelve a contar.
  - `ReportesOrdenesTests.ATiempo`: cuatro recibidas (en fecha, tarde, tarde pero reprogramada, cerrada con faltante en fecha) → 25 %; sin fechas → `null`.
  - Proveedor: guarda 7 y vacío; rechaza 0 y 366 con `"El plazo de entrega debe estar entre 1 y 365 días."`.
- [ ] **Step 2:** `dotnet test Pruebas.Integracion --filter "OrdenesFechaPrometidaTests|ReportesOrdenesTests"`. Esperado: no compila.
- [ ] **Step 3:** implementar. El filtro y la cantidad usan `OrdenReposicion.EstaAtrasada`. `datos-de-prueba.sql`: plazos en algunos proveedores y una orden atrasada, en regla y sin fecha.
- [ ] **Step 4:** repetir el paso 2 y correr las dos suites completas. Esperado: 0 errores.
- [ ] **Step 5: commit** «Consultar órdenes atrasadas y cumplimiento de fechas».

### Task 3: Pantallas

**Files:** Modify `Vista/{FrmEditarProveedor,FrmOrdenReposicion,FrmGestionarInventario}` (`.cs` y `.Designer.cs`); Create `Vista/DlgFechaOrden.cs`.

**Interfaces — Consumes:** todo lo de la Tarea 2. **Produces:** `DlgFechaOrden.Emitir(...)` y `DlgFechaOrden.Cambiar(...)`, que devuelven la elección o `null` si se cancela.

- [ ] **Step 1:** campo del plazo en `FrmEditarProveedor`.
- [ ] **Step 2:** `DlgFechaOrden` y su uso al emitir. Si falla el correo y se marca igual, usa la misma fecha.
- [ ] **Step 3:** línea de fecha y "Cambiar fecha" en la orden, visibles según `PuedeCambiarFecha` y el permiso; ocultas en modo recepción.
- [ ] **Step 4:** columnas, filtro, destacado y cantidad en la pestaña de la lista.
- [ ] **Step 5:** `dotnet build Vista`. Esperado: 0 errores. Recorrido con las ventanas reales sobre una base `_Pruebas`: proveedor con plazo → la fecha propuesta es hoy + plazo; emitir; reprogramar con motivo corto (no deja) y válido; lista con filtro "Atrasadas"; cargar fecha a una orden vieja; usuario sin permiso no ve el botón. Capturas a 125 %: ningún texto cortado ni superpuesto.
- [ ] **Step 6: commit** «Mostrar la fecha prometida y los atrasos en las pantallas».

### Task 4: Documentación

- [ ] **Step 1:** `CU-04` (emisión con fecha, flujo "Cambiar la fecha", reglas, casos de prueba), los tres diagramas, `Defensa-Iteracion-2-Reposicion.md`.
- [ ] **Step 2:** contrastar nombres y mensajes con el código usando `grep`.
- [ ] **Step 3: commit** «Documentar la fecha prometida».

**Al terminar:** revisión independiente de la rama. La migración de `Libreria` va aparte, con resguardo y autorización.
