# Órdenes de reposición: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** órdenes de reposición con permisos, control de cambios simultáneos, patrón State y entregas parciales.

**Architecture:** `OrdenReposicion` delega sus transiciones en una clase por estado (`Modelo/EstadosOrden`).
`OrdenReposicionService` exige el permiso, bloquea la orden, compara la versión, llama al estado y guarda. Lo recibido vive en
tablas de recepciones y siempre se calcula.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-22-ordenes-de-reposicion-design.md`

## Global Constraints

- `Libreria` es la base real: no escribir en ella ni migrarla sin resguardo y visto bueno explícito. Las pruebas sólo usan bases
  terminadas en `_Pruebas`.
- No abrir ni commitear `Vista/appsettings.local.json`. No tocar los archivos sin seguimiento del usuario. Sin push, PR ni merge.
- Nunca `dotnet ef migrations remove -f` ni `migrations add --no-build`. SQL que use columnas nuevas, dentro de `EXEC(N'...')`.
- Ninguna prueba envía correos.
- Orden de bloqueo: **orden, después libros por `LIB_ID` ascendente**.
- Servicios singleton con `Lazy`; textos en español; archivos con CRLF.
- Permisos: `GenerarOrdenReposicion`, `RegistrarRecepcionOrden`, `CancelarOrden`. Estado nuevo: `RECIBIDA_PARCIAL`.
- Mensaje de versión: *"Otro usuario modificó la orden. Se cargaron los datos actuales."*
- El diseño habla de una migración. Acá son dos, `OrdenesControles` (Tarea 2) y `OrdenesEntregasParciales` (Tarea 4), para que
  cada tarea quede completa y probada. A la base real se aplican juntas.

## Review Focus

1. **La misma entrega cargada desde dos puestos:** suma stock una sola vez (Tarea 4).
2. **Un libro recibido a medias que vuelve a faltar:** Inventario sugiere descontando sólo lo pendiente (Tarea 4).
3. **Recibir una orden que incluye un libro o un proveedor dado de baja después de emitirla:** se recibe igual (Tarea 4).
4. **Error de red al enviar el correo, con la orden ya cancelada por otro:** no revive como Pendiente (Tarea 3).
5. **Usuario que sólo puede recibir y abre un borrador:** lo recibe sin poder editarlo (Tareas 2 y 5).

## Archivos

| Archivo | Responsabilidad |
|---|---|
| `Modelo/EstadosOrden/{EstadoOrdenBase,EstadoPendiente,EstadoSolicitada,EstadoRecibidaParcial,EstadoRecibida,EstadoCancelada,EstadosOrdenFactory}.cs` (nuevos) | Patrón State |
| `Modelo/OrdenReposicion.cs`, `Modelo/RecepcionOrden.cs` (nuevo), `Modelo/InventarioDTOs.cs`, `Modelo/Contexto/Libreria.cs`, dos migraciones | Datos |
| `Controladora/OrdenReposicionService.cs` | Operaciones y consultas |
| `Controladora/StockEnPedido.cs` (nuevo) | Unidades pendientes de llegar por libro, en un solo lugar |
| `Controladora/{InventarioService,ReporteService}.cs`, `Controladora/Abm/ProveedorService.cs` | Consumidores |
| `Vista/FrmOrdenReposicion.*`, `Vista/FrmGestionarInventario.*`, `Vista/FrmRecepcionesOrden.cs` (nuevo) | Pantallas |
| `Pruebas/EstadosOrdenTests.cs`, `Pruebas.Integracion/{OrdenesControlesTests,OrdenesCorreoTests,OrdenesRecepcionTests,ReportesOrdenesTests}.cs` (nuevos), `MigracionTests.cs`, `BaseDePruebas.cs` | Pruebas |

Verificación de cada tarea, con las dos suites en PASS y 0 errores de compilación:

```powershell
dotnet build LIBRERÍA.slnx
dotnet test Pruebas
dotnet test Pruebas.Integracion
```

---

### Task 1: Patrón State con los estados actuales

**Files:** Create `Modelo/EstadosOrden/*` (sin `EstadoRecibidaParcial`), `Pruebas/EstadosOrdenTests.cs`. Modify
`Modelo/OrdenReposicion.cs`, `Controladora/{OrdenReposicionService,InventarioService,ReporteService}.cs`,
`Controladora/Abm/ProveedorService.cs`.

**Interfaces — Produces:**

```csharp
public abstract class EstadoOrdenBase
{
    public abstract string Codigo { get; }
    public abstract string Descripcion { get; }
    public virtual bool EsActiva => false;
    public virtual bool PuedeEditar => false;      // ídem PuedeEmitir, PuedeRecibir, PuedeCancelar, PuedeCerrarConFaltante
    // Devuelven null si la transición se hizo, o el motivo del rechazo sin tocar la orden. Por defecto rechazan.
    public virtual string? Editar(OrdenReposicion o);
    public virtual string? Emitir(OrdenReposicion o, DateTime ahora);
    public virtual string? RevertirEmision(OrdenReposicion o);
    public virtual string? Recibir(OrdenReposicion o, DateTime ahora, string usuario, bool quedaPendiente);
    public virtual string? Cancelar(OrdenReposicion o, DateTime ahora, string usuario, string motivo);
    public virtual string? CerrarConFaltante(OrdenReposicion o, DateTime ahora, string usuario, string motivo);
}
public static class EstadosOrdenFactory
{
    public static IReadOnlyList<EstadoOrdenBase> Todos { get; }
    public static EstadoOrdenBase Obtener(string codigo);   // InvalidOperationException si no existe
}
```

- `OrdenReposicion.Estado` (`[NotMapped]`) y los seis métodos homónimos, que delegan en él.
- `EstadoOrden.Activos : IReadOnlyList<string>`, armado con `EsActiva`; `EstadoOrden.Descripcion` y `EsActiva` delegan en la fábrica.

- [ ] **Step 1: Prueba que falla**

```csharp
[Theory]   // editar, emitir, recibir, cancelar, cerrar
[InlineData(EstadoOrden.Pendiente,  true,  true,  true,  true,  false)]
[InlineData(EstadoOrden.Solicitada, false, false, true,  true,  false)]
[InlineData(EstadoOrden.Recibida,   false, false, false, false, false)]
[InlineData(EstadoOrden.Cancelada,  false, false, false, false, false)]
public void TablaDeTransiciones(string estado, bool editar, bool emitir, bool recibir, bool cancelar, bool cerrar)
{
    var e = EstadosOrdenFactory.Obtener(estado);
    Assert.Equal((editar, emitir, recibir, cancelar, cerrar),
        (e.PuedeEditar, e.PuedeEmitir, e.PuedeRecibir, e.PuedeCancelar, e.PuedeCerrarConFaltante));
    OrdenReposicion Orden() => new() { OR_Estado = estado };
    var hoy = new DateTime(2026, 12, 22);
    Assert.Equal((editar, emitir, recibir, cancelar, cerrar),
        (Orden().Editar() == null, Orden().Emitir(hoy) == null, Orden().Recibir(hoy, "ana", false) == null,
         Orden().Cancelar(hoy, "ana", "Sin stock") == null, Orden().CerrarConFaltante(hoy, "ana", "Agotado") == null));
}
```

  Además: `RechazoNoCambiaLaOrden` (estado y fechas iguales tras cancelar una Recibida); `CancelarExigeMotivo` (`"abc"` y
  `"     "` se rechazan; 5 caracteres se acepta); `EstadoDesconocidoEsError` (`Obtener("X")` lanza);
  `Activos` = Pendiente y Solicitada; `RevertirEmision` sólo funciona desde Solicitada, vuelve a Pendiente y limpia `OR_FechaSolicitud`.
- [ ] **Step 2: Ver que falla** — `dotnet test Pruebas --filter EstadosOrdenTests` no compila.
- [ ] **Step 3: Implementar las clases.** Rechazo por defecto: *"La orden está {descripción en minúsculas} y no se puede {acción}."*
  Motivo recortado y limitado a 250, como hoy.
- [ ] **Step 4: Usarlas.** Los filtros LINQ pasan a `EstadoOrden.Activos.Contains(o.OR_Estado)`; se elimina `EstadosActivos` del
  servicio. No cambia ninguna otra conducta.
- [ ] **Step 5: Verificar y commit** — `Patrón State en las órdenes de reposición`. Este commit incluye el diseño y este plan.

### Task 2: Permisos, usuario de sesión y versión

**Files:** Modify `Modelo/{OrdenReposicion,InventarioDTOs}.cs`, `Controladora/OrdenReposicionService.cs`,
`Vista/{FrmOrdenReposicion,FrmGestionarInventario}.cs`, `scripts/crear-base-de-datos.sql`, `Pruebas.Integracion/{BaseDePruebas,MigracionTests}.cs`.
Create migración `OrdenesControles`, `Pruebas.Integracion/OrdenesControlesTests.cs`.

**Interfaces — Produces:**
- `OrdenReposicion.OR_Version : int`, `[ConcurrencyCheck]`, inicial 0; `OR_FechaEnvioCorreo : DateTime?`
- `Version` en `OrdenReposicionDTO`, `OrdenReposicionDetalleDTO`, `GuardarOrdenSolicitud` y `RecepcionOrdenSolicitud`
- `OrdenReposicionService.PermisoGenerar`, `PermisoRecibir`, `PermisoCancelar`; `const string MensajeVersion`
- `EmitirAsync(int ordenId, int version, bool enviarEmail, ct)`, `CancelarAsync(int ordenId, int version, string motivo, ct)`,
  `GenerarBorradoresAsync(IEnumerable<int> libroIds, ct)`; desaparece `Usuario` de las solicitudes
- `ResultadoOperacion.Desactualizada : bool` y `static Conflicto(string mensaje)`
- `BaseDePruebas.CrearProveedorAsync(string empresa, params (int LibroId, decimal Precio)[] libros) : Task<int>` y
  `CrearOrdenAsync(int proveedorId, params (int LibroId, int Cantidad, decimal Costo)[] items) : Task<int>` (Pendiente, por el
  servicio); `static PermisosOrden`

- [ ] **Step 1: Preparar la base de pruebas.** `ReiniciarAsync` borra además órdenes, asociaciones, proveedores y
  `AuditoriaLibros`, antes que los libros.
- [ ] **Step 2: Pruebas que fallan** (`OrdenesControlesTests`):

```csharp
[Fact] public async Task DosEdiciones_GanaLaPrimera()
{
    var orden = (await Servicio.ObtenerOrdenAsync(id))!;
    Assert.True((await Servicio.GuardarAsync(Edicion(orden, cantidad: 7))).Exito);
    var segunda = await Servicio.GuardarAsync(Edicion(orden, cantidad: 9));
    Assert.True(segunda.Desactualizada);
    Assert.Equal("Otro usuario modificó la orden. Se cargaron los datos actuales.", segunda.Mensaje);
    Assert.Equal(7, (await Servicio.ObtenerOrdenAsync(id))!.Items.Single().CantidadPedida);
}
```

| Caso | Resultado |
|---|---|
| Guardar, generar, emitir, recibir y cancelar, cada una sin su permiso | `AccesoDenegadoException` con ese permiso; orden y stock iguales |
| Las mismas con la sesión cerrada | `AccesoDenegadoException` |
| Sólo `RegistrarRecepcionOrden`, sobre un borrador | Recibe |
| Crear, recibir y cancelar | `OR_Usuario`, `OR_UsuarioRecepcion`, `OR_UsuarioCancelacion` y `MOV_Usuario` = `cajero.pruebas` |
| Emitir, recibir o cancelar con versión vieja | `Desactualizada`, sin cambios |
| Recibir y cancelar a la vez con la misma versión | Una sola tiene éxito; el stock coincide con el estado final |

  En `MigracionTests`: desde `20261222141642_CuentaCorriente`, con los tres permisos ausentes y los grupos Administrador y
  Mostrador, migrar crea los tres y sólo Administrador los recibe; si ya existían y Mostrador los tenía, los conserva sin duplicar.
- [ ] **Step 3: Implementar.** Un método privado común, `BloquearAsync(db, ordenId, ct)`, con `UPDLOCK, ROWLOCK`, usado por las
  cuatro operaciones sobre una orden existente. Todas suman 1 a `OR_Version` y ninguna usa ya `ExecuteUpdateAsync` sobre la orden.
- [ ] **Step 4: Migración.** `dotnet ef migrations add OrdenesControles --project Modelo --startup-project Vista`. Los permisos
  cuelgan de `FrmGestionarInventario`. `Down` no borra permisos. Regenerar el script con
  `dotnet ef migrations script --idempotent --project Modelo --startup-project Vista -o scripts/crear-base-de-datos.sql`; el diff
  sólo agrega líneas.
- [ ] **Step 5: Pantallas.** `Editable` exige además `GenerarOrdenReposicion`. Con `Desactualizada`, mostrar el mensaje y recargar;
  se elimina la comparación con el texto "otro usuario". Las excepciones se muestran con `ManejadorErrores`.
- [ ] **Step 6: Verificar y commit** — `Permisos, usuario de sesión y versión en las órdenes`

### Task 3: Correo y borradores automáticos

**Files:** Modify `Controladora/OrdenReposicionService.cs`, `Modelo/InventarioDTOs.cs`, `Vista/{FrmOrdenReposicion,FrmGestionarInventario}.cs`.
Create `Pruebas.Integracion/OrdenesCorreoTests.cs`.

**Interfaces — Produces:**
- `internal Func<SolicitudReposicionEmail, CancellationToken, Task<string?>> EnviarCorreo { get; set; }` en el servicio; por
  defecto, `ServiciosOrdenReposicion.EnviarSolicitudReposicionAsync`. Las pruebas la reemplazan y la restauran al terminar.
- `OrdenReposicionDetalleDTO.FechaEnvioCorreo : DateTime?`
- `GenerarBorradoresAsync(IEnumerable<int> libroIds, ct) : Task<ResultadoBorradores>`;
  `ResultadoBorradores(IReadOnlyList<int> Ordenes, IReadOnlyList<string> SinProveedor, string? Error)`

- [ ] **Step 1: Pruebas que fallan:**

| Caso | Resultado |
|---|---|
| Durante el envío, leer la orden desde otro contexto | Ya está Solicitada |
| Envío correcto | Solicitada, con `OR_FechaEnvioCorreo` |
| El envío devuelve `"Sin conexión"` | Pendiente, sin fechas; el mensaje contiene "Sin conexión" |
| El envío lanza una excepción | Pendiente, y la excepción se propaga |
| Falla, y mientras tanto otro la canceló | Sigue Cancelada |
| Emitir sin correo | Solicitada, sin fecha de envío, y no se llama a `EnviarCorreo` |
| Proveedor sin correo, con `enviarEmail: true` | Rechazo sin cambiar el estado |
| Borradores para dos proveedores, uno con precio pactado negativo | `Error` nombra al proveedor; 0 órdenes en la base |
| Borradores para dos proveedores y un libro sin proveedor | 2 órdenes; el título en `SinProveedor` |

- [ ] **Step 2: Implementar.** Dos transacciones cortas, con el correo en el medio y `CancellationToken.None` desde que se
  confirma la primera. Se revierte sólo si la versión es la que dejó la emisión. Extraer de `GuardarAsync` el alta sobre un
  `Libreria` recibido, para que los borradores compartan una transacción.
- [ ] **Step 3: Pantalla.** *"Enviada por correo el dd/MM/yyyy HH:mm"* o *"Solicitada sin correo"* en `lblInfoEstado`; tras un
  correo fallido se recarga la orden antes de ofrecer marcarla igual, para usar la versión nueva.
- [ ] **Step 4: Verificar y commit** — `Emisión por correo y borradores todo o nada`

### Task 4: Entregas parciales

**Files:** Create `Modelo/RecepcionOrden.cs`, `Modelo/EstadosOrden/EstadoRecibidaParcial.cs`, `Controladora/StockEnPedido.cs`, migración
`OrdenesEntregasParciales`, `Pruebas.Integracion/{OrdenesRecepcionTests,ReportesOrdenesTests}.cs`. Modify
`Modelo/{OrdenReposicion,InventarioDTOs}.cs`, `Modelo/Contexto/Libreria.cs`, `Controladora/{OrdenReposicionService,InventarioService,ReporteService}.cs`,
`Vista/FrmOrdenReposicion.cs` (lo mínimo para compilar), `Pruebas/EstadosOrdenTests.cs`, `MigracionTests.cs`, los dos scripts.

**Interfaces — Produces:**
- `RecepcionOrden { REC_ID, OR_ID, REC_Fecha, REC_Usuario? (100), REC_Remito? (30), REC_Detalles }`,
  `DetalleRecepcion { DRE_ID, REC_ID, DOR_ID, DRE_Cantidad, DRE_Costo }`; `DbSet` `RecepcionesOrden` y `DetallesRecepcion`;
  `OrdenReposicion.OR_Recepciones`, `DetalleOrdenReposicion.DOR_Recepciones`, `OrdenReposicion.OR_MotivoCierre? (250)`.
  Se quitan `DOR_CantidadRecibida` y `DOR_CostoRecibido`.
- `EstadoOrden.RecibidaParcial = "RECIBIDA_PARCIAL"`, descripción "Recibida parcialmente"
- `DetalleOrdenReposicion.Pendiente(int pedida, int recibida) : int`, estático: nunca menor que 0
- `ItemOrdenDTO`: `YaRecibida`, `Pendiente`, `CantidadARecibir?`, `CostoARecibir?` (reemplazan a `CantidadRecibida` y `CostoRecibido`)
- `OrdenReposicionDTO.UnidadesRecibidas`; `OrdenReposicionDetalleDTO.MotivoCierre` y `MontoRecibido`
- `RecepcionOrdenSolicitud.Remito : string?`
- `CerrarConFaltanteAsync(int ordenId, int version, string motivo, ct) : Task<ResultadoOperacion>`
- `ObtenerRecepcionesAsync(int ordenId, ct) : Task<List<RecepcionDTO>>`;
  `RecepcionDTO { Fecha, Usuario, Remito, Unidades, Monto, Lineas }`, `LineaRecepcionDTO { Titulo, Cantidad, Costo, Subtotal }`
- `internal static StockEnPedido.PorLibroAsync(Libreria db, IReadOnlyCollection<int>? libroIds, int? excluirOrdenId, ct) : Task<Dictionary<int, int>>`

- [ ] **Step 1: Pruebas unitarias que fallan.** Fila `RecibidaParcial: false, false, true, false, true` en la tabla; recibir con y
  sin pendiente desde cada estado que lo permite; `Pendiente(10, 6) == 4`, `Pendiente(5, 7) == 0`; `Activos` incluye el nuevo.
- [ ] **Step 2: Pruebas de integración que fallan** (`OrdenesRecepcionTests`), con stock inicial 0 y 10 unidades pedidas a $100:

```csharp
[Fact] public async Task LaMismaEntregaDosVeces_SumaUnaSola()
{
    int version = (await Servicio.ObtenerOrdenAsync(id))!.Version;
    var r = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() => RecibirAsync(version, cantidad: 6))));
    Assert.Single(r, x => x.Exito);
    Assert.Single(r, x => x.Desactualizada);
    Assert.Equal(6, await StockAsync(libro));
}
```

| Caso | Resultado |
|---|---|
| 6 a $100 con remito `0001-123` y después 4 a $120 | Parcial y luego Recibida; stock 10; 2 recepciones; monto $1.080; 2 movimientos con `OC-…` |
| 6, luego 3, luego cerrar con *"Agotado en la editorial"* | Recibida, stock 9, motivo guardado, ningún movimiento nuevo |
| Dos libros de 5: llegan 7 y 3 | Parcial; pendientes 0 y 2 |
| Cancelar una parcial / cerrar una Solicitada | Rechazo, sin cambios |
| 0 unidades, ítem repetido, ítem de otra orden, costo negativo, remito de 31 caracteres | Rechazo, sin cambios |
| Libro y proveedor dados de baja después de emitir | Se recibe |
| Con y sin actualizar costos | Costo del libro y precio pactado cambian / no cambian |
| Recibidas 6 de 10 | `StockEnPedido` = 4; inventario `EnPedido` 4; con óptimo 10 y stock 6, sugerido 0; vendidas 3, sugerido 3 |
| Reabrir un borrador de 10 | Sus unidades no cuentan como pedidas en otras órdenes |
| Cerrar con faltante sin `CancelarOrden` | `AccesoDenegadoException` |

- [ ] **Step 3: Pruebas de reportes que fallan** (`ReportesOrdenesTests`): una orden parcial (6 de 10: 4 a $100 y 2 a $120) y una
  Recibida con faltante (8 de 10 a $100) del mismo proveedor → recibidas 14, monto $1.440, cumplimiento 80 %, activas 1,
  recibidas 1; el reporte de órdenes muestra 6 y $640 en la parcial.
- [ ] **Step 4: Prueba de migración que falla.** Desde `OrdenesControles`, con cuatro órdenes: completa, con faltante, solicitada y
  recibida sin unidades. Después: 2 recepciones con la fecha, el usuario, las unidades y los costos originales; motivo *"Cerrada con faltante
  (versión anterior)"* en la segunda y en la que no tiene unidades; mismo stock y misma cantidad de movimientos. `Down` recupera
  cantidades y costo promedio y pasa las parciales a `SOLICITADA`.
- [ ] **Step 5: Modelo y migración.** Claves foráneas: detalle→recepción en cascada, el resto `Restrict`; `DRE_Cantidad > 0`,
  `DRE_Costo >= 0`; índice por `OR_ID`. En `Up`: crear, copiar, comparar unidades y monto con `THROW` si difieren, y recién
  entonces quitar columnas. Costo copiado: `ISNULL(DOR_CostoRecibido, DOR_CostoUnitario)`; fecha: `ISNULL(OR_FechaRecepcion, OR_Fecha)`.
- [ ] **Step 6: Servicio.** `StockEnPedido` trae pedido y recibido de cada ítem activo y resta en memoria: SQL Server no admite una
  suma dentro de otra. Lo usan `InventarioService` y `SugerirItemsAsync`; el buscador de la orden recibe el catálogo sin contar la
  propia orden (`ObtenerInventarioAsync` suma el parámetro `int? excluirOrdenId = null`).
- [ ] **Step 7: Reportes.** Los montos recibidos salen de `DetallesRecepcion` en una consulta aparte, agrupada por proveedor u orden.
- [ ] **Step 8: Scripts.** Regenerar el de la base. En el de datos, la orden 1 pasa a tener su recepción y se agrega
  `OC-000004` parcial (recibida en parte, con su movimiento de stock). Correr los dos sobre una base `_Pruebas` nueva, y el
  primero dos veces.
- [ ] **Step 9: Verificar y commit** — `Entregas parciales de órdenes de reposición`

### Task 5: Pantallas

**Files:** Modify `Vista/FrmOrdenReposicion.*`, `Vista/FrmGestionarInventario.*`. Create `Vista/FrmRecepcionesOrden.cs`.

- [ ] **Step 1: Orden.** Columnas Pedido, Recibido, Pendiente, Llega y Costo como en la sección 5 del diseño. Al recibir, "Llega"
  propone lo pendiente. Campo de remito y casilla de costos sólo en ese modo. La confirmación avisa si se recibe de más y dice
  *"La orden queda abierta: faltan N unidad(es)."* o que quedará Recibida.
- [ ] **Step 2: Botones según `Estado.Puede…` y el permiso.** "Cerrar con faltante" pide el motivo con `DialogoMotivo`.
  Ninguna pantalla compara códigos de estado para habilitar acciones.
- [ ] **Step 3: `FrmRecepcionesOrden`:** arriba las entregas, abajo el detalle de la elegida. El botón se ve si hay alguna.
- [ ] **Step 4: Inventario.** Columna "Recibidas", filtro "Recibidas parcialmente", botón "Cerrar con faltante" y color propio del
  estado nuevo. El filtro usa pares código y texto, no el índice del combo.
- [ ] **Step 5: Revisar** con capturas contra una base `_Pruebas`, a 1366×768 y a pantalla completa: borrador con y sin permiso,
  emisión sin correo, dos entregas, recibir de más, cierre con faltante, lista de recepciones y dos ventanas sobre la misma orden.
- [ ] **Step 6: Verificar y commit** — `Pantallas de entregas parciales`

### Task 6: Documentación y verificación final

- [ ] **Step 1:** `docs/CU-04-gestionar-ordenes-de-reposicion.md` con el formato de CU-03; RF16 y RNF1 en
  `Entrega-Final-SCRIPTUM.md`; pendientes 1 y 2 de `SEGURIDAD.md`, sólo la parte de órdenes; `diagramadeclases.puml` y dos `.puml`
  nuevos en `docs/`: estados de la orden y patrón State.
- [ ] **Step 2:** `docs/Defensa-Iteracion-2-Reposicion.md`: problema, solución, State (contexto, estado abstracto, concretos),
  State frente a Strategy y frente a una tabla de transiciones, versión y bloqueo, y diez preguntas con respuesta.
- [ ] **Step 3:** los `.drawio` de `docs/diagramas/` no están en git y son del usuario: preguntarle antes de modificarlos.
- [ ] **Step 4:** las dos suites, con las pruebas concurrentes tres veces, y la solución con 0 errores.
- [ ] **Step 5:** revisión final contra el diseño y el Review Focus. Lo importante se corrige con una prueba que falle primero.
- [ ] **Step 6:** confirmar que `Libreria` no tiene ninguna de las dos migraciones.
- [ ] **Step 7: Commit** — `Documentación de órdenes de reposición`
