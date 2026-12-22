# Pagos combinados — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** cobrar una venta con uno o dos medios de pago, con la caja, las devoluciones, el ticket y los reportes al día.

**Architecture:** `CalculadoraVenta` recibe la lista de pagos y sigue siendo la única fórmula, para la pantalla y para el
registro. `PagosVenta` guarda cada pago con su ajuste y `Venta.MP_ID` queda vacío si la venta es combinada.
`CalculadoraDevolucion` reparte cada reintegro entre los pagos. Los importes filtrados por medio salen de los pagos y los
reintegros, no de la venta.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-21-pagos-combinados-design.md`

## Global Constraints

- Uno o dos pagos por venta, con medios distintos y activos. Con un solo pago, todo importe da lo mismo que hoy.
- El descuento manual se aplica antes que los ajustes de los medios.
- Importes `decimal(18,2)`, redondeo `MidpointRounding.AwayFromZero`.
- El orden de los pagos es el de carga: siempre `OrderBy(p => p.PAG_ID)`. Se muestran unidos con `" + "`.
- Orden de bloqueo: caja → venta → libros. Las cajas cerradas no cambian. Nada se borra.
- Errores de regla en ventas: `ResultadoVenta.Error`; en devoluciones: `ReglaNegocioException`. Textos en español.
- Ninguna prueba escribe en `Libreria`; las de integración exigen una base terminada en `_Pruebas`.
- Nunca `dotnet ef migrations remove -f` ni `migrations add --no-build`.
- Aplicar la migración en `Libreria` requiere resguardo y visto bueno del usuario. No es parte de este plan.
- No tocar `.docx`, PDF, `entrega/` ni archivos sin seguimiento. No abrir ni commitear `Vista/appsettings.local.json`.
- Antes de la Tarea 1: `git fetch` y revisar si `origin/master` avanzó o trae migraciones nuevas.

## Review Focus

1. **Devolver después de anular otra devolución, con centavos que no dan justo**: ningún medio pasa de lo que cobró (Tarea 1).
2. **Los precios o ajustes cambian con el pago dividido**: se rechaza, y la pantalla conserva los dos medios y el primer
   importe (Tareas 2 y 6).
3. **Quitar libros hasta que el primer importe cubre todo**: avisa y no registra (Tareas 1 y 6).
4. **Dos medios de tipo efectivo** (por ejemplo, pesos y dólares): lo recibido se compara con la suma de los dos (Tarea 1).
5. **Filtrar por un medio en una venta combinada**: los importes son sólo los de ese medio y la venta no se duplica (Tarea 5).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Controladora/CalculadoraVenta.cs`, `Controladora/MetodoPagoStrategy/*` | Importes con uno o dos pagos |
| `Controladora/CalculadoraDevolucion.cs` | Reparto del reintegro entre pagos |
| `Modelo/{VentaPOS,PagoVenta,Venta}.cs`, `Modelo/Contexto/Libreria.cs`, migración `PagosCombinados` | Datos |
| `Controladora/FacadeVentas.cs` | Registro y anulación |
| `Controladora/{CajaService,DevolucionesService}.cs`, `Modelo/DevolucionDTOs.cs` | Arqueo y reintegros |
| `Controladora/{ControladoraVentas,ReporteService,ComponedorTicket}.cs`, `Modelo/Ticket.cs` | Listado, reportes y comprobantes |
| `Vista/{FrmRealizarVenta,FrmDevolucion,FrmGestionarVentas}.*` | Pantallas |

Comandos de verificación, desde la raíz de la rama. Cada tarea termina con los dos en PASS y la solución con 0 errores:

```powershell
dotnet build LIBRERÍA.slnx
dotnet test Pruebas
dotnet test Pruebas.Integracion
```

---

### Task 1: Las cuentas

**Files:** Modify `Controladora/CalculadoraVenta.cs`, `Controladora/CalculadoraDevolucion.cs`, `Modelo/VentaPOS.cs`,
`Controladora/MetodoPagoStrategy/{IMetodoPagoStrategy,AjustePorcentualStrategy}.cs`. Test
`Pruebas/PagosCombinadosTests.cs` (nuevo), `Pruebas/CalculadoraDevolucionTests.cs`.

**Interfaces — Produces:**

```csharp
// IMetodoPagoStrategy
decimal CalcularBase(decimal importe);        // inversa de CalcularTotal: importe / (1 + ajuste)

// Modelo/VentaPOS.cs. Importe null = el resto (siempre en el último pago)
public sealed record PagoPropuesto(MetodoPago Metodo, decimal? Importe = null);
public sealed record PagoCalculado(MetodoPago Metodo, decimal Cubre, decimal Importe, decimal Recibido, decimal Vuelto)
{ public decimal Ajuste => Importe - Cubre; }
// CalculoVenta suma: IReadOnlyList<PagoCalculado> Pagos { get; init; } = []  y  string? ErrorPagos { get; init; }

// CalculadoraVenta. La versión actual, con un MetodoPago?, queda y llama a ésta
CalculoVenta Calcular(decimal subtotal, decimal porcentajeDescuento, IReadOnlyList<PagoPropuesto> pagos,
    decimal? montoRecibido, decimal tasaIva);

// CalculadoraDevolucion
public sealed record PagoCobrado(int PagoId, decimal Monto, decimal Reintegrado);
IReadOnlyDictionary<int, decimal> Repartir(IReadOnlyList<PagoCobrado> pagos, decimal total);   // clave: PagoId
```

- [ ] **Step 1: Pruebas que fallan** en `PagosCombinadosTests`. Efectivo 0 %, débito −5 %, crédito +10 %; sin IVA:

| Prueba | Datos | Esperado |
|---|---|---|
| `EfectivoYCredito` | base 60.000; efectivo 20.000, resto crédito; recibido 25.000 | importes 20.000 y 44.000; total 64.000; ajuste 4.000; vuelto 5.000 |
| `DebitoYEfectivo` | base 60.000; débito 19.000, resto efectivo | cubre 20.000; resto 40.000; total 59.000; ajuste −1.000 |
| `DescuentoManualPrimero` | subtotal 60.000 con 10 %; efectivo 14.000, resto crédito | total 58.000 (14.000 + 44.000) |
| `ElPrimerImporteNoCambia` | base 100; ajuste +7 %, importe 33,33; resto efectivo | cubre 31,15; resto 68,85; total 102,18 |
| `AjustesExtremos` | base 0,03; −50 % con importe 0,01; resto +50 % | cubre 0,02 y 0,01; importes 0,01 y 0,02 |
| `PrimerImporteFueraDeRango` | base 60.000; efectivo 0, 60.000 y 70.000 | `ErrorPagos` no nulo en los tres casos y ningún importe negativo |
| `RecibidoInsuficiente` | base 60.000; efectivo 20.000, resto crédito; recibido 19.999,99 | `PagoInsuficiente` |
| `DosEfectivos` | base 60.000; dos medios de tipo efectivo, 20.000 y resto; recibido 59.999 y 61.000 | insuficiente; vuelto 1.000 |
| `UnSoloPago_IgualQueAntes` | los casos `EstrategiaPorMedioDePago` por la versión con lista | mismos importes, un solo `PagoCalculado` |

- [ ] **Step 2: Pruebas que fallan** de `Repartir` en `CalculadoraDevolucionTests`. Pagos 20.000 (1) y 44.000 (2):

```csharp
Assert.Equal((10_000m, 22_000m), Reparto(P(1, 20_000m, 0m), P(2, 44_000m, 0m), total: 32_000m));
Assert.Equal((10_000m, 22_000m), Reparto(P(1, 20_000m, 10_000m), P(2, 44_000m, 22_000m), total: 32_000m));   // lo que queda
Assert.Equal((0m, 0.01m), Reparto(P(1, 0.01m, 0.01m), P(2, 0.02m, 0m), total: 0.01m));                       // tope del primero
```

  `SecuenciasAlAzar_RespetanLosTopes`: con `new Random(7)`, 2.000 ventas de dos pagos (de $0,01 a $500), cada una con hasta
  6 devoluciones y anulaciones al azar y una última por todo lo que queda. En cada paso, la suma del reparto es el total y
  cada pago queda entre 0 y su monto; al final, los dos quedan en su monto exacto.

- [ ] **Step 3: Correr** `dotnet test Pruebas`. Esperado: no compila por los tipos nuevos; con los tipos vacíos, FAIL.
- [ ] **Step 4: Implementar `Calcular`** con las fórmulas del spec. El recibido se imputa a los pagos en efectivo en orden: su
  importe a cada uno y lo que sobre o falte al último. `Recibido` y `Vuelto` del cálculo son las sumas. Con `ErrorPagos`, lo
  que cubre el resto se limita a 0. Texto: *"El importe con {medio} tiene que ser mayor a $0 y menor a {máximo}."*, donde
  máximo es la base con el ajuste de ese medio.
- [ ] **Step 5: Implementar `Repartir`:**

```csharp
decimal acumulado = pagos.Sum(p => p.Reintegrado) + total, cobrado = pagos.Sum(p => p.Monto), resto = total;
decimal pendienteSiguientes = cobrado - pagos.Sum(p => p.Reintegrado);
foreach (var p in pagos)
{
    decimal pendiente = p.Monto - p.Reintegrado;
    pendienteSiguientes -= pendiente;
    decimal objetivo = Proporcion(p.Monto, acumulado, cobrado) - p.Reintegrado;
    // Lo mínimo es lo que los pagos siguientes ya no pueden absorber; lo máximo, lo que a este le queda.
    decimal monto = Math.Clamp(objetivo, Math.Max(0m, resto - pendienteSiguientes), Math.Min(resto, pendiente));
    reparto.Add(p.PagoId, monto);
    resto -= monto;
}
```

- [ ] **Step 6: Correr** `dotnet test Pruebas`. Esperado: PASS, incluidas las anteriores sin cambios.
- [ ] **Step 7: Commit** — `Cálculo de pagos combinados`

### Task 2: Datos y registro

**Files:** Modify `Modelo/{VentaPOS,PagoVenta,Venta}.cs`, `Modelo/Contexto/Libreria.cs`, `Controladora/FacadeVentas.cs`,
`Vista/FrmRealizarVenta.cs` (sólo el armado de la solicitud), `scripts/crear-base-de-datos.sql`,
`scripts/datos-de-prueba.sql`. Create migración
`PagosCombinados`. Test `Pruebas/ValidarSolicitudTests.cs`,
`Pruebas.Integracion/{BaseDePruebas,MigracionTests,DevolucionesServiceTests}.cs`,
`Pruebas.Integracion/PagosCombinadosVentaTests.cs` (nuevo).

**Interfaces — Consumes:** Tarea 1. **Produces:**

```csharp
public sealed record PagoSolicitud(int MetodoPagoId, decimal? Importe = null);
// SolicitudVenta: IReadOnlyList<PagoSolicitud> Pagos reemplaza a MetodoPagoId; MontoRecibido queda
// Venta: int? MP_ID, MetodoPago? VEN_MetodoPago.   PagoVenta: decimal PAG_Ajuste (18,2)
// FacadeVentas
CalculoVenta CalcularVenta(decimal subtotal, decimal porcentajeDescuento, IReadOnlyList<PagoPropuesto> pagos, decimal? montoRecibido);
// BaseDePruebas
static SolicitudVenta SolicitudCombinada(int libroId, int cantidad, int medio1, decimal importe1, int medio2);
Task<int> VenderCombinadoAsync(int libroId, int cantidad, int medio1, decimal importe1, int medio2);
```

- [ ] **Step 1: Pruebas que fallan** de `ValidarSolicitud`. Sin pagos o con id 0: *"Seleccione un medio de pago."* (CB4).
  Dos veces el mismo medio: *"Los dos medios de pago tienen que ser distintos."* Tres pagos: *"Una venta admite hasta dos
  medios de pago."* Primer importe nulo o ≤ 0, o segundo con importe: *"Indique cuánto se paga con el primer medio."* Estas
  reglas van en `ValidarPagos`, así `ValidarSolicitud` conserva sus 7 caminos.
- [ ] **Step 2: Pruebas que fallan** en `PagosCombinadosVentaTests`, con un libro de $10.000 y seis unidades:
  - `Registra_DosPagos`: efectivo 20.000 + crédito, recibido 25.000. Venta con total 64.000, ajuste 4.000 y `MP_ID` nulo;
    pagos (20.000; recibido 25.000; vuelto 5.000; ajuste 0) y (44.000; 44.000; 0; 4.000), en ese orden.
  - `UnSoloMedio_GuardaElMedioYElAjuste`: crédito. `MP_ID` cargado y `PAG_Ajuste` igual a `VEN_AjusteMedioPago`.
  - `Rechaza` sin mover stock ni guardar nada: segundo medio inactivo, primer importe que cubre todo, recibido insuficiente y
    ajuste del crédito cambiado a 12 % con `totalEsperado` 64.000.
- [ ] **Step 3: Prueba que falla** en `MigracionTests`: desde `20261221221212_DevolucionesParciales`, con una venta a crédito
  (10.000 + 1.000) y su pago. Después de migrar, `PAG_Ajuste` es 1.000 y ni la venta ni el pago cambian. Volver a la
  migración anterior funciona sin ventas combinadas; con una, falla y no se pierde nada.
- [ ] **Step 4: Implementar** el modelo y `dotnet ef migrations add PagosCombinados --project Modelo --startup-project Vista`
  (o los proyectos con los que se generó la anterior). `Up`: `MP_ID` opcional, `PAG_Ajuste` con valor inicial 0 y
  `UPDATE p SET PAG_Ajuste = v.VEN_AjusteMedioPago FROM PagosVenta p JOIN Ventas v ON v.VEN_ID = p.VEN_ID`. `Down`, primero:
  `IF EXISTS (SELECT 1 FROM Ventas WHERE MP_ID IS NULL) THROW 50000, N'Hay ventas con pagos combinados: no se puede volver atrás.', 1;`
- [ ] **Step 5: Implementar** `RegistrarVentaAsync`: lee los medios, los exige activos, calcula y rechaza por `ErrorPagos` antes
  que por el recibido. Agrega un `PagoVenta` por `PagoCalculado`, en orden. Regenerar
  `scripts/crear-base-de-datos.sql` con `dotnet ef migrations script --idempotent` y probarlo dos veces sobre una base
  `_Pruebas` nueva. `scripts/datos-de-prueba.sql` carga el `PAG_Ajuste` de cada pago; probarlo sobre esa misma base.
- [ ] **Step 6: Correr** las dos suites. Esperado: PASS.
- [ ] **Step 7: Commit** — `Registrar ventas con dos medios de pago`

### Task 3: Caja y anulación

**Files:** Modify `Controladora/{CajaService,FacadeVentas}.cs`, `Modelo/VentaPOS.cs`, `Vista/FrmGestionarVentas.cs`. Test
`Pruebas.Integracion/PagosCombinadosCajaTests.cs` (nuevo).

**Interfaces — Consumes:** `VenderCombinadoAsync`. **Produces:** `VistaPreviaAnulacion` y `ResultadoVenta` suman
`decimal PorOtrosMedios`: lo cobrado sin efectivo, que se devuelve por fuera del sistema.

- [ ] **Step 1: Pruebas** con la venta de 20.000 en efectivo + 44.000 con crédito y una caja con $1.000 iniciales:
  - `Arqueo_CadaMedioLoSuyo`: efectivo 20.000 (1), crédito 44.000 (1), una sola venta y 21.000 de efectivo esperado. Al
    cerrar, `CajaTotalesMedio` guarda lo mismo.
  - `AnularEnLaMismaCaja`: el esperado vuelve a 1.000.
  - `AnularDesdeOtraCaja`: salen 20.000 de la abierta, `PorOtrosMedios` es 44.000 y la caja cerrada no cambia.
  - `AnularDesdeOtraCaja_SinEfectivo`: se rechaza por los 20.000, no por los 64.000.
- [ ] **Step 2: Correr.** Las de arqueo pasan de entrada, porque la caja ya suma por pago: confirmarlo rompiendo a propósito
  `Distinct()` y volviéndolo a poner. Las que usan `PorOtrosMedios` fallan.
- [ ] **Step 3: Implementar** `PorOtrosMedios` y el renglón de la confirmación y del aviso final:
  *"• {importe} se devuelven por {medios}, por fuera del sistema."* Corregir el comentario "un único pago por venta".
- [ ] **Step 4: Correr** las dos suites (PASS) y **commit** — `Caja y anulación con pagos combinados`

### Task 4: Devoluciones

**Files:** Modify `Controladora/DevolucionesService.cs`, `Modelo/DevolucionDTOs.cs`, `Modelo/Ticket.cs`,
`Controladora/ComponedorTicket.cs`, `Vista/{FrmDevolucion,FrmGestionarVentas}.cs`. Test
`Pruebas.Integracion/PagosCombinadosDevolucionTests.cs` (nuevo), `Pruebas/ComponedorTicketTests.cs`.

**Interfaces — Consumes:** `CalculadoraDevolucion.Repartir`, `PagoCobrado`. **Produces:**

```csharp
public sealed record PagoDevolvibleDTO(int PagoId, string Medio, bool EsEfectivo, decimal Monto, decimal Reintegrado);
public sealed record ReintegroDTO(int PagoId, string Medio, bool EsEfectivo, decimal Monto);
public sealed record ImporteMedioDTO(string Medio, decimal Importe);       // Modelo/Ticket.cs; lo usa también la Tarea 5
// DevolucionPreparadaDTO: IReadOnlyList<PagoDevolvibleDTO> Pagos reemplaza a EsEfectivo; MedioPago une los nombres
// ResultadoDevolucion(int DevolucionId, decimal Total, IReadOnlyList<ReintegroDTO> Reintegros, int CajaId)
// TicketDevolucionDTO: suma List<ImporteMedioDTO> Reintegros
IReadOnlyList<ReintegroDTO> DevolucionesService.Repartir(DevolucionPreparadaDTO datos, decimal total);   // sólo los mayores a 0
```

- [ ] **Step 1: Pruebas que fallan**, con la misma venta de seis libros:
  - `DevolverLaMitad`: tres libros. Reintegros de 10.000 y 22.000 contra sus pagos; de la caja salen 10.000.
  - `DevolverTodoEnPartes`: de a un libro. Cada pago termina en su monto exacto.
  - `AnularUnaIntermedia_YDevolverElResto`: ningún pago se pasa y los dos terminan en su monto.
  - `EfectivoInsuficiente_MiraSoloSuParte`: con $10.000 en la caja se puede devolver la mitad; con $9.999,99, no.
  - `ConMedioInactivo_SePuedeDevolver`.
  - Ticket: con un medio, *"Se devuelve por: Efectivo"* como hoy; con dos, un renglón por medio con su importe.
- [ ] **Step 2: Implementar** en `LeerAsync`: pagos por `PAG_ID`, con lo reintegrado por devoluciones vigentes. Registrar un
  `ReintegroDevolucion` por cada elemento de `Repartir`.
- [ ] **Step 3: Pantalla.** `FrmDevolucion` muestra y confirma un renglón por medio, y el aviso final de `FrmGestionarVentas`
  también. Con un solo medio, los textos no cambian.
- [ ] **Step 4: Correr** las dos suites (PASS) y **commit** — `Devolver ventas con pagos combinados`

### Task 5: Listado, ticket y reportes

**Files:** Modify `Controladora/{ControladoraVentas,ReporteService,ComponedorTicket}.cs`, `Modelo/{Venta,Ticket}.cs`. Test
`Pruebas.Integracion/ReportesPagosCombinadosTests.cs` (nuevo), `Pruebas/ComponedorTicketTests.cs`.

**Interfaces — Produces:** `VentaDTO.Medios : List<string>` y `MetodoPago => string.Join(" + ", Medios)`;
`TicketVentaDTO.Pagos : List<ImporteMedioDTO>`, y `MetodoPago` pasa a calcularse igual.

- [ ] **Step 1: Pruebas que fallan**, con la venta combinada (64.000, costo 30.000) y otra sólo en efectivo de un libro
  (10.000, costo 5.000):

| Consulta | Efectivo | Crédito | Sin filtro |
|---|---|---|---|
| Listado: ventas / total vendido | 2 / 30.000 | 1 / 44.000 | 2 / 74.000 |
| Listado: devuelto, tras devolver la mitad de la combinada | 10.000 | 22.000 | 32.000 |
| Reporte por medio: ventas / vendido | 2 / 30.000 | 1 / 44.000 | total de ventas concretadas: 2 |
| Período: vendido / costo | 30.000 / 14.375 | 44.000 / 20.625 | 74.000 / 35.000 |
| Período: unidades | 7 | 6 | 7 |
| Mejores clientes: total | 30.000 | 44.000 | 74.000 |

  Además: el listado muestra "Efectivo + Tarjeta de crédito" y `TotalVenta` 64.000 aunque haya filtro; devolver la venta
  completa deja su costo en 0 con cualquier filtro; el ranking de productos filtrado cuenta las 6 unidades enteras. En el
  ticket, un renglón por medio con su importe; con un solo medio queda como hoy.

- [ ] **Step 2: Implementar.** Filtro: `v.VEN_Pagos.Any(p => p.MP_ID == medio)`. Con filtro, los importes se suman de `PAG_Monto`
  y `RDV_Monto` de ese medio; sin filtro, de `VEN_Total` y `DEV_Total` como hoy. El costo se multiplica por
  `PAG_Monto / VEN_Total`, con la misma proporción para lo vendido y lo devuelto, y se redondea al final. Si `VEN_Total` es 0,
  la proporción es 1. `PorMedioAsync` agrupa pagos y reintegros por medio y cuenta ventas distintas. Todo se resuelve en SQL.
- [ ] **Step 3: Correr** las dos suites (PASS), con las pruebas de reportes anteriores sin cambios.
- [ ] **Step 4: Commit** — `Pagos combinados en el listado, los reportes y el ticket`

### Task 6: Pantalla de venta

**Files:** Modify `Vista/FrmRealizarVenta.{cs,Designer.cs}`, `Controladora/CambiosVenta.cs` si hace falta para avisar de los
dos medios.

**Interfaces — Consumes:** `FacadeVentas.CalcularVenta` con lista, `PagoSolicitud`.

El panel de cobro ya ocupa todo el alto. Por eso cada medio va en un renglón con su importe al lado, y no uno debajo del otro
como en el boceto del spec. Los renglones de importes se acercan de 36 a 30 px para hacer lugar:

```
Medio de pago (F4)        [+ Dividir pago (F7)]
[Efectivo       ▼] [   20.000,00 ] [⚙]
[Tarjeta créd.  ▼]    $ 44.000,00 (+10 %)       ← este renglón, sólo con el pago dividido
```

- [ ] **Step 1: Controles.** `btnDividir`, `numImporte`, `cbResto` y `lblResto`. Con un solo medio, `cbMetodoPago` ocupa todo el
  ancho y lo de abajo no se mueve. El botón alterna entre "Dividir pago (F7)" y "Quitar división (F7)", y se deshabilita con
  menos de dos medios activos o con el carrito vacío.
- [ ] **Step 2: Comportamiento.** Una propiedad `Pagos` arma la lista para el cálculo y para la solicitud. `cbResto` no ofrece el
  medio elegido arriba. Al dividir, el foco va a `numImporte`, vacío en 0. Cambiar el carrito o el descuento mantiene el
  importe y recalcula el resto. "Recibido" se habilita si algún pago es en efectivo y propone esa parte, no el total.
  `ErrorPagos` se muestra en `lblResto` en color de error, y registrar lo avisa y enfoca `numImporte`.
- [ ] **Step 3: Registrar.** La confirmación lista cada medio con su importe. Un rechazo conserva los dos medios, el primer
  importe y lo recibido; si uno quedó inactivo, se quita la división y se avisa. Registrar o cancelar vuelve a un solo
  medio. `SetProcesando` bloquea también los controles nuevos.
- [ ] **Step 4: Revisar** con capturas contra una base descartable `_Pruebas`, a 1366×768 y a pantalla completa: un solo medio,
  dividido con recargo y con descuento, importe fuera de rango, quitar libros con el pago dividido, F7 repetido, rechazo por
  cambio de precio, medio desactivado, sólo teclado, ticket, devolución parcial, anulación y cierre de caja.
- [ ] **Step 5: Commit** — `Dividir el pago en la pantalla de venta`

### Task 7: Documentación y verificación

- [ ] **Step 1:** `docs/CU-01-registrar-venta.md`: poscondiciones, flujo alternativo "Dividir el pago", excepciones, RN-05,
  RN-06, RN-08 y RN-12 (*"Cada venta tiene uno o dos pagos, con medios distintos."*) y F7. `docs/CU-02-devolver-libros.md`:
  A2, RN-04 y RN-05.
- [ ] **Step 2:** `docs/Entrega-Final-SCRIPTUM.md`: quitar los pagos combinados de Exclusiones, y actualizar RF10 a RF12, RF17,
  la pantalla de venta y las pruebas. `docs/diagramadeclases.puml`: `Venta "1" *-- "1..2" PagoVenta`,
  `Venta "0..*" -- "0..1" MetodoPago`, `PAG_Ajuste` y los métodos nuevos.
- [ ] **Step 3:** `dotnet build LIBRERÍA.slnx` con 0 errores, las dos suites en PASS y las concurrentes tres veces.
- [ ] **Step 4:** revisión final de toda la rama contra el spec y el Review Focus. Lo importante se corrige con una prueba que
  falle primero.
- [ ] **Step 5:** confirmar que `Libreria` no tiene `PagosCombinados` en `__EFMigrationsHistory`.
- [ ] **Step 6: Commit** — `Documentación de pagos combinados`
