# Devoluciones parciales de ventas — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** devolver parte de una venta reintegrando lo que se pagó, con el stock, la caja y los reportes al día.

**Architecture:** entidades `Devolucion`, `DetalleDevolucion` y `ReintegroDevolucion`. Una `CalculadoraDevolucion` pura
hace la cuenta para la pantalla y para el servicio. `DevolucionesService` registra y anula, bloqueando caja, venta y
libros. `CajaService.TotalizarAsync` resta las devoluciones, así que arqueo, cierre y saldo siguen saliendo de un único
cálculo.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-21-devoluciones-parciales-design.md`

## Global Constraints

- Importes `decimal(18,2)`, redondeo `MidpointRounding.AwayFromZero`.
- Motivos de 5 a 250 caracteres. Plazo `Ventas:DiasDevolucion`, 30 por defecto.
- Orden de bloqueo: caja → venta → libros (por `LIB_ID`). La caja, siempre con `CajaService.BloquearCajaAbiertaAsync`.
- Una devolución vigente es la que tiene `DEV_Anulada = false`. Todo cálculo usa sólo las vigentes.
- Errores de regla: `ReglaNegocioException`. De datos: `ValidacionException`. Textos en español rioplatense.
- Las cajas cerradas no cambian. El total nuevo admite null y se lee como 0.
- Ninguna prueba escribe en `Libreria`; las de integración exigen una base terminada en `_Pruebas`.
- Nunca `dotnet ef migrations remove -f` ni `migrations add --no-build`.
- Aplicar la migración en `Libreria` requiere resguardo y visto bueno del usuario. No es parte de este plan.
- No tocar `.docx`, PDF, `entrega/` ni archivos sin seguimiento. No abrir ni commitear `Vista/appsettings.local.json`.
- Antes de la Tarea 1: `git fetch`, revisar si `origin/master` avanzó (hay una renovación visual en curso que toca las
  mismas pantallas) y si trae migraciones nuevas.

## Review Focus

1. **Registrar después de anular una devolución con redondeo**: nunca se pasa del total ni da negativo (Tarea 1).
2. **Doble clic en Registrar**: una sola devolución (Tarea 5).
3. **Medio de pago inactivo o cliente dado de baja desde la venta**: se puede devolver igual (Tarea 3).
4. **El mismo detalle repetido en la solicitud**: se rechaza, no esquiva el tope (Tarea 3).
5. **Período sin ventas pero con devoluciones**: el listado y los reportes muestran lo devuelto (Tarea 4).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Modelo/Devolucion.cs` (nuevo) | Entidades |
| `Modelo/DevolucionDTOs.cs` (nuevo) | Solicitud, líneas, listado y resultado |
| `Controladora/CalculadoraDevolucion.cs` (nuevo) | La cuenta del reintegro, sin base de datos |
| `Controladora/DevolucionesService.cs` (nuevo) | Preparar, registrar, anular, listar y ticket |
| `Controladora/FacadeVentas.cs` | La anulación bloquea la venta y rechaza si tiene devoluciones |
| `Controladora/CajaService.cs`, `Modelo/Caja.cs`, `Modelo/CajaDTOs.cs` | Arqueo, cierre e historial |
| `Controladora/ControladoraVentas.cs`, `ControladoraDetallesVenta.cs`, `ReporteService.cs` | Listado, métricas y reportes |
| `Controladora/ComponedorTicket.cs`, `Modelo/Ticket.cs` | Pie del ticket y comprobante de devolución |
| `Vista/FrmDevolucion.*` (nuevo) | Alta de la devolución |
| `Vista/FrmGestionarVentas.*`, `FrmDetalles.*`, `FrmTickets.*`, `FrmRealizarVenta.cs`, `FrmMenu.cs` | Botón, listado, comprobante y cambio |
| `Vista/ControlCaja/FrmCierreCaja.*`, `FrmHistorialCajas.*` | Línea de devoluciones |

Comandos de verificación:

```powershell
dotnet test Pruebas
dotnet test Pruebas.Integracion
```

---

### Task 1: La cuenta del reintegro

**Files:** Create `Controladora/CalculadoraDevolucion.cs`, `Pruebas/CalculadoraDevolucionTests.cs`. Modify
`Controladora/CalculadoraVenta.cs`.

**Interfaces — Produces:**
- `record VentaCobrada(decimal Subtotal, decimal Total, decimal IVA)`
- `record DevueltoPrevio(decimal ValorLista, decimal Total, decimal IVA)` con `static DevueltoPrevio Nada`
- `record LineaADevolver(int DetalleId, decimal PrecioUnitario, int Cantidad)`
- `record CalculoDevolucion(decimal Subtotal, decimal Total, decimal IVA, IReadOnlyDictionary<int, decimal> Importes)`
  con `decimal Ajuste => Total - Subtotal`. `Importes` va por `DetalleId`.
- `static CalculoDevolucion CalculadoraDevolucion.Calcular(VentaCobrada venta, DevueltoPrevio previo, IEnumerable<LineaADevolver> lineas)`
- `static int ConfiguracionVentas.DiasDevolucion` (en `CalculadoraVenta.cs`; un valor negativo se toma como 0)

- [ ] **Step 1: Pruebas**

```csharp
DescuentoProporcional      // (48.000, 43.200, 0), 1 × 18.000 → Subtotal 18.000, Total 16.200, Ajuste −1.800
RecargoProporcional        // (10.000, 11.000, 0), 1 × 5.000 → Total 5.500, Ajuste 500
TresDeAUno_SumanElTotal    // (12.000, 10.000, 0), 1 × 4.000 tres veces → 3.333,33; 3.333,34; 3.333,33
DevolverTodoJunto_DaElTotalYElIva     // (12.000, 10.000, 1.735,54) → Total 10.000, IVA 1.735,54
LosImportesPorLineaSumanElTotal       // tres detalles distintos: Importes.Values.Sum() == Total
SubtotalCero_DaCero
ConservaElTope_TrasAnularUna          // de tres devueltos de a uno, se anulan el primero y el tercero:
                                      // previo (4.000, 3.333,34, 0) y se devuelven 2 → 6.666,66; suma 10.000
NuncaDaNegativo                       // (5, 0,01, 0) previo (1, 0,01, 0), 1 × 1: objetivo 0,00 → 0, no −0,01
SecuenciasAlAzar_NuncaSuperanElTotal  // Random(1), 1.000 ventas: devolver y anular; 0 ≤ suma ≤ Total
                                      // y al devolver todo suma == Total
```

- [ ] **Step 2: Verificar que fallan** — `dotnet test Pruebas`: no compila, falta `CalculadoraDevolucion`.
- [ ] **Step 3: Implementar.** Las líneas se recorren por `DetalleId`; el algoritmo es el del spec:

```csharp
valorAcumulado += linea.PrecioUnitario * linea.Cantidad;
decimal importe = Math.Max(0m, Proporcion(venta.Total, valorAcumulado) - totalAcumulado);
totalAcumulado += importe;
// Proporcion(x, valor) = Subtotal == 0 ? 0 : Redondear(x * valor / Subtotal). El IVA, igual y con su propio acumulado.
```

- [ ] **Step 4: Verificar** — `dotnet test Pruebas` en PASS.
- [ ] **Step 5: Commit** — `Cálculo del reintegro de una devolución`

### Task 2: Modelo, migración y arqueo

**Files:** Create `Modelo/Devolucion.cs`, migración `DevolucionesParciales`,
`Pruebas.Integracion/DevolucionesYCajaTests.cs`. Modify `Modelo/{Venta,Caja,CajaDTOs,MovimientoStock}.cs`,
`Modelo/Contexto/Libreria.cs`, `Controladora/CajaService.cs`, `Pruebas.Integracion/{BaseDePruebas,MigracionTests}.cs`,
`scripts/crear-base-de-datos.sql`, `scripts/datos-de-prueba.sql`.

**Interfaces — Produces:**
- Entidades con las columnas de la tabla "Datos" del spec. Navegaciones: `Devolucion.DEV_Venta`, `DEV_Caja`,
  `DEV_Detalles`, `DEV_Reintegros`; `DetalleDevolucion.DDV_Devolucion`, `DDV_DetalleVenta`;
  `ReintegroDevolucion.RDV_Devolucion`, `RDV_Pago`; `Venta.VEN_Devoluciones`
- `static string Devolucion.FormatearComprobante(int id)` → `DV-000007`
- `DbSet`: `Devoluciones`, `DetallesDevolucion`, `ReintegrosDevolucion`
- `TipoMovimientoStock.Devolucion = "DEVOLUCION"` ("Devolución") y
  `AnulacionDevolucion = "ANULACION_DEVOLUCION"` ("Anulación de devolución")
- `Caja.CAJ_DevolucionesEfectivo : decimal?`
- `ArqueoCajaDTO`: `DevolucionesEfectivo : decimal`, `CantidadDevoluciones : int` (las que tuvieron efectivo),
  `DevolucionesOtrosMedios : decimal`
- `CajaHistorialDTO.DevolucionesEfectivo : decimal`, `CajaDetalleDTO.DevolucionesOtrosMedios : decimal`

- [ ] **Step 1: Pruebas** (insertando filas directamente)

```csharp
// DevolucionesYCajaTests
ElArqueoRestaLasDevolucionesEnEfectivo // fondo 20.000 + venta 10.000 − devolución 4.000 → esperado 26.000, TotalVentas 10.000
LasDeOtrosMedios_NoTocanElEfectivo     // tarjeta: esperado igual, DevolucionesOtrosMedios = 4.000
LasAnuladasNoCuentan
ElCierreGuardaElTotal                  // CAJ_DevolucionesEfectivo 4.000; historial y detalle devuelven lo mismo
CajaVieja_TotalNull_SeLeeComoCero
UnaDevolucionDejaSinFondosAUnEgreso    // MovimientosCajaService.RegistrarAsync → ReglaNegocioException
// MigracionTests, desde "20261221210345_MovimientosDeCaja"
DaElPermisoAQuienAnulaVentas           // Administrador y el grupo con AnularVenta lo reciben; uno sin él, no
NoModificaVentasNiCajasAnteriores      // una caja cerrada y su venta quedan iguales; la columna nueva, null
```

- [ ] **Step 2: Verificar que fallan** — no compila: falta `Devolucion`.
- [ ] **Step 3: Implementar modelo y mapeo.** `Cascade` sólo de `Devolucion` a sus detalles y reintegros; el resto,
  `Restrict`. Índices por `VEN_ID`, `CAJ_ID` y `DEV_Fecha`. CHECK: `CK_DetallesDevolucion_Cantidad`
  (`[DDV_Cantidad] > 0 AND [DDV_Danados] BETWEEN 0 AND [DDV_Cantidad]`), `CK_ReintegrosDevolucion_Monto`
  (`[RDV_Monto] > 0`) y `CK_Devoluciones_Total` (`[DEV_Total] >= 0`).
- [ ] **Step 4: Implementar el arqueo.** `TotalesCaja` suma las devoluciones y `EfectivoEsperado` las resta. El efectivo
  se reconoce por el tipo del medio del pago (`RDV_Pago.PAG_MetodoPago.MP_Tipo`). Actualizar también
  `ArqueoCajaDTO.EfectivoEsperado`, el cierre, `AHistorial` y `ObtenerDetalleCajaAsync`.
- [ ] **Step 5: Crear la migración** y agregar `RegistrarDevolucion` (formulario `FrmGestionarVentas`) a Administrador y
  a los grupos con `AnularVenta`, con el patrón de `MovimientosDeCaja`. `Down` lo quita.
- [ ] **Step 6: Scripts.** Regenerar `crear-base-de-datos.sql` con `dotnet ef migrations script --idempotent`; el diff
  sólo agrega líneas. En `datos-de-prueba.sql`, borrar las tres tablas nuevas antes que `PagosVenta`, y
  `MovimientosCaja` antes que `Cajas` (hoy falta y el borrado falla si hay movimientos). `ReiniciarAsync` borra las tres
  tablas nuevas primero.
- [ ] **Step 7: Verificar** — las dos suites en PASS.
- [ ] **Step 8: Commit** — `Devoluciones en el modelo y en el arqueo`

### Task 3: Servicio y anulación de ventas

**Files:** Create `Modelo/DevolucionDTOs.cs`, `Controladora/DevolucionesService.cs`,
`Pruebas.Integracion/DevolucionesServiceTests.cs`. Modify `Controladora/FacadeVentas.cs`,
`Pruebas.Integracion/BaseDePruebas.cs` (sumar el permiso a `PermisosVenta`), `Vista/appsettings.json` y
`Pruebas.Integracion/appsettings.json` (`"DiasDevolucion": 30`).

**Interfaces**
- Consumes: Tareas 1 y 2, `CajaService.BloquearCajaAbiertaAsync`, `CajaService.EfectivoDisponibleAsync`,
  `RegistroStock.AplicarAsync`.
- Produces, en `Modelo/DevolucionDTOs.cs`:
  - `record ItemDevolucion(int DetalleId, int Cantidad, int Danados)`; `Cantidad` incluye los dañados
  - `record SolicitudDevolucion(int VentaId, int CajaId, IReadOnlyList<ItemDevolucion> Items, string Motivo, decimal TotalEsperado)`
  - `record LineaDevolvibleDTO(int DetalleId, string Libro, decimal PrecioUnitario, int Vendidos, int YaDevueltos)`
  - `record ResultadoDevolucion(int DevolucionId, decimal Total, bool EsEfectivo, int CajaId)`
  - `DevolucionListadoDTO`: `Id`, `Comprobante`, `Fecha`, `Libros` ("1 × Rayuela, 2 × Ficciones"), `Danados : int`,
    `Total`, `Usuario`, `Motivo`, `Anulada`, `MotivoAnulacion?`, `PuedeAnularse` (vigente y con su caja abierta)
- Produces, en `Controladora/DevolucionesService.cs`:
  - `DevolucionPreparadaDTO` (va acá porque usa los tipos de la calculadora): `VentaId`, `ClienteId`, `Cliente`, `Fecha`,
    `MedioPago`, `EsEfectivo`, `CajaId : int?`, `Lineas : IReadOnlyList<LineaDevolvibleDTO>`, `Cobrado : VentaCobrada`,
    `Previo : DevueltoPrevio`, `Impedimento : string?`
  - `DevolucionesService.Instancia`, `const string Permiso = "RegistrarDevolucion"`
  - `Task<DevolucionPreparadaDTO> PrepararAsync(int ventaId, CancellationToken ct = default)`
  - `CalculoDevolucion Calcular(DevolucionPreparadaDTO datos, IEnumerable<ItemDevolucion> items)`, sin base de datos
  - `Task<ResultadoDevolucion> RegistrarAsync(SolicitudDevolucion s, CancellationToken ct = default)`
  - `Task AnularAsync(int devolucionId, string motivo, CancellationToken ct = default)`
  - `Task<IReadOnlyList<DevolucionListadoDTO>> ListarAsync(int ventaId, CancellationToken ct = default)`; exige
    `VerDetalles` o `RegistrarDevolucion`
  - `internal static Task BloquearVentaAsync(Libreria db, int ventaId, CancellationToken ct)`: `UPDLOCK, ROWLOCK` por
    clave primaria

- [ ] **Step 1: Pruebas**

```csharp
Registrar_GuardaTodoYReponeStock          // detalle, reintegro al PAG_ID original, usuario de la sesión, movimiento DEVOLUCION con DV-…
SinPermisoOSinSesion_SeDeniega            // preparar, registrar y anular; no queda nada guardado
SolicitudInvalida_SeRechaza               // sin items; cantidad 0; dañados > cantidad; detalle de otra venta; detalle repetido
MotivoInvalido_SeRechaza                  // 4 y 251 caracteres → ValidacionException "Motivo"
MasDeLoVendido_SeRechaza                  // vendidos 2, ya devuelto 1, pide 2
VariasDevoluciones_SumanElTotal           // 3 iguales con descuento, de a una
Danados_NoEntranAlStock                   // devuelve 2, 1 dañado → stock +1
Plazo                                     // VEN_Fecha hoy − 30 se acepta; hoy − 31 se rechaza
MedioInactivoYClienteDeBaja_SeAcepta
VentaAnulada_SeRechaza
SinCajaUOtraCaja_SeRechaza                // también con tarjeta
EfectivoInsuficiente_SeRechaza            // fondo 0 y venta de una caja cerrada; con tarjeta sí se acepta
VentaDeCajaCerrada_NoCambiaElArqueoViejo
TotalEsperadoDistinto_SeRechaza
AnularVentaConDevoluciones_SeRechaza      // y si la devolución se anuló, la venta se puede anular
AnularDevolucion_RestituyeStockCajaYCantidades
AnularDevolucion_SinStockOCajaCerradaODosVeces_SeRechaza
DosDevolucionesALaVez_NoSuperanLoVendido  // 5 vueltas, último ejemplar: un solo éxito
DevolucionYAnulacionALaVez_GanaUna        // 5 vueltas: nunca anulada con devoluciones vigentes; stock correcto
CerrarDuranteUnaDevolucion_NoQuedaAfuera  // 5 vueltas, como en AnulacionYCajaTests
DevolucionYEgresoALaVez_NuncaQuedaNegativo
```

- [ ] **Step 2: Verificar que fallan.**
- [ ] **Step 3: Implementar `DevolucionesService`.** `RegistrarAsync`: permiso, validación, transacción, caja, venta,
  lectura, reglas, cálculo, inserción, stock por `LIB_ID`, commit. Las reglas de `PrepararAsync` y `RegistrarAsync` salen
  de un único método privado. Con reintegro 0 no se inserta fila en `ReintegrosDevolucion`. Mensajes:
  - *"La venta no existe."* / *"La venta está anulada."* / *"La venta ya se devolvió completa."*
  - *"El plazo para devolver esta venta venció el dd/MM/yyyy."*
  - *"Para registrar una devolución hace falta una caja abierta."*
  - *"La caja #N ya no está abierta. Actualizá la pantalla."*
  - *"De 'Rayuela' se pueden devolver N como máximo."*
  - *"En la caja hay $X. No alcanza para devolver $Y."*
  - *"El importe a devolver cambió: ahora es $X. Revisalo antes de registrar."*
  - *"La devolución ya estaba anulada."*
  - *"Sólo se puede anular una devolución mientras su caja siga abierta."*
  - *"No se puede anular: 'Rayuela' no tiene stock suficiente."*
- [ ] **Step 4: Adaptar la anulación de ventas.** `AnularVentaAsync` llama a `BloquearVentaAsync` después de la caja y
  antes de `EvaluarAnulacionAsync`. La evaluación agrega: *"La venta tiene devoluciones. Devolvé lo que queda en lugar de
  anularla."*
- [ ] **Step 5: Verificar** — `Pruebas.Integracion` tres veces seguidas en PASS, por las concurrentes.
- [ ] **Step 6: Commit** — `Registrar y anular devoluciones`

### Task 4: Listado, reportes y comprobantes

**Files:** Create `Pruebas.Integracion/ReportesConDevolucionesTests.cs`. Modify
`Modelo/{Venta,DetalleVenta,Ticket,ReporteDTOs}.cs`,
`Controladora/{ControladoraVentas,ControladoraDetallesVenta,ReporteService,ComponedorTicket,DevolucionesService}.cs`,
`Pruebas/ComponedorTicketTests.cs`.

**Interfaces — Produces:**
- `VentaDTO.Devuelto : decimal`, `VentaDTO.DevueltaCompleta : bool`, `VentaDTO.TieneDevoluciones : bool`; `Estado` suma
  "Devolución parcial" y "Devuelta" (todas las unidades devueltas)
- `EstadoVentaFiltro.ConDevoluciones`, al final del enum
- `MetricasVentas`: `TotalVendido`, `TotalDevuelto`, `TotalRecaudado => TotalVendido - TotalDevuelto`,
  `TicketPromedio` sobre `TotalVendido`
- `DetalleVentaDTO.Devueltos : int`
- `ResumenKpisDTO`, `ReporteVentasDTO` y `VentasMedioPagoDTO`: `Vendido`, `Devuelto` y el neto en la propiedad que ya
  existe (`TotalFacturado` / `Facturado`), calculado. `TicketPromedio` sobre `Vendido`
- En `Modelo/Ticket.cs`: `record DevolucionTicketDTO(string Comprobante, DateTime Fecha, decimal Total)`,
  `TicketVentaDTO.Devoluciones : List<DevolucionTicketDTO>` y `TicketDevolucionDTO` con `Comprobante`,
  `ComprobanteVenta`, `Fecha`, `Cliente`, `MedioPago`, `Usuario`, `Motivo`, `Anulada`, `FechaAnulacion?`,
  `MotivoAnulacion?`, `Detalles : List<DetalleTicketDTO>`, `Subtotal`, `Ajuste`, `IVA`, `Total`
- `Task<TicketDevolucionDTO?> DevolucionesService.GenerarTicketAsync(int devolucionId, CancellationToken ct = default)`
- `static IReadOnlyList<LineaTicket> ComponedorTicket.Componer(TicketDevolucionDTO ticket, int anchoCaracteres)`

- [ ] **Step 1: Pruebas.** Escenario: venta de noviembre, 2 × $ 10.000 con costo $ 5.000; en diciembre vuelve uno.

```csharp
RestaEnSuPropiaFecha           // noviembre: neto 20.000, 2 unidades; diciembre: vendido 0, devuelto 10.000, neto −10.000, −1 unidad
ElCostoDescuentaSoloLosSanos   // sano: CMV de diciembre −5.000; dañado: 0
FiltraPorMedioDePago
RankingDeProductosYClientes_Netos      // todo en el mismo mes: 1 unidad, 10.000; cliente 10.000 y 1 compra
LasAnuladasNoCuentan
Listado_EstadoYDevuelto                // "Devolución parcial" y, al volver la otra, "Devuelta"
Metricas_PeriodoSinVentas              // diciembre: TotalVendido 0, TotalDevuelto 10.000, TotalRecaudado −10.000
Metricas_TicketPromedioNoResta
FiltroConDevoluciones
// ComponedorTicketTests
ElTicketDeVentaMuestraLasDevolucionesAlPie   // "Devolución DV-000007 21/12/2026: -$10.000,00"
SinDevoluciones_ElTicketNoCambia
ElTicketDeDevolucionMencionaLaVenta          // "DEVOLUCIÓN", "DV-000007", "Venta: TK-000123", "TOTAL DEVUELTO: $16.200,00"
ElTicketDeDevolucionAnuladaLoIndica
```

- [ ] **Step 2: Verificar que fallan.**
- [ ] **Step 3: Listado.** Separar en `AplicarFiltro` el período del resto: las métricas de lo devuelto aplican el
  período sobre `DEV_Fecha` y los demás filtros sobre la venta, en una consulta propia.
- [ ] **Step 4: Reportes.** Agregar los `IQueryable` base `Devoluciones(db, p)` y `DetallesDevueltos(db, p)`, gemelos de
  `Ventas` y `Detalles`. En los rankings, unir ventas y devoluciones (en negativo) con `Concat` antes del `GroupBy`, para
  que el orden y el tope sigan en SQL. `Compras`, `PrimeraCompra` y `UltimaCompra` cuentan sólo ventas. Sumar las
  columnas "Vendido" y "Devuelto" a los reportes por período y por medio, y "Devuelto $X" al detalle del KPI de
  recaudación.
- [ ] **Step 5: Comprobantes.** El de devolución reutiliza el encabezado, los bloques y el corte de renglones actuales.
- [ ] **Step 6: Verificar** — las dos suites en PASS.
- [ ] **Step 7: Commit** — `Devoluciones en el listado, los reportes y los comprobantes`

### Task 5: Pantallas

**Files:** Create `Vista/FrmDevolucion.{cs,Designer.cs}`. Modify
`Vista/{FrmGestionarVentas,FrmDetalles,FrmTickets}.{cs,Designer.cs}`, `Vista/FrmRealizarVenta.cs`, `Vista/FrmMenu.cs`,
`Vista/ControlCaja/{FrmCierreCaja,FrmHistorialCajas}.{cs,Designer.cs}`.

**Interfaces — Consumes:** Tareas 3 y 4. **Produces:** `FrmDevolucion(DevolucionPreparadaDTO datos)` con
`ResultadoDevolucion? Resultado`; `FrmTickets(TicketDevolucionDTO ticket)`; `FrmRealizarVenta.ClienteInicial : int?`;
`bool FrmMenu.Navegar<T>(Action<T>? preparar = null)`, que se aplica antes de mostrar la sección.

- [ ] **Step 1: Alta.** Como el boceto del spec. "Devolver" y "Dañados" son las únicas celdas editables; bajar "Devolver"
  baja "Dañados" si hace falta. El importe se recalcula con `DevolucionesService.Calcular`. Confirmación con "No" por
  defecto. Una bandera `ocupado` evita el doble envío y el cierre a mitad del guardado, como en `FrmMetodosPago`. En otros
  medios avisa: *"El reintegro se hace por fuera del sistema."*
- [ ] **Step 2: Ventas.** Botón "Devolver libros" con el permiso; llama a `PrepararAsync` y, si hay `Impedimento`, lo
  muestra sin abrir la pantalla. Columna "Devuelto", filtro "Con devoluciones" y exportación con la columna "Devuelto" y
  los totales "Total vendido", "Total devuelto" y "Total recaudado". "Anular venta" se deshabilita si
  `TieneDevoluciones`.
- [ ] **Step 3: Después de registrar.** Mostrar cuánto devolver y de qué caja, ofrecer el comprobante y, con el permiso
  `RealizarVenta`, preguntar *"¿Registrar una venta nueva para el mismo cliente?"*. Con "Sí", navega a la venta con
  `ClienteInicial`.
- [ ] **Step 4: Detalle.** Columna "Devueltos" y grilla de devoluciones con "Ver comprobante" (permiso `VerTickets`) y
  "Anular devolución" (permiso `RegistrarDevolucion`, sólo si `PuedeAnularse`; `DialogoMotivo` y confirmación). Las
  anuladas, tachadas y con el motivo en el tooltip. Al cerrar, Ventas recarga si hubo cambios.
- [ ] **Step 5: Caja.** Cierre: fila "Devoluciones en efectivo" debajo de los reintegros, y otra informativa de otros
  medios si es mayor a 0; `Resumir` las agrega. Historial: lo mismo en el detalle.
- [ ] **Step 6: Revisar** con capturas contra una base descartable `_Pruebas`: devolución parcial y total, dañado,
  efectivo insuficiente, plazo vencido, tarjeta, doble clic, anular, cambio de libro, cierre, historial, usuario sin
  permiso y pantalla chica.
- [ ] **Step 7: Commit** — `Pantallas de devoluciones`

### Task 6: Documentación y verificación

- [ ] **Step 1:** `docs/CU-02-devolver-libros.md` (nuevo), con el formato del CU-01.
- [ ] **Step 2:** `docs/Entrega-Final-SCRIPTUM.md`: quitar las devoluciones de Exclusiones (los pagos combinados quedan),
  sumar la inclusión, ampliar RF10 a RF13 y las pantallas de ventas y cierre. `docs/diagramadeclases.puml`: las tres
  clases y el servicio. `docs/SEGURIDAD.md`: el permiso. `docs/CU-01-registrar-venta.md`: la fórmula del arqueo.
- [ ] **Step 3:** `dotnet build LIBRERÍA.slnx` con 0 errores y las dos suites en PASS.
- [ ] **Step 4:** confirmar que `Libreria` no tiene `DevolucionesParciales` en `__EFMigrationsHistory`.
- [ ] **Step 5: Commit** — `Documentación de devoluciones`
