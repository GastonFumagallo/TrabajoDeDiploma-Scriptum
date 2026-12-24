# CU-07 — Registrar Pago a Proveedor

Especificación detallada de los pagos y la cuenta de cada proveedor en **Scriptum** (Sistema de Gestión de Librería).
Redactada a partir del código real: `Vista/PanelCuentasProveedor.cs`, `Vista/FrmPagoProveedor.cs`, `Vista/DlgNotaCredito.cs`,
`Controladora/CuentaProveedorService.cs` y `Modelo/PagoProveedor.cs`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-07 |
| **Nombre** | Registrar Pago a Proveedor |
| **Prioridad / Criticidad** | Alta: en efectivo saca dinero de la caja |
| **Actor principal** | Administrador, o quien tenga el permiso |
| **Disparador** | Se le paga a un proveedor, o se quiere saber cuánto se le debe. |

**Permisos requeridos:**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarInventario` | Formulario | Habilita la sección *Inventario*. Alcanza para ver las cuentas. |
| `PagarProveedor` | Acción | Registrar pagos y notas de crédito, y anularlos. De entrada sólo lo tiene el grupo Administrador. |

La pantalla oculta lo que no corresponde y el servicio lo vuelve a exigir.

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada y el permiso.
2. Las facturas que se pagan están cargadas (CU-06) y sin anular.
3. Si se paga en efectivo, hay una caja abierta con ese dinero.

## 3. Postcondiciones

**De éxito:** se persiste un **`PagoProveedor`** con lo que cubre de cada factura y las notas de crédito usadas. En efectivo se crea
además el egreso de la caja. Baja lo que falta pagar.

**De fallo:** se hace **rollback**: no se guarda nada ni sale dinero de la caja.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | Entra a *Inventario → Cuentas*. | |
| 2 | | Muestra los proveedores con algo pendiente: saldo, vencido y próximo vencimiento, los vencidos primero. Abajo, los movimientos del elegido. |
| 3 | Elige el proveedor y presiona **"Registrar pago"**. | |
| 4 | | Muestra las facturas sin pagar, las que vencen antes primero, y las notas de crédito para usar. |
| 5 | Escribe el importe. | |
| 6 | | Lo reparte entre las facturas en ese orden y muestra cuánto cubre y cuánto queda. |
| 7 | Elige con qué paga, la fecha y, si quiere, la referencia. Presiona **"Registrar pago"** y confirma. | |
| 8 | | Guarda el pago y actualiza la cuenta. Fin del caso de uso. |

## 5. Flujos alternativos

**A1 — Elegir qué facturas se pagan** (paso 5)
1. El actor tilda las facturas o cambia cuánto se paga de cada una. El importe se ajusta solo.

**A2 — Usar una nota de crédito** (paso 5)
1. El actor la tilda, entera o en parte, y descuenta de lo que hay que pagar. Si alcanza para todo, el pago se registra sin dinero.

**A3 — Cargar una nota de crédito que no es de una devolución**
1. El actor presiona "Nota de crédito" y escribe número, fecha, importe y motivo. Queda disponible para usar y baja el saldo.

**A4 — Anular un pago o una nota de crédito**
1. El actor lo elige entre los movimientos, presiona "Anular movimiento" y escribe el motivo. Queda en la cuenta como anulado, sin
   importe. Lo que cubría el pago vuelve a quedar pendiente y, si fue en efectivo, el dinero vuelve a la caja.

**A5 — Registrar algo que ya se había pagado**
1. El actor lo carga con su fecha real. Si fue en efectivo, elige "Otro": el dinero ya no está en la caja de hoy.

## 6. Flujos de excepción

| # | Paso | Condición | Respuesta |
|---|---|---|---|
| E1 | 7 | Se eligió efectivo y no hay caja abierta, o no alcanza. | Lo informa y no habilita "Registrar pago". |
| E2 | 8 | Otro puesto pagó o anuló una de las facturas, o usó la nota. | Lo informa y vuelve a leer lo que falta pagar. |
| E3 | A1 | El importe de una factura supera lo que falta. | Informa el máximo. |
| E4 | A3 | Ese número de nota ya está cargado para el proveedor. | Lo informa, sin perder lo escrito. |
| E5 | A4 | Se pagó en efectivo con una caja que ya se cerró. | Lo informa. El pago no se puede anular. |
| E6 | A4 | La nota de crédito se usó en un pago. | Nombra el pago. Antes hay que anularlo. |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | `Saldo = facturas − pagos − notas de crédito`, sin lo anulado. Se calcula siempre. En negativo es a favor de la librería. |
| RN-02 | Un pago cubre facturas de un solo proveedor, enteras o en parte, y nunca más de lo que falta. |
| RN-03 | El dinero más las notas usadas es igual a lo repartido entre las facturas. |
| RN-04 | En efectivo sale de la caja abierta, con fecha de hoy. Los demás medios no tocan la caja y admiten una fecha pasada. |
| RN-05 | El egreso de un pago no se carga ni se anula a mano en la caja: se crea y se anula con el pago. |
| RN-06 | Acreditar una devolución (CU-05) crea su nota de crédito. Una nota se puede usar en partes. |
| RN-07 | Un pago no se edita: se anula con motivo. En efectivo, sólo mientras esa caja siga abierta. |
| RN-08 | Una factura con pagos no se anula sin anular antes el pago. Una nota usada, tampoco. |
| RN-09 | Anular la nota de una devolución no cambia la devolución. |
| RN-10 | El inicio avisa las facturas vencidas y las que vencen en los próximos 7 días, contando hoy. |

**Fuera de alcance:** pagos sin factura, retenciones, seguimiento de cheques y conexión con el banco.

---

## 8. Casos de prueba

Los automáticos están en `Pruebas/PagoProveedorTests.cs` y `Pruebas.Integracion/CuentaProveedorTests.cs`. CP-11 se recorrió con el
programa contra una base de prueba.

| ID | Caso | Resultado esperado |
|---|---|---|
| CP-01 | Pago parcial de dos facturas por transferencia | Baja lo que falta de cada una. La caja no cambia. |
| CP-02 | Pago en efectivo | Se crea el egreso. Sin caja o sin dinero suficiente se rechaza. |
| CP-03 | Pagar de más, o una factura anulada o de otro proveedor | Se rechaza y nada cambia. |
| CP-04 | Nota de crédito usada en dos pagos, uno sin dinero | Descuenta una sola vez del saldo. |
| CP-05 | Nota de crédito incompleta o repetida | Se rechaza con el motivo. |
| CP-06 | Anular un pago en efectivo | Se anula con su egreso. Con la caja cerrada se rechaza. |
| CP-07 | Anular una factura o una nota con pagos | Se rechaza y nombra el pago. |
| CP-08 | Cargar o anular un pago a proveedor desde la caja | Se rechaza e indica dónde hacerlo. |
| CP-09 | Dos puestos pagan lo mismo, o uno paga y otro anula la factura | Vale una sola operación. |
| CP-10 | Sin permiso | Acceso denegado y sin cambios. La cuenta se puede ver. |
| CP-11 | En la pantalla: repartir, tildar, usar una nota y pagar en efectivo | El importe y las facturas se ajustan, y la cuenta y las facturas se actualizan. |
