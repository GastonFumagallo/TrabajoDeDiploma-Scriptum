# CU-01 — Registrar Venta

Especificación detallada del caso de uso central de **Scriptum** (Sistema de Gestión de Librería).
Redactada a partir del código real: `Vista/FrmRealizarVenta.cs`, `Vista/FrmGestionarVentas.cs`,
`Controladora/FacadeVentas.cs`, `Controladora/CalculadoraVenta.cs`, `Controladora/RegistroStock.cs`,
`Controladora/CajaService.cs` y `Controladora/MetodoPagoStrategy/`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-01 |
| **Nombre** | Registrar Venta |
| **Prioridad / Criticidad** | Alta — requerimiento core del negocio |
| **Actor principal** | Vendedor / Cajero (usuario con sesión iniciada) |
| **Actores secundarios** | Ninguno externo. La base de datos SQL Server participa como sistema de persistencia. |
| **Disparador** | El actor presiona "Realizar venta" en la pantalla *Gestionar ventas*. |

**Permisos requeridos (según el módulo de seguridad):**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarVentas` | Formulario | Habilita la sección *Ventas* del menú, desde donde se llega al punto de venta. |
| `RealizarVenta` | Acción | Hace visible el botón "Realizar venta". `FacadeVentas` lo vuelve a exigir al registrar. |
| `AplicarDescuento` | Acción (opcional) | Habilita el campo de descuento manual. Sin él, el descuento queda fijo en 0 %; `FacadeVentas` lo exige si la venta trae descuento. |
| `VenderCuentaCorriente` | Acción (opcional) | Ofrece "Cuenta corriente" entre los medios de pago (A13). `FacadeVentas` lo exige si la venta trae una parte fiada. |
| `GestionarMediosPago` | Acción (opcional) | Hace visible el botón para administrar los medios de pago (A7). |
| `AbrirCaja` | Acción (opcional) | Permite abrir la caja desde el mismo flujo si no hay ninguna abierta. |

**Descripción / Objetivo:**
Permite al cajero armar un carrito con uno o más libros, elegir cliente y medio de pago, y cobrar. El
sistema registra la venta con sus detalles y sus pagos, la asocia a la caja abierta y descuenta el stock de
cada libro, todo dentro de una única transacción. Al finalizar ofrece imprimir el ticket.

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada en el sistema.
2. El actor tiene el permiso de formulario `FrmGestionarVentas` y la acción `RealizarVenta`.
3. Existe **una caja abierta** (`CAJ_Estado = Abierta`). El sistema admite una sola caja abierta a la vez
   (índice único `UX_Cajas_UnaAbierta`). Si no hay ninguna, ver flujos **A1** y **E1**.
4. Existe al menos un medio de pago activo (`MP_Estado = true`).
5. Existe al menos un libro activo (`LIB_Activo = true`) con stock disponible.

> El cliente "Consumidor Final" no es precondición: si no existe, el sistema lo crea automáticamente al
> cargar la lista de clientes.

---

## 3. Postcondiciones

### 3.1 De éxito

1. Se persiste una **`Venta`** con fecha, cliente, medio de pago (vacío si se pagó con dos), subtotal, porcentaje y monto de descuento,
   ajuste por medio de pago, IVA, total, usuario que la registró y la caja abierta (`CAJ_ID`).
2. Se persiste un **`DetalleVenta`** por cada libro distinto, con cantidad, precio unitario y costo unitario
   vigentes en la base al momento de la venta.
3. Se persiste un **`PagoVenta`** por cada medio usado (uno o dos), con el monto, su recargo o descuento, lo recibido y
   el vuelto. Este registro, junto con el `CAJ_ID`
   de la venta, es lo que la caja totaliza al cerrar (la venta no genera un `MovimientoCaja`).
4. Se descuenta `LIB_Stock` de cada libro vendido.
5. Se persiste un **`MovimientoStock`** de tipo `VENTA` por cada libro, con stock anterior, stock resultante,
   usuario y el número de comprobante como referencia (formato `TK-000123`).
6. El sistema muestra el comprobante generado y el vuelto, limpia el carrito, vuelve a "Consumidor Final" y
   deja la pantalla lista para la venta siguiente.
7. Opcionalmente, se muestra el ticket de la venta.

### 3.2 De fallo

1. Si el sistema rechaza la venta por una regla de negocio o falla técnicamente, se hace **rollback** de la
   transacción: no queda venta, detalle, pago, descuento de stock ni movimiento de stock.
2. El carrito se conserva en pantalla para que el actor lo corrija y reintente.
3. Si el actor cancela antes de confirmar, no se envía nada a la base de datos.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | Presiona **"Realizar venta"** en *Gestionar ventas*. | |
| 2 | | Consulta la caja activa y verifica que haya una abierta. |
| 3 | | Abre el punto de venta y carga en paralelo: catálogo de libros activos, clientes activos, medios de pago activos y la caja activa. Muestra fecha, usuario y número de caja. Selecciona "Consumidor Final" como cliente y "Efectivo" como medio de pago por defecto. |
| 4 | Escribe en el buscador un texto (título, autor, editorial o ISBN) o lee un código de barras, y presiona Enter. | |
| 5 | | Si el texto coincide con un ISBN del catálogo, agrega **1 unidad** directamente al carrito (sigue en el paso 8). Si no, busca coincidencias: con una sola, la selecciona; con varias, muestra la lista de sugerencias (hasta 30) con precio y stock disponible. |
| 6 | Elige el libro de la lista (si hubo varias coincidencias), indica la cantidad y presiona **"Agregar"** o Enter. | |
| 7 | | Verifica que la cantidad no supere el stock disponible (stock del catálogo menos lo ya cargado en el carrito). |
| 8 | | Agrega la línea al carrito, o suma la cantidad a la línea existente si el libro ya estaba. Recalcula y muestra subtotal, descuento, ajuste por medio de pago, IVA y total. |
| 9 | Repite los pasos 4 a 8 por cada libro. | |
| 10 | Deja "Consumidor Final" o elige un cliente registrado. | |
| 11 | Selecciona el medio de pago. | |
| 12 | | Recalcula el total aplicando el ajuste del medio elegido (ver **RN-05**). Si es efectivo, habilita el campo "Monto recibido" y propone el total. |
| 13 | Si paga en efectivo, ingresa el monto recibido. | |
| 14 | | Calcula y muestra el vuelto (o cuánto falta). |
| 15 | Presiona **"Registrar venta"** (F5). | |
| 16 | | Valida en pantalla: carrito no vacío, caja abierta, cliente seleccionado, medio de pago seleccionado, ninguna cantidad por encima del stock y pago suficiente. |
| 17 | | Muestra una confirmación con cliente, medio de pago, cantidad de artículos, total y, en efectivo, recibido y vuelto. |
| 18 | Confirma. | |
| 19 | | Inicia una transacción y **bloquea la caja abierta** hasta el final. |
| 20 | | Revalida contra la base: cliente existente y activo, medio de pago existente y activo, libros existentes y activos. |
| 21 | | Recalcula los importes con los **precios actuales de la base** y verifica que el total coincida con el que vio el actor y que el pago lo cubra. |
| 22 | | Descuenta el stock de cada libro con una actualización condicional (solo si el stock alcanza). |
| 23 | | Guarda la `Venta`, sus `DetalleVenta` y un `PagoVenta` por medio, asociados a la caja. Luego guarda los `MovimientoStock` con el número de comprobante. |
| 24 | | Confirma la transacción (commit). |
| 25 | | Limpia el carrito, recarga el catálogo con el stock actualizado e informa: *"Venta TK-000123 registrada"*, con el vuelto si corresponde, y pregunta si desea imprimir el ticket. |
| 26 | Responde **Sí**. | |
| 27 | | Genera y muestra el ticket de la venta. Fin del caso de uso. |

---

## 5. Flujos alternativos

**A1 — No hay caja abierta y el actor puede abrirla** (paso 2)
1. El sistema informa que no hay caja abierta y pregunta si desea abrirla ahora.
2. Si el actor acepta y completa la apertura (requiere permiso `AbrirCaja`), el flujo continúa en el paso 3.
3. Si rechaza o la apertura no se completa, el caso de uso termina sin cambios.

**A2 — Venta a cliente registrado** (paso 10)
1. El actor escribe o elige un cliente activo de la lista (se muestra nombre y documento).
2. La venta se registra a nombre de ese cliente. El botón "Consumidor final" vuelve al cliente por defecto.

**A3 — Alta rápida de cliente** (paso 10)
1. El actor presiona "Nuevo cliente"; el sistema abre el formulario de alta de cliente.
2. Al guardar, el sistema recarga la lista y deja seleccionado el cliente nuevo. Si cancela, no cambia nada.

**A4 — Modificar el carrito** (entre los pasos 8 y 15)
1. El actor puede sumar o restar unidades (botones **+** / **−** o teclas `+` / `−`), editar la cantidad en
   la celda, o quitar la línea (botón "Quitar" o `Supr`).
2. El sistema no permite cantidades menores a 1 ni mayores al stock, y recalcula los importes.

**A5 — Aplicar descuento manual** (antes del paso 15)
1. Si el actor tiene el permiso `AplicarDescuento`, ingresa un porcentaje de descuento.
2. El sistema no permite superar el tope configurado (30 % por defecto) y recalcula el total.

**A6 — Medio de pago distinto de efectivo** (paso 11)
1. El sistema deshabilita "Monto recibido", que pasa a mostrarse como "Monto a cobrar" con el total exacto.
2. No hay vuelto. El flujo continúa en el paso 15.

**A7 — Administrar medios de pago** (antes del paso 15)
1. Si tiene el permiso `GestionarMediosPago`, el actor abre la administración de medios de pago desde el punto de
   venta. Puede dar de alta un medio, cambiar su nombre o su porcentaje de ajuste, y activarlo o desactivarlo.
2. Al cerrarla, el sistema recarga la lista de medios activos y conserva el seleccionado si sigue activo.

**A8 — No imprimir el ticket** (paso 26)
1. El actor responde **No**. La venta queda registrada igual.
2. Puede imprimir el último ticket más tarde con "Imprimir" (F8) o desde *Gestionar ventas*.

**A9 — Cancelar la venta en curso** (en cualquier momento antes del paso 18)
1. El actor presiona "Cancelar" o `Esc`.
2. Si el carrito tiene líneas, el sistema pide confirmación (*"¿Descartar la venta en curso?"*).
3. Al confirmar, limpia el carrito y los campos. No se persiste nada.

**A10 — No confirmar el cobro** (paso 18)
1. El actor responde **No** en la confirmación. El sistema vuelve al carrito sin cambios.

**A11 — Salir con una venta en curso**
1. Si el actor intenta salir del punto de venta con líneas en el carrito, el sistema pregunta si desea
   descartar la venta. Si responde que no, permanece en la pantalla.

**A12 — Dividir el pago entre dos medios** (pasos 11 a 14)
1. El actor presiona "Dividir pago" (F7). El sistema agrega un segundo medio, distinto del primero.
2. El actor ingresa cuánto se cobra con el primer medio. El sistema calcula cuánto falta y lo asigna al segundo, cada uno con
   su propio recargo o descuento (ver **RN-06**).
3. Si uno de los dos es efectivo, "Recibido en efectivo" propone sólo esa parte y el vuelto sale de ella.
4. Si cambia el carrito o el descuento, el importe del primer medio se mantiene y se recalcula el resto.
5. "Quitar división" (F7) vuelve a un solo medio. El flujo continúa en el paso 15; la confirmación muestra los dos importes.

**A13 — Vender con cuenta corriente** (paso 11, o el segundo medio de A12)
1. El actor elige un cliente registrado y el medio "Cuenta corriente". El sistema muestra cuánto tiene disponible, en rojo si no
   alcanza.
2. La confirmación agrega en cuánto queda la cuenta corriente del cliente. No entra dinero a la caja.
3. Puede fiarse sólo una parte y cobrar el resto con otro medio (A12). La deuda se cobra después (CU-03).

---

## 6. Flujos de excepción

**Detectados en pantalla** (el sistema avisa y no avanza):

| # | Paso | Condición | Mensaje / respuesta |
|---|---|---|---|
| E1 | 2 | No hay caja abierta y el actor no tiene `AbrirCaja`. | *"No hay una caja abierta. Pedile a un responsable que la abra para poder vender."* Fin del caso de uso. |
| E2 | 5 | No hay coincidencias para el texto buscado. | *"No se encontró ningún libro para …"* |
| E3 | 6 | Se intenta agregar sin haber seleccionado un libro. | *"Busque y seleccione un libro primero."* |
| E4 | 7 | La cantidad supera el stock disponible. | *"Stock insuficiente de '…': disponible N"* o *"Sin stock disponible de '…'"*. No se agrega. |
| E5 | 16 | El carrito está vacío. | *"Agregue al menos un libro a la venta."* |
| E6 | 16 | La caja mostrada en pantalla ya no está abierta. | *"No hay una caja abierta: no se pueden registrar ventas…"* |
| E7 | 16 | Efectivo con monto recibido menor al total. | *"El monto recibido ($…) no cubre el total ($…)."* Con el pago dividido se compara con *"la parte en efectivo"*. |
| E17 | 16 | Pago dividido con un importe en cero, o que ya cubre todo. | *"El importe con … tiene que ser mayor a $0 y menor a $…."* |
| E18 | 16 y 19 | Se quiere fiar a Consumidor Final. | *"Para vender con cuenta corriente elegí un cliente."* |
| E19 | 16 y 19 | El cliente no tiene límite, o lo fiado supera su disponible. | *"… no tiene cuenta corriente."* / *"… tiene disponible $… y se quieren fiar $…."* |

**Detectados al registrar** (rollback; el sistema muestra *"La venta NO se registró"*, recarga el catálogo,
los medios de pago y la caja, y conserva el carrito con los precios actualizados):

| # | Paso | Condición | Mensaje |
|---|---|---|---|
| E8 | 19 | La caja se cerró desde otro puesto antes de registrar. | *"No hay una caja abierta. Abrí la caja desde Ventas antes de registrar ventas."* |
| E9 | 20 | El cliente fue eliminado o dado de baja. | *"El cliente seleccionado ya no existe."* / *"…está dado de baja."* |
| E10 | 20 | El medio de pago ya no existe o está inactivo. | *"El medio de pago seleccionado no existe o está inactivo."* Si el pago estaba dividido, se quita la división y se avisa. |
| E11 | 20 | Un libro del carrito ya no existe o fue dado de baja. | *"Uno o más libros del carrito ya no existen."* / *"'…' está dado de baja y no se puede vender."* |
| E12 | 21 | El total cambió porque se modificaron precios o el ajuste del medio de pago. | *"El total cambió desde que se armó el carrito (antes $…, ahora $…). Revise la venta antes de cobrar."*, con la lista de lo que cambió (por ejemplo, *"Rayuela: $18.000,00 → $19.500,00"*). El carrito queda con los valores nuevos. |
| E13 | 22 | Otra venta simultánea consumió el stock. | *"Stock insuficiente para '…'."* |
| E14 | 19–24 | Error técnico (conexión, base de datos). | *"No se pudo registrar la venta. No se guardó ningún cambio; puede reintentar."* |
| E16 | 19 | La sesión venció o el actor no tiene `RealizarVenta` (o `AplicarDescuento`, si hay descuento). | Se informa que no tiene permiso para la operación. No se inicia la transacción. |

**Posterior al registro:**

| # | Paso | Condición | Respuesta |
|---|---|---|---|
| E15 | 27 | Falla la generación del ticket. | *"La venta está registrada, pero no se pudo generar el ticket. Puede reimprimirlo desde Gestionar ventas."* La venta **no** se revierte. |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | No se puede registrar una venta sin una caja abierta. Toda venta queda asociada a la caja abierta al momento de registrarla. |
| RN-02 | Solo puede haber una caja abierta a la vez. |
| RN-03 | Si no se elige cliente, la venta se registra a nombre de "Consumidor Final". |
| RN-04 | El descuento manual va de 0 % al tope configurado en `Ventas:DescuentoMaximoPorcentaje` (30 % por defecto) y requiere el permiso `AplicarDescuento`. |
| RN-05 | El medio de pago ajusta el total sobre la base ya descontada. Si se paga con dos medios, cada uno ajusta sólo la parte que cubre. Cada medio tiene un **tipo** (efectivo, débito, crédito, transferencia, cuenta corriente u otro) y un **porcentaje de ajuste** configurable entre −50 % y +50 %. Valores iniciales: efectivo 0 %, débito −5 %, crédito +10 %, transferencia −2 %. Cambiar el porcentaje no altera las ventas registradas; el tipo no se puede cambiar si el medio ya se usó para cobrar. |
| RN-06 | Fórmula de importes: `Subtotal = Σ precio × cantidad`; `Descuento = Subtotal × %`; `Base = Subtotal − Descuento`; `Total = Base con el ajuste del medio`; `Vuelto = Recibido − Total`. Con dos medios: `Cubre₁ = Importe₁ / (1 + ajuste₁)`; `Importe₂ = (Base − Cubre₁) × (1 + ajuste₂)`; `Total = Importe₁ + Importe₂`. Por ejemplo, $60.000 con $20.000 en efectivo y el resto con crédito (+10 %): $44.000 con crédito, total $64.000. Se redondea a 2 decimales. |
| RN-07 | El IVA se informa como contenido en el precio, según `Ventas:TasaIVA`. Por defecto es 0 (venta de libros exenta), por lo que el IVA registrado es $0. |
| RN-08 | Solo el efectivo admite monto recibido y vuelto. En los demás medios se cobra el importe exacto. Con el pago dividido, el vuelto sale sólo de la parte en efectivo. |
| RN-09 | Los precios y costos que se guardan son los vigentes en la base al registrar, no los que mostraba el carrito. Si el total difiere del que vio el cajero, la venta se rechaza. |
| RN-10 | El stock nunca puede quedar negativo: el descuento se aplica solo si el stock alcanza, aun con ventas simultáneas. |
| RN-11 | Solo se pueden vender libros activos, a clientes activos y con medios de pago activos. |
| RN-12 | Cada venta tiene uno o dos pagos, con medios distintos. |
| RN-13 | Todo cambio de stock por venta genera un movimiento de stock de tipo `VENTA` con el número de comprobante. |
| RN-14 | Si el mismo libro llegara en más de una línea, se consolida en un solo detalle con la cantidad sumada. |
| RN-15 | El comprobante se numera al registrar, con formato `TK-` más el número de venta en 6 dígitos. |
| RN-16 | Se puede fiar hasta el disponible del cliente: `Disponible = Límite de crédito − Saldo`. Cuenta sólo la parte fiada, con su recargo. Con límite 0 no tiene cuenta corriente. El control se repite con el cliente bloqueado, así que dos puestos no pueden superar el límite a la vez. |

---

## 8. Requisitos especiales

- **Atajos de teclado:** F2 buscador, F3 cliente, F4 medio de pago, F5 registrar, F6 monto recibido, F7 dividir pago,
  F8 imprimir último ticket, Esc cancelar.
- **Lector de código de barras:** un ISBN leído y seguido de Enter agrega 1 unidad sin pasos intermedios.
- **Doble envío:** mientras la venta se está registrando, la pantalla queda bloqueada y no se puede volver a
  registrar, cancelar ni cerrar.
- **Concurrencia:** el registro bloquea la fila de la caja (y la del cliente, si se le fía) y descuenta el stock con actualización
  condicional, para soportar varios puestos vendiendo o cerrando la caja a la vez.

---

## 9. Observaciones sobre la implementación

1. **Los permisos se exigen en la capa de negocio** (`FacadeVentas` y `ControladoraMetodosPago`), además de
   ocultar los botones, y el usuario que queda registrado se toma de la sesión, no de la pantalla.
2. **La venta no genera un `MovimientoCaja`.** Esa entidad es solo para ingresos y egresos ajenos a las ventas
   (`MovimientosCajaService`), que suman y restan en el mismo arqueo. El ingreso a la caja se deriva de las ventas no anuladas
   asociadas a ella y de sus `PagoVenta`, que se totalizan por medio de pago al hacer el arqueo. Al anular
   una venta en efectivo de otra caja, el dinero sale de la caja abierta: queda en `CAJ_ReintegroID` y se resta
   del efectivo esperado. Las devoluciones en efectivo (CU-02) también se restan, en la caja abierta al registrarlas, y los
   cobros de cuenta corriente en efectivo (CU-03) se suman:
   `Esperado = Inicial + Ventas en efectivo + Cobros en efectivo + Ingresos − Egresos − Reintegros − Devoluciones en efectivo`.
3. **La estrategia de cobro se elige por el tipo del medio de pago** (clases `…Strategy`), y el porcentaje de
   ajuste es un dato del medio. El nombre es solo una etiqueta.
