# CU-02 — Devolver Libros

Especificación detallada de la devolución de parte (o todo) de una venta en **Scriptum** (Sistema de Gestión de Librería).
Redactada a partir del código real: `Vista/FrmDevolucion.cs`, `Vista/FrmGestionarVentas.cs`, `Vista/FrmDetalles.cs`,
`Controladora/DevolucionesService.cs`, `Controladora/CalculadoraDevolucion.cs`, `Controladora/RegistroStock.cs` y
`Controladora/CajaService.cs`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-02 |
| **Nombre** | Devolver Libros |
| **Prioridad / Criticidad** | Alta: mueve dinero de la caja y stock |
| **Actor principal** | Vendedor / Cajero o encargado con el permiso de devoluciones |
| **Actores secundarios** | Ninguno externo. La base de datos SQL Server participa como sistema de persistencia. |
| **Disparador** | El actor selecciona una venta en *Gestionar ventas* y presiona "Devolver libros". |

**Permisos requeridos:**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarVentas` | Formulario | Habilita la sección *Ventas* del menú. |
| `RegistrarDevolucion` | Acción | Hace visible "Devolver libros" y "Anular devolución". `DevolucionesService` lo vuelve a exigir al preparar, registrar y anular. |
| `VerDetalles` | Acción (opcional) | Permite ver las devoluciones de una venta desde su detalle. |
| `VerTickets` | Acción (opcional) | Muestra "Ver comprobante" en el detalle de la venta. |
| `RealizarVenta` | Acción (opcional) | Ofrece registrar una venta nueva al mismo cliente, para un cambio de libro (A4). |

**Descripción / Objetivo:**
Permite al actor indicar qué libros vuelven y cuáles están dañados. El sistema calcula cuánto se reintegra según lo que el
cliente pagó, repone los libros sanos, descuenta el efectivo de la caja abierta y emite un comprobante propio. La venta
original no se modifica.

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada, con el formulario `FrmGestionarVentas` y la acción `RegistrarDevolucion`.
2. La venta no está anulada y le quedan libros sin devolver.
3. No pasaron más días que los configurados desde la venta (RN-02).
4. Hay **una caja abierta**. No hace falta que sea la caja de la venta.

---

## 3. Postcondiciones

### 3.1 De éxito

1. Se persiste una **`Devolucion`** con fecha, caja abierta, usuario, motivo, subtotal, IVA y total.
2. Se persiste un **`DetalleDevolucion`** por cada libro devuelto, con la cantidad, los dañados y su importe.
3. Se persiste un **`ReintegroDevolucion`** contra cada pago de la venta, si hay dinero para devolver por ese medio.
4. Los libros sanos vuelven al stock, con un **`MovimientoStock`** de tipo `DEVOLUCION` cada uno y el comprobante como
   referencia (formato `DV-000123`). Los dañados no vuelven.
5. Lo que se devuelve en efectivo se resta del efectivo esperado de la caja abierta.
6. La venta aparece como "Devolución parcial" o "Devuelta", y ya no se puede anular.

### 3.2 De fallo

1. Si se rechaza por una regla o falla técnicamente, se hace **rollback**: no queda devolución, reintegro ni movimiento de
   stock.
2. Si la pantalla sigue abierta, conserva lo cargado que todavía sea posible, sobre los datos actualizados de la venta.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | Selecciona una venta en *Gestionar ventas* y presiona **"Devolver libros"**. | |
| 2 | | Verifica que la venta se pueda devolver y que haya una caja abierta. |
| 3 | | Muestra cliente, fecha, medio de pago y los libros, con precio, vendidos y ya devueltos. |
| 4 | Indica cuántas unidades se devuelven de cada libro y cuántas están dañadas. | |
| 5 | | Recalcula con cada cambio: precio de lista, descuentos y recargos de la venta, y total a devolver. Informa de qué caja sale el efectivo. |
| 6 | Escribe el motivo y presiona **"Registrar devolución"**. | |
| 7 | | Pide confirmación con los libros, el total, de dónde sale el dinero y cuántos libros vuelven al stock. |
| 8 | Confirma. | |
| 9 | | Inicia una transacción y bloquea la caja abierta y la venta. |
| 10 | | Vuelve a controlar contra la base: plazo, estado de la venta, cantidades pendientes, total y efectivo disponible. |
| 11 | | Guarda la devolución con su detalle y su reintegro, repone los libros sanos y confirma la transacción. |
| 12 | | Informa el comprobante y cuánto devolver, y pregunta si desea verlo para imprimirlo. |
| 13 | Responde **Sí**. | |
| 14 | | Muestra el comprobante de la devolución. |
| 15 | | Si el actor puede vender, pregunta si desea registrar una venta nueva para el mismo cliente. |
| 16 | Responde **No**. | |
| 17 | | Actualiza el listado de ventas. Fin del caso de uso. |

---

## 5. Flujos alternativos

**A1 — Devolver todo** (paso 4)
1. El actor presiona "Devolver todo" y el sistema completa todas las unidades pendientes. El flujo sigue en el paso 5.

**A2 — Venta cobrada con otro medio de pago** (paso 5)
1. El sistema avisa que el reintegro se hace por ese medio, por fuera del sistema. No controla ni descuenta efectivo.
2. En el cierre, el importe aparece en un renglón informativo.

**A3 — No confirmar o cancelar** (antes del paso 8)
1. El actor responde **No** y vuelve a la pantalla sin cambios, o presiona "Cancelar" y sale. No se guarda nada.

**A4 — Cambio de libro** (paso 16)
1. El actor responde **Sí** y el sistema abre el punto de venta con el mismo cliente seleccionado.
2. El libro nuevo se cobra como una venta común (CU-01). Son dos operaciones, cada una con su comprobante.

**A5 — Anular una devolución mal cargada**
1. Desde el detalle de la venta, el actor selecciona la devolución y presiona "Anular devolución".
2. El sistema pide motivo y confirmación. Descuenta los libros que habían vuelto y la devolución deja de contar en la caja
   y en los reportes.
3. La devolución sigue a la vista, tachada y con el motivo. Los libros se pueden volver a devolver.

**A6 — Venta pagada con dos medios** (paso 5)
1. El sistema reparte lo que se devuelve entre los dos medios (RN-04) y muestra cuánto corresponde a cada uno.
2. De la caja sale sólo la parte en efectivo; la otra se devuelve por fuera del sistema. El comprobante detalla las dos.

**A7 — Venta con cuenta corriente** (paso 5)
1. Lo que corresponde a la parte fiada se descuenta de la deuda del cliente: no se entrega dinero ni se toca la caja.
2. Si ya había pagado esa deuda, le queda saldo a favor, que se usa en su próxima compra fiada (CU-03).

---

## 6. Flujos de excepción

| # | Paso | Condición | Mensaje / respuesta |
|---|---|---|---|
| E1 | 2 y 10 | La venta está anulada. | *"La venta está anulada."* |
| E2 | 2 y 10 | No quedan libros por devolver. | *"La venta ya se devolvió completa."* |
| E3 | 2 y 10 | Venció el plazo. | *"El plazo para devolver esta venta venció el …"* |
| E4 | 2 | No hay una caja abierta. | *"Para registrar una devolución hace falta una caja abierta."* |
| E5 | 4 | La cantidad supera lo pendiente. | *"De '…' se pueden devolver N como máximo."* |
| E6 | 4 | Hay más dañados que devueltos. | *"Los dañados no pueden superar la cantidad que se devuelve."* |
| E7 | 6 | Falta el motivo o tiene menos de 5 caracteres. | Lo marca en la pantalla y no avanza. |
| E8 | 9 | La caja se cerró desde otro puesto. | *"La caja #N ya no está abierta. Actualizá la pantalla."* |
| E9 | 10 | Otro puesto devolvió parte de la venta. | El mensaje de E5, o *"El importe a devolver cambió: ahora es $…. Revisalo antes de registrar."* |
| E10 | 10 | No alcanza el efectivo de la caja. | *"En la caja hay $…. No alcanza para devolver $…."* |
| E11 | 9–11 | Error técnico. | *"No se pudo registrar la devolución. No se realizó ningún cambio."* |
| E12 | A5 | La caja de la devolución ya se cerró. | *"Sólo se puede anular una devolución mientras su caja siga abierta."* |
| E13 | A5 | Los libros repuestos ya se vendieron. | *"No se puede anular: '…' no tiene stock suficiente."* |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | Se reintegra lo que el cliente pagó, no el precio de lista: el descuento y el ajuste del medio de pago de la venta se reparten en proporción. |
| RN-02 | El plazo se configura en `Ventas:DiasDevolucion` (30 días corridos por defecto). El día del vencimiento todavía se puede devolver. |
| RN-03 | Una venta admite varias devoluciones. Entre todas nunca superan lo vendido ni lo cobrado, y al devolver lo último se reintegra exactamente lo que queda. |
| RN-04 | El reintegro se hace por el mismo medio de pago de la venta. Si se pagó con dos, se reparte en proporción a lo cobrado con cada uno; al devolver lo último, cada medio reintegra exactamente lo que le queda. Lo pagado con cuenta corriente baja la deuda del cliente. |
| RN-05 | El efectivo sale siempre de la caja abierta y no puede superar lo que hay en ella; se controla sólo la parte en efectivo. Las cajas cerradas no cambian. |
| RN-06 | Los libros dañados se reintegran igual, pero no vuelven al stock. |
| RN-07 | Se puede devolver aunque el libro, el cliente o el medio de pago estén dados de baja. |
| RN-08 | Una venta con devoluciones vigentes no se puede anular. |
| RN-09 | Una devolución no se modifica ni se borra: se anula con motivo mientras su caja siga abierta. |
| RN-10 | En el listado y los reportes, lo devuelto se descuenta en la fecha de la devolución, no en la de la venta. |

---

## 8. Requisitos especiales

- **Doble envío:** mientras se registra, la pantalla queda bloqueada y no se puede volver a registrar ni cerrar.
- **Concurrencia:** se bloquean siempre en el mismo orden la caja, el cliente (si se le fió), la venta y los libros, igual que al vender y al anular.
