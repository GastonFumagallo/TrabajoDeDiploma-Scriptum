# Cuenta corriente de clientes: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** vender fiado hasta el límite de cada cliente, cobrar la deuda y ver el estado de cada cuenta.

**Architecture:** lo fiado es un `PagoVenta` con un medio de tipo `CuentaCorriente`; los cobros van en una tabla nueva. El saldo
no se guarda: `CuentaCorrienteService` lo calcula con pagos, reintegros y cobros no anulados, con el cliente bloqueado cuando
va a decidir algo.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-22-cuenta-corriente-design.md`

## Global Constraints

- `Libreria` es la base real: no escribir en ella ni migrarla sin resguardo y visto bueno explícito. Las pruebas sólo usan bases
  terminadas en `_Pruebas`.
- No abrir ni commitear `Vista/appsettings.local.json`. No tocar los archivos sin seguimiento del usuario. Sin push, PR ni merge.
- Nunca `dotnet ef migrations remove -f` ni `migrations add --no-build`.
- Orden de bloqueo: **caja, cliente, venta, libros**. Las cajas cerradas no se modifican. Nada se borra: se anula con motivo.
- Servicios singleton con `Lazy`; textos en español; archivos con CRLF.
- El saldo se calcula en un solo lugar. Ninguna pantalla ni reporte repite la fórmula.
- Permisos: `VenderCuentaCorriente` y `CobrarCuentaCorriente`. Recibo: `RC-000123`.

## Review Focus

1. **Dos puestos le fían o le cobran al mismo cliente a la vez:** nunca pasa el límite ni se cobra más que la deuda (Tareas 2 y 3).
2. **Dar de baja al cliente mientras se le fía:** no queda un cliente inactivo con deuda nueva (Tarea 2).
3. **Anular la venta o devolver algo ya cobrado:** queda saldo a favor y no sale dinero de la caja (Tarea 4).
4. **Lo fiado en la caja:** no suma al efectivo ni figura como cobrado por otro medio; un cobro no cuenta como venta (Tarea 3).
5. **Anular un cobro en efectivo cuando la caja ya no tiene ese dinero:** se rechaza (Tarea 3).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Modelo/CobroCuenta.cs`, `Modelo/CuentaCorrienteDTOs.cs` (nuevos), `Modelo/{MetodoPago,Caja}.cs`, `Modelo/Contexto/Libreria.cs`, migración `CuentaCorriente` | Datos |
| `Controladora/CuentaCorrienteService.cs` (nuevo) | Saldo, resumen, cobros, anulación, recibo |
| `Controladora/{FacadeVentas,ControladoraMetodosPago,CajaService,DevolucionesService}.cs`, `Controladora/Abm/ClienteService.cs` | Venta, medios, caja, devoluciones, baja |
| `Controladora/{ReporteService,ControladoraVentas,ComponedorTicket}.cs` | Reporte, listado, recibo impreso |
| `Vista/FrmCuentaCorriente.*`, `Vista/FrmCobroCuenta.*` (nuevos), `Vista/{FrmGestionarClientes,FrmRealizarVenta,FrmGestionarVentas,FrmDevolucion,FrmGestionarReportes}.*`, `Vista/ControlCaja/{FrmCierreCaja,FrmHistorialCajas}.*` | Pantallas |

Cada tarea termina con las dos suites en PASS y `dotnet build LIBRERÍA.slnx` con 0 errores.

---

### Task 1: Datos y administración del medio

**Interfaces — Produces:**
- `TipoMedioPago.CuentaCorriente = 5`
- `CobroCuenta { COB_ID, CLI_ID, CAJ_ID, MP_ID, COB_Importe, COB_SaldoPosterior, COB_Fecha, COB_Usuario, COB_Observacion?, COB_Anulado, COB_FechaAnulacion?, COB_MotivoAnulacion?, COB_UsuarioAnulacion? }`, `static FormatearComprobante(int)`, `DbSet<CobroCuenta> CobrosCuenta`
- `Caja.CAJ_CobrosEfectivo`, `Caja.CAJ_CobrosOtrosMedios` (`decimal?`)
- `BaseDePruebas.HabilitarCuentaCorrienteAsync() : Task<int>` (activa el medio y devuelve su Id) y
  `CrearClienteAsync(decimal limite) : Task<int>`; los dos permisos nuevos entran en los de la sesión de pruebas.

- [ ] **Step 1: Pruebas que fallan.** `MigracionTests`: con ventas y límites cargados, migrar no los cambia; queda un único medio
  de tipo 5, con 0 % e inactivo; si ya existía uno llamado "Cuenta corriente", conserva su tipo y el nuevo se llama
  "Cuenta corriente (fiado)"; los permisos quedan en los grupos que tenían `RealizarVenta` (vender) y
  `RegistrarMovimientoCaja` (cobrar). `Down` se rechaza si hay cobros o pagos de ese tipo.
  `MetodosPagoTests`: no se crea un segundo medio de tipo 5, ni se cambia otro a ese tipo, ni el de ese tipo a otro; no se
  desactiva el último medio activo distinto de cuenta corriente.
- [ ] **Step 2: Implementar.** Claves foráneas sin cascada; `COB_Importe > 0` como restricción; índice `(CLI_ID, COB_Fecha)`.
  SQL de la migración que use columnas nuevas, dentro de `EXEC`. `CuentaCorrienteStrategy` como las demás.
- [ ] **Step 3: Script.** Regenerar `scripts/crear-base-de-datos.sql`; si ya se fusionó el arreglo del script, conservar su
  encabezado `SET` y su prueba.
- [ ] **Step 4: Verificar y commit** — `Datos de cuenta corriente`

### Task 2: Saldo y venta fiada

**Interfaces — Produces:**
- `EstadoCuenta(int ClienteId, string Cliente, decimal Limite, decimal Saldo) { decimal Disponible => Limite - Saldo }`
- `CuentaCorrienteService.ObtenerEstadoAsync(int clienteId, ct) : Task<EstadoCuenta>`
- `internal static BloquearClienteAsync(Libreria db, int clienteId, ct)` y
  `internal static SaldosAsync(Libreria db, IQueryable<Cliente> clientes, ct) : Task<Dictionary<int, decimal>>`
- `ResultadoVenta` sin cambios; el rechazo usa su `Mensaje`.

- [ ] **Step 1: Pruebas que fallan** (`CuentaCorrienteVentaTests`), con límite de $50.000 y libros de $10.000:

| Caso | Resultado |
|---|---|
| Fiar $30.000 | Saldo 30.000, disponible 20.000 |
| Después, $35.000 con $15.000 en efectivo y el resto fiado | Saldo 50.000, disponible 0 |
| Fiar con disponible igual al importe / un centavo menos | Acepta / rechaza |
| Recargo del 10 %, base $50.000 | Rechaza: son $55.000 |
| Consumidor Final o sin cliente | *"Para vender con cuenta corriente elegí un cliente."* |
| Límite 0 | *"… no tiene cuenta corriente."* |
| Supera el disponible | *"… tiene disponible $20.000,00 y se quieren fiar $30.000,00."* |
| Sin `VenderCuentaCorriente` | `AccesoDenegadoException` |
| Dos ventas de $30.000 a la vez | Una sola se registra; saldo 30.000 |
| Baja del cliente en paralelo con la venta | O se registra la venta y se rechaza la baja, o al revés |

  Un rechazo no deja venta, pago ni movimiento de stock.
- [ ] **Step 2: Implementar** en `RegistrarVentaAsync`: tras la caja, bloquear al cliente con `UPDLOCK` si algún pago es de tipo 5
  y leerlo **después** del bloqueo; controlar el límite con el importe ya calculado, antes de descontar stock.
  `ObtenerMediosPagoAsync` omite el medio si falta el permiso.
- [ ] **Step 3: Baja.** `ClienteService.CambiarEstadoAsync` bloquea al cliente y rechaza la baja con saldo distinto de cero:
  *"No se puede dar de baja: debe $…."* o *"… tiene $… a favor."*
- [ ] **Step 4: Verificar y commit** — `Vender con cuenta corriente`

### Task 3: Cobros y caja

**Interfaces — Produces:**
- `SolicitudCobro(int ClienteId, int CajaId, int MetodoPagoId, decimal Importe, string? Observacion, decimal SaldoEsperado)`
- `RegistrarCobroAsync(SolicitudCobro, ct) : Task<ResultadoCobro>` con `ResultadoCobro(int CobroId, decimal Importe, decimal SaldoPosterior)`
- `AnularCobroAsync(int cobroId, string motivo, ct)`
- `ObtenerResumenAsync(int clienteId, ct) : Task<ResumenCuenta>`; `ResumenCuenta(EstadoCuenta Estado, IReadOnlyList<RenglonCuenta> Renglones)`;
  `RenglonCuenta(DateTime Fecha, TipoRenglon Tipo, int OrigenId, string Comprobante, string Detalle, decimal Debe, decimal Pago, decimal Saldo, bool Anulado, string? MotivoAnulacion, bool PuedeAnular)`
- `ArqueoCajaDTO.CobrosEfectivo`, `CantidadCobros`, `CobrosOtrosMedios`

- [ ] **Step 1: Pruebas que fallan** (`CobrosCuentaTests`):
  - El ejemplo del diseño completo: saldos 30.000 → 50.000 → 25.000 → 15.000, y los mismos en el resumen.
  - Cobrar exactamente la deuda deja 0; un centavo más, $0, sin caja, con el medio de tipo 5 o con uno inactivo se rechaza.
  - Pagar con crédito (+10 %) $10.000 baja $10.000 la deuda.
  - Dos cobros del total a la vez: uno se registra; el otro recibe *"El saldo cambió: ahora es $…. Revisalo antes de cobrar."*
  - Cliente inactivo: se le puede cobrar.
  - Anular: vuelve a subir la deuda y conserva el renglón; se rechaza con la caja cerrada, sin motivo, dos veces, o en efectivo
    si no alcanza lo que hay en la caja.
  - Arqueo: caja con $1.000, venta fiada de $30.000 y cobro en efectivo de $10.000 → esperado $11.000, una venta, total vendido
    $30.000. El mismo cobro por transferencia → esperado $1.000 y $10.000 en otros medios.
  - Cerrar guarda los dos importes, y el historial los muestra sin recalcular.
- [ ] **Step 2: Implementar.** `TotalizarAsync` suma los cobros; `EfectivoEsperado` los incluye en `TotalesCaja` y en
  `ArqueoCajaDTO`. Los cobros bloquean caja y después cliente.
- [ ] **Step 3: Verificar y commit** — `Cobros de cuenta corriente y arqueo`

### Task 4: Devoluciones, anulaciones y comprobantes

**Interfaces — Produces:** `EsCuentaCorriente` en `PagoDevolvibleDTO` y `ReintegroDTO`; `ACuentaCorriente` en `VistaPreviaAnulacion` y
`ResultadoVenta` (separado de `PorOtrosMedios`); `ReciboCobroDTO` y `ComponedorTicket.Componer(ReciboCobroDTO, int)`;
`CuentaCorrienteService.GenerarReciboAsync(int cobroId, ct)`.

- [ ] **Step 1: Pruebas que fallan:**
  - Venta de $60.000, $20.000 en efectivo y $40.000 fiados; devolver la mitad: $10.000 de la caja y la deuda baja a $20.000.
  - Venta fiada y ya cobrada: devolver todo o anularla deja saldo a favor por ese importe, y el arqueo no cambia.
  - Ese saldo a favor se usa en la compra siguiente, también con límite 0.
  - Anular una devolución vuelve a subir la deuda aunque pase el límite.
  - `DevolucionesOtrosMedios` del arqueo no incluye lo que fue a la cuenta corriente.
  - El recibo muestra importe, medio y saldo posterior, y dice "ANULADO" si corresponde. Reimprimirlo no cambia el saldo.
- [ ] **Step 2: Implementar.**
- [ ] **Step 3: Verificar y commit** — `Devolver y anular ventas fiadas`

### Task 5: Listado y reporte

**Interfaces — Produces:** `MetricasVentas.TotalFiado`; `TipoReporte.CuentasCorrientes`;
`CuentaCorrienteReporteDTO { Cliente, Documento, Limite, Saldo, Disponible, UltimaCompra, UltimoCobro }`.

- [ ] **Step 1: Pruebas que fallan:** `TotalFiado` es lo vendido menos lo devuelto por ese medio, con los filtros vigentes; el
  reporte lista a quien tiene saldo distinto de cero, de mayor a menor deuda, incluidos los inactivos; total adeudado y saldo
  a favor van separados; un cobro no cambia ningún importe de los reportes de ventas.
- [ ] **Step 2: Implementar.** El reporte usa `SaldosAsync`.
- [ ] **Step 3: Verificar y commit** — `Reporte de cuentas corrientes`

### Task 6: Pantallas

- [ ] **Step 1: Venta.** Al elegir el medio, mostrar *"Disponible: $…"* del cliente, o el motivo en color de error. Se actualiza al
  cambiar de cliente, de medio o de importe, y descarta respuestas atrasadas. Registrar avisa antes de confirmar.
- [ ] **Step 2: `FrmCuentaCorriente`** como en el boceto del diseño, abierta desde *Gestionar clientes* con un botón visible con
  `CobrarCuentaCorriente` y deshabilitado para Consumidor Final. Cobro anulado, tachado y con motivo.
- [ ] **Step 3: `FrmCobroCuenta`:** importe (propone la deuda), medio y observación; en efectivo, recibido y vuelto sólo como ayuda
  en pantalla. Ofrece el recibo. Doble clic no registra dos veces.
- [ ] **Step 4: El resto.** Cierre e historial de caja con los cobros si los hay; textos de anulación y devolución; total fiado en
  *Gestionar ventas*; el reporte nuevo.
- [ ] **Step 5: Revisar** con capturas contra una base `_Pruebas`, a 1366×768 y a pantalla completa: venta fiada entera y dividida,
  rechazo por límite, cambio de cliente, cobro parcial y total, anulación, devolución, cierre y reporte.
- [ ] **Step 6: Commit** — `Pantallas de cuenta corriente`

### Task 7: Documentación y verificación

- [ ] **Step 1:** CU-01 y CU-02; `docs/CU-03-cobrar-cuenta-corriente.md` con el mismo formato; entrega final (quitar de
  Exclusiones, requerimientos y pantallas); `docs/diagramadeclases.puml`.
- [ ] **Step 2:** todas las suites, con las concurrentes tres veces, y la solución con 0 errores.
- [ ] **Step 3:** revisión final contra el diseño y el Review Focus. Lo importante se corrige con una prueba que falle primero.
- [ ] **Step 4:** confirmar que `Libreria` no tiene la migración `CuentaCorriente`.
- [ ] **Step 5: Commit** — `Documentación de cuenta corriente`
