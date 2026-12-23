# Órdenes de reposición: controles, estados y entregas parciales

**Estado:** aprobado el 22/12/2026 · Base: `master` en `e5b0dda`

## 1. Para qué

Que las órdenes de reposición tengan los mismos controles que ventas, que sus reglas de estado estén en un solo lugar
y que una orden siga abierta mientras el proveedor deba libros.

**Objetivos**

- Nadie crea, emite, recibe ni cancela sin permiso, y el usuario registrado es siempre el de la sesión.
- Dos personas no se pisan una orden ni cargan dos veces la misma entrega.
- Una orden admite varias entregas, y se sabe qué llegó en cada una.
- El patrón State queda aplicado a un problema real, para poder defenderlo.

**No incluye:** pagos y deuda con proveedores, devolver mercadería al proveedor, anular una recepción, adjuntar remitos,
reenviar el correo ni permisos del resto de Inventario.

**Sería un fracaso si** el stock no coincide con las recepciones, si cambia el stock o el monto de una orden ya recibida, o
si una prueba escribe en la base real.

## 2. Enfoques

**Reglas de estado**

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (elegido)** | Patrón State: una clase por estado | Cada estado reúne sus reglas; agregar uno no obliga a tocar los demás | Más clases |
| B | Tabla de transiciones permitidas | Muy corta | Dice si se puede, pero no qué hace cada estado |
| C | Seguir con comparaciones de texto | Nada que cambiar | Un estado nuevo obliga a revisar 9 archivos |

**Entrega parcial:** decidido por el usuario el 22/12/2026: la orden queda abierta esperando el resto. La alternativa era
cerrarla en la primera entrega, como hasta ahora.

**Dónde se guarda lo recibido**

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (propuesto)** | Tablas de recepciones; el total recibido se calcula | No puede desfasarse; conserva el costo de cada entrega | Hay que adaptar dos reportes |
| B | Además, un acumulado en cada ítem | Los reportes casi no cambian | Dato repetido, y un solo costo no representa entregas a distinto precio |

## 3. Estados

| Estado | Editar | Emitir | Recibir | Cancelar | Cerrar con faltante |
|---|---|---|---|---|---|
| Pendiente | Sí | Sí | Sí | Sí | — |
| Solicitada | — | — | Sí | Sí | — |
| **Recibida parcialmente** (nuevo) | — | — | Sí | — | Sí |
| Recibida | — | — | — | — | — |
| Cancelada | — | — | — | — | — |

- Recibir pasa a **Recibida** si no queda nada pendiente. Si falta algo, pasa a **Recibida parcialmente** o sigue ahí.
- Recibir desde Pendiente se conserva: es el pedido que se hizo sin emitir la orden.
- Una orden con libros recibidos no se cancela, porque ese stock ya entró. Se cierra con faltante, indicando un motivo de
  al menos 5 caracteres, y pasa a Recibida.
- Son **activas** Pendiente, Solicitada y Recibida parcialmente.
- El estado nuevo se guarda como `RECIBIDA_PARCIAL`.

### El patrón

- **Contexto:** `OrdenReposicion`. Delega en su estado las operaciones editar, emitir, recibir, cancelar y cerrar con faltante.
- **Estado abstracto:** `EstadoOrdenBase`, en `Modelo/EstadosOrden/`. Por defecto rechaza cada operación con un mensaje claro.
- **Estados concretos:** cinco clases, una por fila de la tabla. Cada una redefine solo lo que permite.
- La base sigue guardando el texto. Una fábrica simple obtiene la clase a partir de él, y un texto desconocido es un error.
- La pantalla pregunta al estado qué botones mostrar, en lugar de comparar textos.
- Los estados no acceden a la base ni envían correos: eso sigue en `OrdenReposicionService`.
- Las consultas SQL no pueden usar estas clases. El filtro "orden activa" se define una sola vez y lo comparten
  inventario, órdenes, proveedores y reportes.

## 4. Reglas

### 4.1 Permisos y usuario

| Operación | Permiso exigido en el servicio |
|---|---|
| Crear, editar, generar borradores y emitir | `GenerarOrdenReposicion` |
| Registrar recepción | `RegistrarRecepcionOrden` |
| Cancelar y cerrar con faltante | `CancelarOrden` |

- El usuario sale de la sesión. Se quita de las solicitudes y de los parámetros.
- Sin `GenerarOrdenReposicion`, un borrador se abre en solo lectura.
- Los tres permisos ya existen en la base actual, pero ninguna migración ni script los crea: en una instalación nueva
  faltarían. La migración los agrega si no están y se los asigna al grupo Administrador.

### 4.2 Dos personas a la vez

- La orden lleva un número de versión, como libros, clientes y proveedores. Todo cambio lo incrementa, incluida una segunda
  entrega parcial, que no cambia el estado.
- Cada operación envía la versión que vio el usuario. Si no coincide, se rechaza: *"Otro usuario modificó la orden. Se
  cargaron los datos actuales."* No se guarda nada.
- El servicio bloquea la orden, compara la versión, consulta el estado y recién entonces guarda.

La versión hace falta sobre todo por las entregas parciales. Hoy alcanza con que la orden ya esté Recibida para frenar una
carga repetida; con entregas parciales, la segunda carga parecería otra entrega válida.

### 4.3 Emisión por correo

1. La orden pasa a Solicitada, y eso se confirma en la base.
2. Se envía el correo, fuera de la transacción.
3. Si falla, la orden vuelve a Pendiente, solo si nadie la cambió mientras tanto. Se ofrece marcarla igual, como hoy.
4. Si se envía, se guarda la fecha de envío.

La pantalla distingue "Enviada por correo el …" de "Solicitada sin correo". Si la aplicación se cierra durante el paso 2, la
orden queda Solicitada sin fecha de envío, y se nota que hay que confirmar con el proveedor.

### 4.4 Generar borradores

- Se crean todos o ninguno, en una sola transacción. Si uno falla, se indica el proveedor y el motivo.
- Los libros sin proveedor se siguen informando.

### 4.5 Recepción

- Cada recepción guarda fecha, usuario, número de remito (opcional, hasta 30 caracteres) y, por libro, cantidad y costo.
- La pantalla propone lo **pendiente**: pedido menos recibido, nunca menor que cero.
- Exige al menos una unidad. Se rechazan ítems repetidos o que no sean de la orden.
- Se puede recibir más de lo pedido, como hoy, pero la confirmación lo avisa. Lo que sobra de un libro no compensa lo
  que falta de otro.
- Cada recepción suma stock, deja su movimiento con la referencia de la orden y, si se elige, actualiza los costos. Todo
  en una transacción.
- "En pedido" pasa a contar solo lo pendiente. Si no, un libro recibido a medias figuraría como cubierto y no se volvería
  a sugerir.
- Al reabrir un borrador, lo "ya pedido en otras órdenes" deja de contar la propia orden.

Ejemplo, con 10 ejemplares pedidos:

| Hecho | Recibido | Pendiente | Estado |
|---|---|---|---|
| Se emite | 0 | 10 | Solicitada |
| Llegan 6 con el remito 0001-123 | 6 | 4 | Recibida parcialmente |
| Llegan 3 | 9 | 1 | Recibida parcialmente |
| "Agotado en la editorial": se cierra con faltante | 9 | — | Recibida |

## 5. Pantalla

```
┌ Orden OC-000045      Estado: Recibida parcialmente ───────────────────┐
│ Proveedor: Distribuidora Sur        Enviada por correo el 10/12       │
│                                                                      │
│ Libro               Pedido   Recibido   Pendiente   Llega   Costo     │
│ Rayuela                 10          6           4   [  4]  [9.500]    │
│ Ficciones                5          5           0   [  0]  [8.200]    │
│                                                                      │
│ Remito [0001-00000124    ]   [x] Actualizar costos                    │
│                                                                      │
│ [Recepciones]  [Cerrar con faltante]  [Confirmar recepción] [Cancelar]│
└──────────────────────────────────────────────────────────────────────┘
```

- "Llega", su costo, el remito y la casilla se ven solo al registrar una recepción.
- **Recepciones** abre la lista de entregas: fecha, usuario, remito, unidades y monto, con el detalle de cada una.
- "Cerrar con faltante" está también en el listado de órdenes, junto a Cancelar.
- El listado suma la columna "Recibidas" y el filtro "Recibidas parcialmente". "Activas" incluye el estado nuevo.

## 6. Datos

Dos migraciones que se aplican juntas, `OrdenesControles` (versión, fecha de envío y permisos) y `OrdenesEntregasParciales` (el resto):

- **`RecepcionesOrden`:** orden, fecha, usuario y remito.
- **`DetallesRecepcion`:** recepción, ítem de la orden, cantidad (mayor que 0) y costo (0 o más).
- **`OrdenesReposicion`:** agrega versión, fecha de envío del correo y motivo de cierre con faltante. La fecha y el usuario
  de recepción pasan a ser los del último movimiento: última entrega o cierre.
- **`DetallesOrdenReposicion`:** quita cantidad y costo recibidos, después de copiarlos.

Conversión: cada orden Recibida con unidades genera una recepción con su fecha, usuario, cantidades y costos. Si llegó menos
de lo pedido, se completa el motivo "Cerrada con faltante (versión anterior)". No se generan movimientos de stock.

En la base actual hay 8 órdenes: 6 recibidas, 1 solicitada y 1 pendiente. Las 6 recibidas tienen unidades, así que todas se
convierten.

- La migración se detiene sin cambios si las unidades o el monto copiados no coinciden con los originales.
- La vuelta atrás suma las cantidades y usa el costo promedio: pierde el detalle por entrega.
- Se actualizan `scripts/crear-base-de-datos.sql` y `scripts/datos-de-prueba.sql`, con una orden parcial de ejemplo.
- Aplicarla en `Libreria` requiere un resguardo y el visto bueno del usuario. Todos los puestos se actualizan junto con la base.

## 7. Reportes

- Unidades y montos recibidos se calculan desde las recepciones, cada una con su costo.
- "Activas" incluye las parciales, y el gráfico por estado muestra el estado nuevo.
- El **cumplimiento** compara lo recibido y lo pedido solo en órdenes ya cerradas como Recibidas. Si no, una entrega
  parcial inflaría el porcentaje.
- El período sigue siendo el de la fecha de la orden, no el de cada entrega.

## 8. Pruebas

**Unitarias:** la tabla de la sección 3 completa (5 estados × 5 operaciones), que lo que muestra la pantalla coincida con lo
que el estado acepta, el cálculo de lo pendiente y un estado desconocido.

**Integración**, contra `Libreria_Pruebas`:

| Caso | Resultado esperado |
|---|---|
| Cada operación sin permiso o con la sesión vencida | Acceso denegado, sin cambios |
| Usuario registrado | El de la sesión, en la orden, la recepción y el stock |
| Dos ediciones del mismo borrador | Gana la primera; la segunda se rechaza |
| La misma entrega cargada dos veces a la vez | Una sola suma stock |
| Dos entregas parciales que completan la orden | Dos recepciones, stock correcto y Recibida |
| Sobra un libro y falta otro | Sigue parcial |
| Cancelar una orden parcial | Se rechaza |
| Cerrar con faltante | Recibida con motivo, sin mover stock |
| El correo falla | Vuelve a Pendiente |
| El correo falla y otro ya canceló | Sigue Cancelada |
| Falla uno de varios borradores | No se crea ninguno, y se indica cuál falló |
| "En pedido" de un libro recibido a medias | Solo lo pendiente |
| Reportes con una orden parcial | Montos por entrega; el cumplimiento no la cuenta |
| Migrar órdenes recibidas | Mismas unidades y montos, y mismo stock |

El envío de correo se reemplaza en las pruebas: ninguna envía correos reales.

**Manual:** borrador en solo lectura, dos entregas seguidas, cierre con faltante y lista de recepciones.

## 9. Documentación

- `CU-04-gestionar-ordenes-de-reposicion.md`, con el formato de los tres anteriores.
- RF16, RNF1 y casos de prueba en la entrega final; pendientes 1 y 2 de `SEGURIDAD.md`, en la parte de órdenes.
- Diagramas de estados, clases, secuencia de recepción y entidad-relación, más uno nuevo del patrón State.
- `Defensa-Iteracion-2-Reposicion.md`: el problema, por qué State y no una tabla, y preguntas probables.
- Los `.docx` y el `.pdf` quedan para el final, con el código aprobado.

## 10. Orden de trabajo

1. Patrón State con los cuatro estados actuales, sin cambiar el comportamiento.
2. Permisos, usuario de sesión y versión.
3. Correo y borradores automáticos.
4. Entregas parciales: migración, servicio, pantalla y reportes.
5. Documentación.

Todo en una rama propia. Cada migración se arma en su paso (2 y 4) y las dos se aplican juntas en la base real.

## 11. Decisiones propuestas

Las tomó Claude; se pueden cambiar al aprobar:

- Cerrar con faltante usa el permiso `CancelarOrden`, porque es renunciar a mercadería pedida.
- Recibir de más se permite con aviso.
- El remito es opcional.
- Una recepción no se anula: un error se corrige con un ajuste de stock.
- El correo se envía después de marcar la orden como Solicitada.
