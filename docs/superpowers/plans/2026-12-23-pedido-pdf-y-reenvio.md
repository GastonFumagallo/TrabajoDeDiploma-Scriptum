# Pedido en PDF, reenvío y reclamo: plan de implementación

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** mandar de nuevo un pedido, reclamar lo atrasado y tener la orden en PDF, con constancia de cada correo.

**Architecture:** `Servicios` arma y envía el correo sin conocer EF. `Controladora` genera el PDF en memoria y decide qué se puede enviar.
Cada envío exitoso es una fila de `EnviosOrden`, que reemplaza a `OR_FechaEnvioCorreo`.

**Tech Stack:** .NET 10, WinForms, EF Core 10, SQL Server, iTextSharp 5.5 (ya instalado), xUnit.

**Spec:** `docs/superpowers/specs/2026-12-23-pedido-pdf-y-reenvio-design.md`

## Global Constraints
- Textos y comentarios en español. Archivos CRLF.
- Bases descartables terminadas en `_Pruebas`; no tocar `Libreria` ni abrir `Vista/appsettings.local.json`.
- Ninguna prueba ni recorrido manda correos: se reemplaza `OrdenReposicionService.EnviarCorreo`.
- No incluir en commits `IMetodoPagoStrategy.cs` ni los documentos sin seguimiento. Agregar archivos por nombre. No subir nada.
- Ni el PDF ni el correo muestran costos.

## Review Focus
1. **Reenviar una orden recibida en parte:** el proveedor ve qué llegó y qué falta (Tarea 3).
2. **Títulos con letras fuera del alfabeto occidental** (`Dvořák`): se leen en el PDF (Tarea 2).
3. **El correo salió y falló el historial:** se avisa que no hay que repetirlo (Tarea 1 y 3).
4. **Texto con `<`, `&` o saltos de línea en la nota:** se ve tal cual y no rompe el correo (Tarea 3).
5. **El PDF está abierto en otro programa al guardarlo:** se informa y la orden queda como estaba (Tarea 4).

---

### Task 1: Historial de envíos

**Files:** Create `Modelo/EnvioOrden.cs`, migración `HistorialEnviosOrden`; Modify `Modelo/OrdenReposicion.cs`, `Modelo/Contexto/Libreria.cs`, `Modelo/InventarioDTOs.cs`,
`Controladora/OrdenReposicionService.cs`, `Vista/FrmOrdenReposicion.cs` (texto del estado), `scripts/{crear-base-de-datos,datos-de-prueba}.sql`; Test `MigracionTests`, `OrdenesCorreoTests`.

**Interfaces — Produces:**
- `EnvioOrden` con las columnas del diseño; `static class TipoEnvioOrden { Pedido = "PEDIDO"; Reclamo = "RECLAMO"; Describir(string) }`; `const int MaximoNota = 500`.
- `EnvioOrdenDTO { DateTime Fecha; string Tipo; string? Usuario; string? Email; string? Nota }`.
- `ObtenerEnviosAsync(int ordenId, CancellationToken ct = default)`: `List<EnvioOrdenDTO>`, el más nuevo primero.
- `OrdenReposicionDetalleDTO.UltimoEnvio` (`EnvioOrdenDTO?`) reemplaza a `FechaEnvioCorreo`.

- [ ] **Step 1: prueba** `MigracionTests.HistorialEnvios_ConservaLasFechas`: una orden con fecha de envío queda con un `PEDIDO` de esa fecha y usuario, email y nota en `NULL`; una sin fecha, sin filas. El control rechaza otro tipo. La vuelta recupera la fecha. Ida, vuelta e ida sin error.
- [ ] **Step 2: pruebas** en `OrdenesCorreoTests`: `EnvioCorrecto` deja un `PEDIDO` con usuario y email; `EnvioFallido` no deja ninguno; `CorreoEnviado_SinGuardarLaFecha` sigue avisando que no hace falta repetir (la base caída se simula también al insertar en `EnviosOrden`).
- [ ] **Step 3:** `dotnet test Pruebas.Integracion --filter "MigracionTests|OrdenesCorreoTests"`. Esperado: no compila.
- [ ] **Step 4:** implementar; crear la migración, que copia las fechas antes de borrar la columna; regenerar el script y correrlo dos veces en una base `_Pruebas` nueva y una vez sobre otra con la versión anterior. Agregar envíos a los datos de ejemplo. Repetir el paso 3. Esperado: pasa.
- [ ] **Step 5: commit** «Guardar cada correo enviado al proveedor».

### Task 2: Pedido en PDF

**Files:** Create `Controladora/PedidoPdf.cs`, `Pruebas/PedidoPdfTests.cs`; Modify `Controladora/OrdenReposicionService.cs`; Test `OrdenesCorreoTests`.

**Interfaces — Produces:**
- `sealed record DatosPedidoPdf(string Numero, DateTime Fecha, string Estado, string Proveedor, string? Cuit, string? Observaciones, DateTime? FechaPrometida, IReadOnlyList<(string Titulo, string? Codigo, int Cantidad)> Items)`.
- `static byte[] PedidoPdf.Crear(DatosPedidoPdf datos)`.
- `GenerarPdfAsync(int ordenId, CancellationToken ct = default)`: `(string NombreArchivo, byte[] Contenido)?`; nombre `OC-000123.pdf`, `null` si la orden no existe.

- [ ] **Step 1: pruebas** en `PedidoPdfTests`, leyendo el texto con `PdfReader`: aparecen número, proveedor, `Dvořák`, ISBN, cantidad, total de unidades y `Entrega prometida: 20/12/2026`; sin fecha, esa línea no está; *Pendiente* dice `BORRADOR`, *Cancelada* `CANCELADA` y *Solicitada* ninguna; con 200 libros repite el encabezado en cada página y no pierde ninguno; no aparece `$`.
- [ ] **Step 2: prueba** de integración `GenerarPdf`: usa los datos guardados; orden inexistente → `null`.
- [ ] **Step 3:** correr. Esperado: no compila. Implementar en A4 vertical con Arial de Windows incrustada (`IDENTITY_H`), o Helvetica si no está. Repetir. Esperado: pasa.
- [ ] **Step 4: commit** «Generar el pedido en PDF».

### Task 3: Reenviar y reclamar

**Files:** Modify `Servicios/{ServiciosOrdenReposicion.cs,Servicios.csproj}`, `Controladora/OrdenReposicionService.cs`; Create `Pruebas/CorreoReposicionTests.cs`, `Pruebas.Integracion/OrdenesReenvioTests.cs`.

**Interfaces — Consumes:** `EnvioOrden`, `PedidoPdf`. **Produces:**
- `SolicitudReposicionEmail` suma `Tipo`, `EsReenvio`, `FechaPrometida`, `DiasAtraso`, `Nota`, `Adjunto` (`(string Nombre, byte[] Contenido)?`), y cada ítem `Recibido`.
- `internal static string Asunto(SolicitudReposicionEmail)` y `ArmarCuerpo(SolicitudReposicionEmail)`, visibles para `Pruebas`.
- `EnviarCorreoAsync(int ordenId, int version, string tipo, string? nota, CancellationToken ct = default)`: `ResultadoOperacion`.

- [ ] **Step 1: pruebas** en `CorreoReposicionTests`: asuntos `Solicitud de reposición OC-000001`, `Reenvío: solicitud…` y `Reclamo de entrega OC-000001`, los tres terminados en ` - Librería SCRIPTUM`; "Recibido" y "Falta" sólo si llegó algo; el reclamo omite lo completo y dice la fecha y los días; la nota `<b>Hola & chau` sale escapada y los saltos de línea se conservan.
- [ ] **Step 2: pruebas** en `OrdenesReenvioTests`:
  - `Reenviar`: sale con PDF, queda un segundo `PEDIDO` con la nota; estado y versión no cambian.
  - `Reclamar`: con 6 de 10 recibidas reclama 4, sin adjunto, y queda un `RECLAMO`.
  - Rechazos sin enviar: borrador, *Recibida* y *Cancelada* (`"La orden está {estado} y no espera mercadería."`); reclamo sin atraso (`"La orden no está atrasada."`); sin email; nota de 501; versión vieja (`Desactualizada`); sin permiso.
  - `Falla`: devuelve el motivo y no guarda nada. `SalioSinGuardar`: éxito con `"no hace falta repetirlo"`.
  - `Emitir` adjunta el PDF, sin `BORRADOR`, con la fecha prometida.
- [ ] **Step 3:** correr. Esperado: no compila. Implementar: leer y validar, armar, enviar sin transacción e insertar la fila. `EmitirAsync` usa el mismo armado. Repetir y correr las dos suites. Esperado: 0 errores.
- [ ] **Step 4: commit** «Reenviar el pedido y reclamar lo pendiente».

### Task 4: Pantallas

**Files:** Modify `Vista/FrmOrdenReposicion.cs` y `.Designer.cs`; Create `Vista/DlgEnviarCorreo.cs`.

**Interfaces — Produces:** `DlgEnviarCorreo.Pedir(IWin32Window owner, OrdenReposicionDetalleDTO orden, string email, string tipo)`: `(bool Enviar, string? Nota)`.

- [ ] **Step 1:** botones a la derecha de la cabecera, según el diseño; "Ver envíos" usa `DlgGrilla`. "Reclamar" deshabilitado si no hay atraso.
- [ ] **Step 2:** "Guardar PDF" con `SaveFileDialog` y ofrecimiento de abrirlo; con cambios sin guardar pide guardar antes. Un error al escribir se informa con `ManejadorErrores`.
- [ ] **Step 3:** `dotnet build Vista`. Esperado: 0 errores. Recorrido con ventanas reales sobre una base `_Pruebas` y el correo reemplazado: guardar el PDF y mirarlo; reenviar con nota; reclamar una parcial atrasada; ver envíos; archivo bloqueado; sin permiso; modo recepción. Capturas a 125 % sin textos cortados.
- [ ] **Step 4: commit** «Guardar el PDF, reenviar y reclamar desde la orden».

### Task 5: Documentación

- [ ] **Step 1:** `CU-04` (flujos, excepciones, reglas y casos), `diagramadeclases.puml`, `Defensa-Iteracion-2-Reposicion.md` (pregunta 8: qué cubre el reenvío).
- [ ] **Step 2:** contrastar nombres y mensajes con el código usando `grep`.
- [ ] **Step 3: commit** «Documentar el PDF y los correos al proveedor».

**Al terminar:** revisión independiente de la rama. La migración de `Libreria` va aparte, con resguardo y autorización.
