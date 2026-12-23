# Anular una entrega: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** anular una entrega mal cargada, devolviendo el stock y recalculando la orden, sin perder el historial.

**Architecture:** `RecepcionOrden` guarda su anulación. El patrón State decide a qué estado vuelve la orden.
`OrdenReposicionService.AnularRecepcionAsync` exige el permiso, bloquea, descuenta stock y guarda en una transacción. La ventana
de recepciones sólo devuelve qué anular y por qué.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-23-anular-recepcion-design.md`

## Global Constraints

- `Libreria` es la base real: no escribir en ella ni migrarla sin resguardo y visto bueno explícito. Las pruebas sólo usan bases
  terminadas en `_Pruebas`.
- No abrir ni commitear `Vista/appsettings.local.json`. No tocar `IMetodoPagoStrategy.cs` ni los documentos sin seguimiento del
  usuario. Agregar archivos por nombre. Un commit local por tarea; sin push, PR ni merge.
- Nunca `dotnet ef migrations remove -f` ni `migrations add --no-build`. SQL que use columnas nuevas o por borrar, dentro de
  `EXEC(N'...')`.
- Orden de bloqueo: **orden, después libros por `LIB_ID` ascendente**.
- Permiso `AnularRecepcionOrden`; movimiento `ANULACION_RECEPCION`, descripción "Anulación de recepción".
- Motivo de 5 a 250 caracteres (`EstadoOrdenBase.MinimoMotivo` y `MaximoMotivo`). Textos en español; archivos con CRLF.
- `BaseDePruebas.PermisosOrden` no cambia: `MigracionTests` lo usa para los tres permisos anteriores.

## Review Focus

1. **Se anulan todas las entregas:** el historial sigue accesible desde la orden (Tareas 2 y 3).
2. **La entrega anulada tenía un costo mal cargado:** la próxima propone el de la última vigente o el pactado (Tarea 2).
3. **De dos libros, uno solo no alcanza:** no se descuenta ninguno (Tarea 2).
4. **Se vende el libro mientras se anula:** el stock nunca queda negativo (Tarea 2).
5. **Se vuelve atrás la migración con entregas anuladas:** no reaparecen como recibidas (Tarea 1).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Modelo/RecepcionOrden.cs`, `Modelo/EstadosOrden/*`, `Modelo/OrdenReposicion.cs`, `Modelo/MovimientoStock.cs`, migración `AnularRecepciones` | Datos y reglas |
| `Modelo/InventarioDTOs.cs`, `Controladora/{OrdenReposicionService,StockEnPedido,ReporteService}.cs` | Operación y consultas |
| `Vista/FrmRecepcionesOrden.cs`, `Vista/FrmOrdenReposicion.cs` | Pantallas |
| `scripts/crear-base-de-datos.sql`, `docs/*` | Script y documentación |
| `Pruebas/EstadosOrdenTests.cs`, `Pruebas.Integracion/{MigracionTests,ReportesOrdenesTests}.cs`, `Pruebas.Integracion/OrdenesAnularRecepcionTests.cs` (nuevo) | Pruebas |

---

### Task 1: Datos, estados y migración

**Interfaces — Produces:**
- `RecepcionOrden`: `bool REC_Anulada`, `DateTime? REC_FechaAnulacion`, `string? REC_UsuarioAnulacion` (100),
  `string? REC_MotivoAnulacion` (250), `string? Anular(DateTime ahora, string usuario, string motivo)`.
- `EstadoOrdenBase`: `virtual bool PuedeAnularEntrega`,
  `virtual string? AnularEntrega(OrdenReposicion orden, RecepcionOrden? ultimaVigente, bool quedaPendiente)`.
- `OrdenReposicion.AnularEntrega(RecepcionOrden? ultimaVigente, bool quedaPendiente)`, que delega.
- `TipoMovimientoStock.AnulacionRecepcion`.

- [ ] **Step 1: pruebas de estados que fallan** (`EstadosOrdenTests`)
  - `TablaDeTransiciones` suma la columna *anular entrega*: true sólo en `RecibidaParcial` y `Recibida`.
  - `AnularEntrega_RecalculaElEstado`, desde `RecibidaParcial` y desde `Recibida` con `OR_MotivoCierre = "Agotado"`:

| ultimaVigente | quedaPendiente | Estado | Fecha y usuario de recepción | Motivo de cierre |
|---|---|---|---|---|
| null | true | `Solicitada` | null, null | null |
| (Hoy, "beto") | true | `RecibidaParcial` | Hoy, "beto" | null |
| (Hoy, "beto") | false | `Recibida` | Hoy, "beto" | null |

  - `AnularRecepcion_ExigeMotivoYUnaSolaVez`: "abc" se rechaza y no marca nada; " Mal cargada " guarda "Mal cargada", fecha y
    usuario; la segunda vez devuelve `"La entrega ya estaba anulada."` y conserva el primer motivo.
- [ ] **Step 2:** `dotnet test Pruebas --filter EstadosOrdenTests`. Esperado: no compila, faltan los miembros.
- [ ] **Step 3: implementar los miembros.** La transición va en `EstadoOrdenBase` junto a las compartidas; `MotivoValido` pasa a
  `internal` para que `RecepcionOrden.Anular` lo reutilice. Rechazo del estado: `Rechazo("anular una entrega")`. Mensaje sin motivo:
  `"Indique el motivo de la anulación (al menos 5 caracteres)."`.
- [ ] **Step 4:** el mismo comando. Esperado: PASS.
- [ ] **Step 5: migración.** `dotnet ef migrations add AnularRecepciones --project Modelo` (mismo proyecto de inicio que las
  anteriores). `Up`: las cuatro columnas (`REC_Anulada` con valor `false`) y el permiso, con el SQL de `OrdenesControles` como modelo.
  `Down`: primero borra las recepciones anuladas (sus detalles caen en cascada) y después las columnas; el permiso queda.
- [ ] **Step 6: prueba** `MigracionTests.AnularRecepciones_PermisoYVuelta`, sobre base vacía:
  - El permiso existe una vez, en el formulario de `AjustarStock`, y sólo lo tiene Administrador.
  - Con una orden de dos entregas, 6 vigentes y 4 anuladas, al volver a `OrdenesEntregasParciales` queda una sola recepción de 6
    unidades. Al aplicar otra vez, `REC_Anulada` es false.
- [ ] **Step 7:** `dotnet test Pruebas.Integracion --filter MigracionTests`. Esperado: PASS.
- [ ] **Step 8:** regenerar `scripts/crear-base-de-datos.sql` con `dotnet ef migrations script --idempotent`, conservando el
  encabezado con los `SET`. Correrlo dos veces con `sqlcmd -b` en una base `_Pruebas` nueva. Esperado: sin errores.
- [ ] **Step 9: commit** «Registrar la anulación de una entrega y recalcular el estado de la orden».

### Task 2: Anular en el servicio y excluir lo anulado

**Interfaces — Consumes:** Tarea 1. **Produces:**
- `OrdenReposicionService.PermisoAnularRecepcion = "AnularRecepcionOrden"`.
- `Task<ResultadoOperacion> AnularRecepcionAsync(int ordenId, int recepcionId, int version, string motivo, CancellationToken ct = default)`.
- `RecepcionDTO`: `int RecepcionId`, `bool Anulada`, `DateTime? FechaAnulacion`, `string? UsuarioAnulacion`, `string? MotivoAnulacion`.
- `LineaRecepcionDTO.StockActual` (int). `OrdenReposicionDetalleDTO.TieneRecepciones` (bool, cuenta también las anuladas).

- [ ] **Step 1: pruebas que fallan**, en `OrdenesAnularRecepcionTests : PruebaOrdenes`. Sesión con `PermisosOrden` y el permiso
  nuevo; orden de 10 emitida.

| Prueba | Preparación | Resultado |
|---|---|---|
| `AnularLaUnica` | Llegan 6 a $ 120 | `Solicitada`, stock 0, monto 0, faltan 10, `EnPedido` 10, `TieneRecepciones` true, costo esperado $ 100, sin fecha de recepción |
| `AnularUnaDeDos` | 6 a $ 100 y 4 a $ 120; se anula la segunda | `RecibidaParcial`, stock 6, monto $ 600, costo esperado $ 100, fecha y usuario de la primera |
| `AnularLaDeMas` | Llegan 10 y después 2; se anula la segunda | Sigue `Recibida`, stock 10 |
| `ReabreElCierreConFaltante` | 6, cierre con faltante, se anula | `Solicitada`, `MotivoCierre` null |
| `DejaElMovimiento` | Se anula una de 6 | Movimiento `ANULACION_RECEPCION` de −6, 6 → 0, con la referencia de la orden y el motivo en la observación |
| `NoAlcanzaElStock` | Orden de dos libros, 5 y 5; del segundo quedan 2 | Error con el título, "hay 2" y "hacen falta 5"; ningún stock, estado ni versión cambia; sin movimientos nuevos |
| `DosPuestosALaVez` | Dos anulaciones con la misma versión | Una con éxito y otra `Desactualizada`; se descuenta una vez |
| `YaAnuladaODeOtraOrden` | Segunda anulación con versión actual; recepción de otra orden | "La entrega ya estaba anulada."; "La entrega no pertenece a esta orden." |
| `SinPermiso` | Sólo `PermisosOrden` | `AccesoDenegadoException`, sin cambios |
| `NoTocaLosCostos` | Recepción a $ 120 con `ActualizarCostos` | Tras anular, costo del libro y precio pactado siguen en $ 120 |
| `SeVuelveACargar` | Se anula y llegan 10 | `Recibida`, stock 10, dos recepciones, una anulada |

  En `OrdenDeBloqueoTests`, `AnularMientrasSeVende`: una venta de 1 y la anulación de la única entrega a la vez. Sin interbloqueo,
  stock nunca negativo y tiene éxito exactamente una de las dos.

  En `ReportesOrdenesTests`, `NoCuentaLasAnuladas`: anular la entrega de 2 a $ 120. Órdenes: 4 unidades y $ 400. Compras por
  proveedor: 12 unidades y $ 1.200.
- [ ] **Step 2:** `dotnet test Pruebas.Integracion --filter "OrdenesAnularRecepcionTests|ReportesOrdenesTests|OrdenDeBloqueoTests"`.
  Esperado: no compila.
- [ ] **Step 3: excluir `REC_Anulada`** en `ObtenerOrdenesAsync`, `ObtenerOrdenAsync` (monto, `YaRecibida`, `UltimoCosto`),
  `RecibirAsync` (`yaRecibido`), `StockEnPedido` y las dos consultas de `ReporteService`. `ObtenerRecepcionesAsync` las trae todas.
- [ ] **Step 4: `AnularRecepcionAsync`.** Permiso → `BloquearAsync` → recepción de esa orden → `RecepcionOrden.Anular` → faltante y
  última vigente sin contarla → `orden.AnularEntrega` → `RegistroStock.AplicarAsync` negativo por `LIB_ID`, juntando los libros que
  no alcanzan antes de rechazar → guardar y confirmar. Mensaje: `"Se anuló la entrega: salieron {n} unidad(es) del stock. La orden
  queda {estado en minúscula}."`.
- [ ] **Step 5:** el comando del paso 2 y después `dotnet test Pruebas` y `dotnet test Pruebas.Integracion`. Esperado: PASS.
- [ ] **Step 6: commit** «Anular una entrega de una orden de reposición».

### Task 3: Pantallas

**Interfaces — Consumes:** Tarea 2. **Produces:**
`FrmRecepcionesOrden(string numero, IReadOnlyList<RecepcionDTO> recepciones, bool puedeAnular, bool cerradaConFaltante)`, con
`(int RecepcionId, string Motivo)? Anulacion`. No guarda nada: devuelve qué anular.

- [ ] **Step 1: `FrmRecepcionesOrden`** según el boceto del diseño. Orden: confirmación (botón predeterminado No, hasta 10 libros
  con su stock) → `DlgTexto.Pedir` → cierra con `DialogResult.OK`.
- [ ] **Step 2: `FrmOrdenReposicion`.** `btnRecepciones.Visible` usa `TieneRecepciones`; las columnas siguen con `hayEntregas`.
  `puedeAnular` = permiso, `Estado.PuedeAnularEntrega` y no `modoRecepcion`. Con `Anulacion`, llama al servicio, muestra el mensaje y
  recarga, también si falló.
- [ ] **Step 3:** `dotnet build LIBRERÍA.slnx`. Esperado: 0 errores.
- [ ] **Step 4: recorrido con el programa**, en una copia con una base `_Pruebas`: anular la segunda de dos entregas; anular la
  restante y abrir **Recepciones**; anular en una orden cerrada con faltante; anular sin stock suficiente; entrar sin el permiso.
  Contrastar stock y movimientos en la base. Los textos de los botones entran completos.
- [ ] **Step 5: commit** «Anular entregas desde Recepciones».

### Task 4: Documentación

- [ ] **Step 1:** actualizar `CU-04` (permiso, flujo A8, excepciones, RN-11 a RN-13, tabla de estados, CP-14 a CP-17),
  `diagrama-estados-orden.puml`, `diagrama-patron-state.puml`, `diagramadeclases.puml`, `SEGURIDAD.md` (permiso exigido) y
  `Defensa-Iteracion-2-Reposicion.md` (qué hubo que tocar para sumar la operación).
- [ ] **Step 2:** contrastar nombres, permisos y mensajes con el código usando `grep`. Esperado: todos existen.
- [ ] **Step 3: commit** «Documentar la anulación de entregas».

## Después de integrar

El programa nuevo no funciona sin la migración. Antes de usarlo con `Libreria`: resguardo verificado, ensayo sobre una copia y visto
bueno del usuario.
