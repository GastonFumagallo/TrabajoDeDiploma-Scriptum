# Ventas: controles y medios de pago configurables — Plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Que la caja cuadre al anular ventas de cajas cerradas, que los permisos de venta se exijan en el servicio y que los ajustes por medio de pago se configuren sin tocar código.

**Architecture:** Una migración agrega tipo y porcentaje a `MetodosPago`, y la caja del reintegro a `Ventas`. `FacadeVentas` sigue siendo la entrada única de registro y anulación. La lógica que hoy vive en formularios (ticket, cambios del carrito) pasa a clases puras de `Controladora` para poder probarla.

**Tech Stack:** .NET 10, WinForms, EF Core 10.0.8, SQL Server, xUnit 2.9.3.

**Spec:** `docs/superpowers/specs/2026-12-21-ventas-control-y-medios-de-pago-design.md`

## Global Constraints

- No cambia el importe de ventas registradas ni el arqueo de cajas cerradas.
- Los medios existentes conservan su ajuste: Efectivo 0, débito −5, crédito +10, transferencia −2, resto 0.
- Porcentaje de ajuste entre −50 y 50, `decimal(5,2)`. Nombre del medio: obligatorio, único, hasta 60 caracteres.
- Permisos: `RealizarVenta`, `AplicarDescuento`, `AnularVenta`, `GestionarMediosPago` (nuevo, solo Administrador).
- Orden de bloqueo en toda transacción: caja → venta → libros.
- Ninguna prueba escribe en `Libreria`. Las de integración solo corren si la base termina en `_Pruebas`.
- Nunca usar `dotnet ef migrations remove -f` ni `migrations add --no-build`.
- Aplicar la migración en `Libreria` requiere resguardo y visto bueno explícito del usuario. No es parte de este plan.
- Revisiones manuales: cambiar la base a `Libreria_Pruebas` en la copia de `appsettings.json` que queda en la carpeta `bin` de `Vista`, nunca en el archivo del proyecto, y confirmar la base antes de operar. Al terminar, recompilar con `--no-incremental` y verificar que la copia volvió a la original.
- Textos de pantalla en español. No se agregan paquetes a la aplicación.

## Review Focus

1. **Medio de efectivo con otro nombre** ("Contado"): admite vuelto y suma al efectivo del arqueo (Tarea 2).
2. **Anular una venta cuyo medio ya está desactivado**: se anula igual (Tarea 5).
3. **Sesión vencida al registrar o anular**: acceso denegado claro, no un error de referencia nula (Tarea 4).
4. **Libro dado de baja mientras está en el carrito**: se informa por su título y no se cobra (Tarea 6).
5. **Título larguísimo sin espacios en el ticket**: se parte; no se corta ni entra en un bucle (Tarea 7).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Modelo/MetodoPago.cs` | Entidad, `TipoMedioPago` y DTOs de gestión |
| `Modelo/Venta.cs`, `Modelo/Caja.cs`, `Modelo/CajaDTOs.cs` | Caja del reintegro y su foto en el arqueo |
| `Modelo/Migrations/*_VentasControlYMediosPago.cs` | Esquema, ajustes actuales y permiso nuevo |
| `Controladora/MetodoPagoStrategy/*` | Estrategias por tipo, con porcentaje |
| `Controladora/ControladoraMetodosPago.cs` | Reglas de gestión de medios |
| `Controladora/FacadeVentas.cs` | Permisos, usuario de sesión y anulación con reintegro |
| `Controladora/CajaService.cs` | Arqueo con reintegros |
| `Controladora/CambiosVenta.cs` (nuevo) | Describe qué cambió respecto del carrito |
| `Controladora/ComponedorTicket.cs` (nuevo) | Renglones y páginas del ticket |
| `Vista/FrmMetodosPago.*`, `FrmRealizarVenta.cs`, `FrmGestionarVentas.cs`, `FrmTickets.*`, `ControlCaja/*` | Pantallas |
| `Pruebas.Integracion/` (nuevo) | Pruebas contra `Libreria_Pruebas` |

---

### Task 1: Base de trabajo y proyecto de integración

**Files:**
- Create: `Pruebas.Integracion/Pruebas.Integracion.csproj`, `Pruebas.Integracion/appsettings.json`, `Pruebas.Integracion/BaseDePruebas.cs`, `Pruebas.Integracion/RegistrarVentaTests.cs`
- Modify: `LIBRERÍA.slnx`, `Controladora/Controladora.csproj` (`InternalsVisibleTo Include="Pruebas.Integracion"`)

**Interfaces:**
- Produces: clase `BaseDePruebas`, fixture de la colección `"Base"`:
  - `static void ExigirBaseDePruebas(string cadenaConexion)`: `InvalidOperationException` si `Initial Catalog` no termina en `_Pruebas`.
  - `Task ReiniciarAsync()`: vacía los datos de operación, y deja un usuario, Consumidor Final, un género y los medios de pago.
  - `void IniciarSesion(params string[] permisos)`: carga `Sesion.Instancia.Usuario` y `PermisoService` con un usuario sin grupo Administrador.
  - `void CerrarSesion()`
  - `Task<int> CrearLibroAsync(decimal precio, int stock)`
  - `Task<int> MedioAsync(string nombre)`: devuelve el `MP_ID`.
  - `Task<int> VenderAsync(int libroId, int cantidad, int medioId)`: registra con recibido suficiente y devuelve `VEN_ID`.

- [ ] **Step 1: Crear la rama y guardar lo pendiente**

Primero `git fetch` y `gh pr list --state all --limit 5`, para confirmar que nadie tocó ventas. Después:

```bash
git switch -c claude/ventas-control-medios-pago
git add -u
git add docs/CU-01-registrar-venta.md docs/superpowers
git diff --cached --stat
git commit -m "Singletons con Lazy, fachada de ventas y script de base al día"
```

Quedan sin agregar los `.docx` "(antes de …)", el `.bkp` y el resto de los archivos sin seguimiento. No borrar ninguno.

- [ ] **Step 2: Crear el proyecto**

`net10.0`, mismos paquetes de prueba que `Pruebas.csproj`, referencias a `Controladora` y `Modelo`. Su `appsettings.json` es propio, con copia `PreserveNewest`; tiene el mismo servidor que `Vista/appsettings.json`, `Database=Libreria_Pruebas` y la sección `Ventas` igual. No enlaza ningún archivo de `Vista`. Desactivar el paralelismo con `[assembly: CollectionBehavior(DisableTestParallelization = true)]`.

- [ ] **Step 3: Escribir las pruebas**

```csharp
[Theory]
[InlineData("Server=x;Database=Libreria")]
[InlineData("Server=x;Database=Libreria_Pruebas_Vieja")]
public void NoArrancaContraOtraBase(string cadena) =>
    Assert.Throws<InvalidOperationException>(() => BaseDePruebas.ExigirBaseDePruebas(cadena));

[Fact] public async Task RegistraVentaCompletaYDescuentaStock()
// 2 × $10.000 en efectivo, stock 5 → Exito; 1 Venta, 1 DetalleVenta, 1 PagoVenta de 20.000,
// 1 MovimientoStock de −2 con MOV_Referencia == Venta.FormatearComprobante(id); LIB_Stock == 3

[Fact] public async Task DosVentasDelUltimoEjemplar_SoloUnaSeRegistra()
// Task.WhenAll de dos registros con stock 1 → exactamente un Exito; LIB_Stock == 0; 1 Venta
```

- [ ] **Step 4: Implementar `BaseDePruebas`**

El constructor llama a `ExigirBaseDePruebas(ConfigurationHelper.GetConnectionString("DefaultConnection"))` **antes** de cualquier otra operación y después ejecuta `Database.Migrate()`. No borra la base entre corridas: `ReiniciarAsync` alcanza y es más rápido.

- [ ] **Step 5: Ejecutar**

Run: `dotnet test Pruebas.Integracion`
Expected: PASS, 4 pruebas. Describen el comportamiento actual, así que una falla es un hallazgo y se investiga antes de seguir.

- [ ] **Step 6: Commit** — `git commit -m "Pruebas de integración de ventas contra una base propia"`

---

### Task 2: Medios de pago con tipo y porcentaje

**Files:**
- Modify: `Modelo/MetodoPago.cs`, `Modelo/Venta.cs`, `Modelo/Caja.cs`, `Modelo/Contexto/Libreria.cs`, `Controladora/MetodoPagoStrategy/*`, `Controladora/CalculadoraVenta.cs`, `Controladora/CajaService.cs`, `Controladora/FacadeVentas.cs` (`EsEfectivo`), `Pruebas/CalculadoraVentaTests.cs`, `scripts/crear-base-de-datos.sql`, `scripts/datos-de-prueba.sql`
- Create: `Modelo/Migrations/*_VentasControlYMediosPago.cs`, `Controladora/MetodoPagoStrategy/AjustePorcentualStrategy.cs`, `Controladora/MetodoPagoStrategy/OtroMedioStrategy.cs`
- Test: `Pruebas.Integracion/MigracionTests.cs`

**Interfaces:**
- Produces:
  - `enum TipoMedioPago { Otro = 0, Efectivo = 1, Debito = 2, Credito = 3, Transferencia = 4 }`
  - `MetodoPago.MP_Tipo : TipoMedioPago`, `MetodoPago.MP_PorcentajeAjuste : decimal`
  - `Venta.CAJ_ReintegroID : int?` con navegación `VEN_CajaReintegro : Caja?`
  - `Caja.CAJ_ReintegrosEfectivo : decimal?`
  - `IMetodoPagoStrategy { decimal CalcularTotal(decimal subtotal); bool AdmiteVuelto { get; } }`
  - `abstract class AjustePorcentualStrategy(decimal porcentaje) : IMetodoPagoStrategy`, con `AdmiteVuelto` virtual en `false`; la heredan las cinco estrategias y solo `EfectivoStrategy` devuelve `true`.
  - `MetodoPagoStrategyFactory.Obtener(MetodoPago)` por `MP_Tipo`; `EsEfectivo(MetodoPago)`. Se elimina `EsEfectivo(string?)`.

- [ ] **Step 1: Adaptar y ampliar las pruebas unitarias**

El ayudante pasa a `Medio(TipoMedioPago tipo, decimal porcentaje, string nombre = "x")`. Los importes esperados de CN01 a CN12 no se tocan. `EstrategiaPorMedioDePago` pasa a recibir tipo y porcentaje. Agregar:

```csharp
[Theory]
[InlineData(-50, 5_000)]
[InlineData(6, 10_600)]
[InlineData(50, 15_000)]
public void OtroMedio_AplicaSuPorcentaje(int porcentaje, int total) =>
    Assert.Equal(total, CalculadoraVenta.Calcular(10_000m, 0m, Medio(TipoMedioPago.Otro, porcentaje), null, 0m).Total);

[Fact] public void EfectivoConOtroNombre_AdmiteVuelto() =>
    Assert.Equal(2_000m, CalculadoraVenta.Calcular(10_000m, 0m, Medio(TipoMedioPago.Efectivo, 0m, "Contado"), 12_000m, 0m).Vuelto);

[Fact] public void ElNombreNoInfluyeEnElCalculo() =>
    Assert.Equal(10_000m, CalculadoraVenta.Calcular(10_000m, 0m, Medio(TipoMedioPago.Otro, 0m, "Tarjeta de credito"), null, 0m).Total);
```

- [ ] **Step 2: Verificar que fallan** — `dotnet test Pruebas` no compila: falta `TipoMedioPago`.

- [ ] **Step 3: Implementar entidades, estrategias y calculadora**

`Total = subtotal × (1 + porcentaje / 100)`; el redondeo sigue en `CalculadoraVenta`, que usa `AdmiteVuelto` en vez de comparar nombres. `CajaService.TotalizarAsync` agrupa también por `MP_Tipo`. En `OnModelCreating`:
- CHECK `CK_MetodosPago_Ajuste`: `[MP_PorcentajeAjuste] BETWEEN -50 AND 50`.
- `VEN_CajaReintegro`: `WithMany()`, FK `CAJ_ReintegroID`, `Restrict`.

- [ ] **Step 4: Verificar** — `dotnet test Pruebas` → PASS.

- [ ] **Step 5: Escribir la prueba de migración**

Usa la base `Libreria_Migracion_Pruebas`, que se crea y borra en la misma prueba. El contexto cambia la cadena con `Database.SetConnectionString` y pasa por `ExigirBaseDePruebas`. Migra con `IMigrator` hasta `20261119180000_CompletarPermisos`, inserta medios por SQL y termina de migrar.

```csharp
[Fact] public async Task ConservaLosAjustesActuales()
// "Efectivo" → (Efectivo, 0)            " tarjeta de debito " → (Debito, −5)
// "Tarjeta de crédito" → (Credito, 10)  "TRANSFERENCIA" → (Transferencia, −2)
// "Mercado Pago" → (Otro, 0)
// Existe la acción GestionarMediosPago y no la tiene ningún grupo salvo Administrador
```

- [ ] **Step 6: Generar la migración**

Run: `dotnet ef migrations add VentasControlYMediosPago --project Modelo --startup-project Vista`

Revisarla a mano: debe agregar cuatro columnas, un índice, una FK y un CHECK, sin renombrar ni borrar nada. Agregar en `Up`, dentro de `EXEC(N'...')`, el `UPDATE` por `UPPER(LTRIM(RTRIM(MP_Nombre)))` con las variantes con y sin tilde. Agregar la acción sobre el formulario `FrmGestionarVentas` y asignarla al grupo Administrador, con el formato de `CompletarPermisos`. `Down` quita la acción y sus asignaciones.

- [ ] **Step 7: Verificar** — `dotnet test Pruebas.Integracion` → PASS.

- [ ] **Step 8: Actualizar los scripts**

Run: `dotnet ef migrations script --idempotent --project Modelo --startup-project Vista -o scripts/crear-base-de-datos.sql`
Expected: `git diff` muestra solo líneas agregadas al final.

En `datos-de-prueba.sql`, los cuatro `INSERT` de medios incluyen `MP_Tipo` y `MP_PorcentajeAjuste`. Probar los dos scripts seguidos en una base descartable `Libreria_Scripts_Pruebas`, con `sqlcmd -b` desde PowerShell, y borrarla al terminar.

- [ ] **Step 9: Commit** — `git commit -m "Medios de pago con tipo y porcentaje configurables"`

---

### Task 3: Gestión de medios de pago

**Files:**
- Modify: `Modelo/MetodoPago.cs`, `Controladora/ControladoraMetodosPago.cs`, `Controladora/BitacoraSeguridad.cs`, `Vista/FrmMetodosPago.cs`, `Vista/FrmMetodosPago.Designer.cs`, `Vista/FrmRealizarVenta.cs`
- Test: `Pruebas.Integracion/MediosPagoTests.cs`

**Interfaces:**
- Consumes: `TipoMedioPago`, `BaseDePruebas`.
- Produces:
  - `MetodoPagoListadoDTO { int Id; string Nombre; TipoMedioPago Tipo; decimal PorcentajeAjuste; bool Activo; bool TieneVentas; }`
  - `MetodoPagoEdicionDTO { int? Id; string Nombre; TipoMedioPago Tipo; decimal PorcentajeAjuste; }`
  - `Task<List<MetodoPagoListadoDTO>> ObtenerParaGestionAsync(CancellationToken ct = default)`
  - `Task<int> GuardarAsync(MetodoPagoEdicionDTO dto, CancellationToken ct = default)`
  - `Task CambiarEstadoAsync(int id, bool activo, CancellationToken ct = default)`
  - `const string PermisoGestionar = "GestionarMediosPago"`
  - Se eliminan `AgregarMetodo`, `ModificarMetodo`, `obtenerMetodosPago` y `obtenerMetodoPagoPorID`.

- [ ] **Step 1: Escribir las pruebas**

```csharp
SinPermiso_NoGuardaNiCambiaEstado        // AccesoDenegadoException en ambos; tabla sin cambios
NombreVacioRepetidoOLargo_SeRechaza      // "  ", " efectivo ", 61 caracteres → ValidacionException, clave "Nombre"
PorcentajeFueraDeRango_SeRechaza         // −50,01 y 50,01 → ValidacionException, clave "PorcentajeAjuste"
PorcentajeConTresDecimales_SeRechaza     // 5,125 → ValidacionException, clave "PorcentajeAjuste"
CambiarTipoConVentas_SeRechaza           // ReglaNegocioException; el tipo no cambia
CambiarPorcentajeConVentas_NoTocaLaVenta // guarda 12; VEN_AjusteMedioPago y VEN_Total anteriores iguales
DesactivarElUltimoActivo_SeRechaza       // ReglaNegocioException; sigue activo
CambiarPorcentaje_QuedaAuditado          // MEDIO_PAGO_MODIFICADO; el detalle contiene "10" y "12"
```

- [ ] **Step 2: Verificar que fallan** — no compila: faltan los DTO.

- [ ] **Step 3: Implementar el servicio**

`Exigir` va primero. La unicidad del nombre y la regla del último activo se controlan dentro de una transacción `Serializable`. Mensajes: *"Ya existe un medio de pago con ese nombre."*, *"El tipo no se puede cambiar porque el medio ya tiene ventas."*, *"Tiene que quedar al menos un medio de pago activo."* Eventos: `MEDIO_PAGO_CREADO` y `MEDIO_PAGO_MODIFICADO`, registrados después del commit.

- [ ] **Step 4: Verificar** — `dotnet test Pruebas.Integracion` → PASS.

- [ ] **Step 5: Rehacer la pantalla**

Según el boceto de la sección 3.5 del diseño, con `GrillaHelper`, `ValidadorFormulario` y `ManejadorErrores`. `cbTipo` se deshabilita si `TieneVentas`. El ejemplo *"Sobre $ 10.000 se cobran $ …"* usa `CalculadoraVenta` y se actualiza al escribir. El botón alterna entre Activar y Desactivar. En `FrmRealizarVenta`, `btnMediosPago.Visible` depende de `PermisoGestionar`.

- [ ] **Step 6: Compilar y revisar la pantalla** contra `Libreria_Pruebas`: alta de "Mercado Pago" con 6 %, edición, desactivación y nombre repetido.

- [ ] **Step 7: Commit** — `git commit -m "Gestión de medios de pago con permiso, reglas y auditoría"`

---

### Task 4: Permisos y usuario de la sesión

**Files:**
- Modify: `Modelo/VentaPOS.cs`, `Controladora/FacadeVentas.cs`, `Vista/FrmRealizarVenta.cs`, `Vista/FrmGestionarVentas.cs`
- Test: `Pruebas.Integracion/PermisosVentaTests.cs`

**Interfaces:**
- Produces: `Task<ResultadoVenta> AnularVentaAsync(int ventaId, string motivo, CancellationToken ct = default)`. `SolicitudVenta` ya no tiene `Usuario`.

- [ ] **Step 1: Escribir las pruebas**

```csharp
RegistrarSinPermiso_SeDeniega            // AccesoDenegadoException.Permiso == "RealizarVenta"; 0 ventas, stock igual
DescuentoSinPermiso_SeDeniega            // 10 % sin AplicarDescuento → Permiso == "AplicarDescuento"
SinDescuento_NoExigePermisoDeDescuento   // 0 % solo con RealizarVenta → Exito
AnularSinPermiso_SeDeniega               // Permiso == "AnularVenta"; la venta sigue vigente
SesionVencida_SeDeniega                  // CerrarSesion(); registrar y anular → AccesoDenegadoException
ElUsuarioSaleDeLaSesion                  // VEN_Usuario, VEN_UsuarioAnulacion y MOV_Usuario == usuario de sesión
```

- [ ] **Step 2: Verificar que fallan** — las de permiso no lanzan la excepción.

- [ ] **Step 3: Implementar**

`Exigir` se llama al principio de cada método, antes de `ValidarSolicitud`, que conserva su firma y sus pruebas. El usuario se lee una sola vez de `Sesion.Instancia.Usuario`; si es nulo, `AccesoDenegadoException("sesión iniciada")`, como en `CajaService`. En los dos formularios, `MostrarError` delega en `ManejadorErrores.Mostrar(this, ex, mensaje)`.

- [ ] **Step 4: Verificar** — `dotnet test Pruebas` y `dotnet test Pruebas.Integracion` → PASS.

- [ ] **Step 5: Commit** — `git commit -m "Ventas: permisos exigidos en el servicio y usuario tomado de la sesión"`

---

### Task 5: Anulación con reintegro en la caja abierta

**Files:**
- Modify: `Controladora/FacadeVentas.cs`, `Controladora/CajaService.cs`, `Modelo/VentaPOS.cs`, `Modelo/CajaDTOs.cs`, `Modelo/Caja.cs` (comentarios), `Vista/FrmGestionarVentas.cs`, `Vista/ControlCaja/FrmCierreCaja.cs`, `Vista/ControlCaja/FrmCierreCaja.Designer.cs`, `Vista/ControlCaja/FrmHistorialCajas.cs`
- Test: `Pruebas.Integracion/AnulacionYCajaTests.cs`

**Interfaces:**
- Consumes: `Venta.CAJ_ReintegroID`, `Caja.CAJ_ReintegrosEfectivo`, `TipoMedioPago.Efectivo`.
- Produces:
  - `ArqueoCajaDTO.ReintegrosEfectivo : decimal`, `ArqueoCajaDTO.CantidadReintegros : int`; `EfectivoEsperado => MontoInicial + VentasEfectivo - ReintegrosEfectivo`
  - `CajaHistorialDTO.ReintegrosEfectivo : decimal`
  - `record VistaPreviaAnulacion(decimal EfectivoAReintegrar, int? CajaId, string? Impedimento)`
  - `Task<VistaPreviaAnulacion> FacadeVentas.PrevisualizarAnulacionAsync(int ventaId, CancellationToken ct = default)`

- [ ] **Step 1: Escribir las pruebas**

Escenario común: caja 1 con fondo 0 y una venta de $10.000; se cierra; caja 2 con fondo $20.000.

```csharp
CajaOriginalAbierta_SaleDelArqueoSinReintegro // CAJ_ReintegroID null; ReintegrosEfectivo 0; Esperado == fondo
CajaCerrada_Efectivo_RestaEnLaCajaAbierta     // CAJ_ReintegroID == caja 2; Reintegros 10.000; Esperado 10.000
ElArqueoViejoNoCambia                         // columnas CAJ_* y CajaTotalesMedio de la caja 1 iguales
VentaSinCaja_Efectivo_UsaLaCajaAbierta        // CAJ_ID null → igual que caja cerrada
SinCajaAbierta_Efectivo_SeRechaza             // Exito false; venta vigente; stock igual
SinEfectivoSuficiente_SeRechaza               // caja 2 con fondo 9.999,99 → Exito false; nada cambia
EfectivoExacto_SeAcepta                       // caja 2 con fondo 10.000 → Esperado 0
CajaCerrada_Tarjeta_NoExigeCajaNiRestaEfectivo // sin caja abierta → Exito; CAJ_ReintegroID null
MedioDesactivado_SeAnulaIgual
AnularDosVecesALaVez_UnSoloReintegro          // un Exito; un movimiento ANULACION_VENTA; Reintegros 10.000
CerrarDuranteUnaAnulacion_NoQuedaAfuera       // WhenAll(cerrar caja 2, anular): si la anulación tuvo éxito,
                                              // CAJ_ReintegrosEfectivo == 10.000; si no, es 0 y la venta sigue vigente
CerrarDuranteUnaVenta_NoQuedaAfuera           // toda venta con ese CAJ_ID está en CAJ_TotalVentas
ElCierreGuardaLosReintegros                   // CAJ_ReintegrosEfectivo 10.000; el historial devuelve lo mismo
```

El cierre simultáneo puede rechazarse por diferencia sin explicar: la prueba manda observaciones siempre.

- [ ] **Step 2: Verificar que fallan** — `dotnet test Pruebas.Integracion --filter AnulacionYCaja`.

- [ ] **Step 3: Implementar el arqueo**

Los reintegros de una caja son la suma de `PAG_Monto` de los pagos en efectivo de ventas con ese `CAJ_ReintegroID`. Se calculan junto con `TotalizarAsync`, para que la vista previa y el cierre usen lo mismo. Un método interno `CajaService.EfectivoDisponibleAsync(Libreria db, Caja caja, CancellationToken ct) : Task<decimal>` da el saldo a la anulación. Al leer el historial, `null` vale 0.

- [ ] **Step 4: Implementar la anulación**

Dentro de la transacción, en este orden:
1. `BloquearCajaAbiertaAsync`; puede devolver null.
2. Leer la caja de la venta y su efectivo cobrado.
3. Hay reintegro si el efectivo es mayor a 0 y la caja de la venta no es la abierta.
4. Si hay reintegro, exigir caja y saldo.
5. `UPDATE` condicional actual, que además fija `CAJ_ReintegroID`.
6. Reponer stock como hoy.

Mensajes:
- *"Para devolver el efectivo de esta venta hace falta una caja abierta."*
- *"La caja abierta no tiene efectivo suficiente para reintegrar $X."*

`PrevisualizarAnulacionAsync` comparte las reglas 2 a 4 con la anulación mediante un método privado, sin bloquear ni escribir.

- [ ] **Step 5: Verificar** — `dotnet test Pruebas.Integracion` tres veces seguidas → PASS, por las pruebas concurrentes.

- [ ] **Step 6: Actualizar las pantallas**

- Anular: consulta la vista previa. Si hay impedimento, lo muestra y no sigue. Si hay reintegro, la confirmación agrega *"Se devuelven $X en efectivo de la caja #N."*
- Cierre: fila "Reintegros en efectivo" entre el total vendido y el esperado, con la cantidad de ventas; los controles de abajo bajan 26 px y el formulario crece lo mismo. El título del esperado pasa a "Efectivo esperado (inicial + ventas en efectivo − reintegros)". `Resumir` agrega la línea si hay reintegros.
- Historial: agrega la línea al detalle si es mayor a 0.

- [ ] **Step 7: Commit** — `git commit -m "Anular ventas de cajas cerradas descuenta el reintegro de la caja abierta"`

---

### Task 6: Carrito que se actualiza

**Files:**
- Create: `Controladora/CambiosVenta.cs`
- Modify: `Controladora/FacadeVentas.cs` (mensaje), `Vista/FrmRealizarVenta.cs`
- Test: `Pruebas/CambiosVentaTests.cs`, `Pruebas.Integracion/RegistrarVentaTests.cs`

**Interfaces:**
- Produces:
  - `record PrecioCarrito(int LibroId, string Titulo, decimal Precio)`
  - `static IReadOnlyList<string> CambiosVenta.DeLibros(IEnumerable<PrecioCarrito> carrito, IEnumerable<LibroCatalogoDTO> catalogo)`
  - `static string? CambiosVenta.DelMedio(MetodoPago antes, IEnumerable<MetodoPago> activos)`

- [ ] **Step 1: Escribir las pruebas**

Fijar `CultureInfo.CurrentCulture = es-AR` en la clase.

```csharp
PrecioDistinto     // ["Rayuela: $18.000,00 → $19.500,00"]
SinCambios         // lista vacía; DelMedio → null
LibroDadoDeBaja    // ["Rayuela: ya no está disponible"]
CambioDePorcentaje // "Tarjeta de crédito: +10,00 % → +12,00 %"
MedioDesactivado   // "Tarjeta de crédito: ya no está disponible"

// Integración
PrecioCambiado_RechazaYNoGuarda       // totalEsperado 10.000, precio nuevo 11.000 → Exito false; 0 ventas; stock igual
PorcentajeCambiado_RechazaYNoGuarda   // crédito de 10 a 12 → Exito false; 0 ventas
```

- [ ] **Step 2: Verificar que fallan** — no compila: falta `CambiosVenta`. Las dos de integración ya pueden pasar.

- [ ] **Step 3: Implementar `CambiosVenta`** y cambiar el mensaje del servicio a *"El total cambió desde que se armó el carrito (antes $X, ahora $Y). Revise la venta antes de cobrar."*

- [ ] **Step 4: Verificar** — `dotnet test Pruebas` → PASS.

- [ ] **Step 5: Conectar la pantalla**

`LineaCarrito.PrecioUnitario` pasa a `get; set;`. Ante un rechazo, el orden es: guardar los precios del carrito y el medio, recargar catálogo, medios y caja, calcular los cambios, actualizar los precios de las líneas, `Recalcular()` y recién entonces mostrar un único aviso con el mensaje del servicio y la lista de cambios. Un libro dado de baja conserva su precio y queda con `StockMaximo = 0`, así que la validación actual impide cobrarlo. Si el recibido lo escribió el cajero, se conserva.

- [ ] **Step 6: Revisar a mano** contra `Libreria_Pruebas`: cambiar por SQL un precio con el carrito armado; F5 avisa, el total se actualiza y el segundo F5 registra.

- [ ] **Step 7: Commit** — `git commit -m "El carrito se actualiza y avisa cuando cambian precios o ajustes"`

---

### Task 7: Ticket en varias páginas

**Files:**
- Create: `Controladora/ComponedorTicket.cs`
- Modify: `Vista/FrmTickets.cs`, `Vista/FrmTickets.Designer.cs` (evento `BeginPrint`)
- Test: `Pruebas/ComponedorTicketTests.cs`

**Interfaces:**
- Produces:
  - `enum EstiloLinea { Normal, Titulo, Total, Anulado }`
  - `record LineaTicket(string Texto, EstiloLinea Estilo = EstiloLinea.Normal, bool Centrada = false, bool UnirConSiguiente = false)`
  - `static IReadOnlyList<LineaTicket> ComponedorTicket.Componer(TicketVentaDTO ticket, int anchoCaracteres)`
  - `static IReadOnlyList<IReadOnlyList<LineaTicket>> ComponedorTicket.Paginar(IReadOnlyList<LineaTicket> lineas, int lineasPorPagina)`

- [ ] **Step 1: Escribir las pruebas**

```csharp
SesentaLibros_NoPierdeNinguno       // 40 líneas por página: la unión de páginas == Componer(...), en orden
NingunaPaginaSuperaElMaximo
ElTotalNoSeSeparaDelPago            // para lineasPorPagina de 10 a 40: "TOTAL", "Recibido" y "Vuelto" en la misma página
TituloLargo_BajaDeRenglon           // 100 caracteres con ancho 40: todo renglón ≤ 40 y no se pierde texto
PalabraLarguisimaSinEspacios_SeParte // 200 caracteres sin espacios, ancho 40 → 5 renglones
TicketCorto_UnaPagina
Anulado_MuestraMotivo               // contiene "COMPROBANTE ANULADO" y el motivo
IncluyeAtendio                      // contiene "Atendió: " + Usuario
```

- [ ] **Step 2: Verificar que fallan** — no compila: falta `ComponedorTicket`.

- [ ] **Step 3: Implementar**

`Componer` reemplaza a los textos duplicados de `MostrarTicket` y `printDocument1_PrintPage`, y absorbe `LineasDesglose` y `LineasPago`. `UnirConSiguiente` mantiene junto un bloque; si el bloque supera una página entera, se parte igual para que siempre avance.

- [ ] **Step 4: Verificar** — `dotnet test Pruebas` → PASS.

- [ ] **Step 5: Conectar `FrmTickets`**

La pantalla usa `Componer(ticket, 40)`. En la impresión, el ancho y las líneas por página se miden con Consolas 11 sobre `e.MarginBounds`. El logo va solo en la primera página y su alto se reserva como renglones vacíos al paginar. "Página N" se imprime desde la segunda, en un renglón reservado. `BeginPrint` reinicia el índice y `HasMorePages` sale de las páginas restantes. Las fuentes se liberan con `using`.

- [ ] **Step 6: Revisar a mano** en la vista previa un ticket de 3 libros y otro de más de 40; pasar páginas, cerrar y volver a abrir.

- [ ] **Step 7: Commit** — `git commit -m "Ticket en varias páginas, con títulos largos completos"`

---

### Task 8: Documentación y verificación final

**Files:**
- Modify: `docs/CU-01-registrar-venta.md`, `docs/SEGURIDAD.md`, `docs/Entrega-Final-SCRIPTUM.md`, `docs/diagramadeclases.puml`

- [ ] **Step 1: Actualizar los documentos**

- CU-01: tabla de permisos, A7 (exige `GestionarMediosPago`), E12 y RN-05 (tipo y porcentaje configurables).
- SEGURIDAD: pendientes 1 y 2 resueltos para ventas; siguen abiertos inventario, órdenes y ABM.
- Entrega final: anulación con reintegro, arqueo, medios de pago, Strategy, diagrama de clases y casos de prueba nuevos.
- Los `.docx`, el PDF y la copia de código en `entrega/` no se tocan; se le avisa al usuario.

- [ ] **Step 2: Verificación completa**

Run: `dotnet build LIBRERÍA.slnx`, y después `dotnet test Pruebas --no-build` y `dotnet test Pruebas.Integracion --no-build` en paralelo.
Expected: 0 errores y todas las pruebas en PASS.

- [ ] **Step 3: Recorrido manual** contra `Libreria_Pruebas`: abrir caja, vender, cerrar, abrir otra, anular la primera venta, cerrar y ver el reintegro en el historial. Repetir con un usuario sin permisos.

- [ ] **Step 4: Confirmar que la base real no cambió**: `Libreria` no tiene `VentasControlYMediosPago` en `__EFMigrationsHistory`.

`docs/Entrega-Final-SCRIPTUM.md` y `docs/diagramadeclases.puml` hoy no están en git: se agregan en este commit.

- [ ] **Step 5: Commit** — `git commit -m "Documentación de ventas: reintegros, permisos y medios de pago"`
