# Pagos y saldo de proveedores: diseño

**Estado:** aprobado el 24/12/2026. Es la etapa 2; la etapa 1 son las [facturas](2026-12-24-facturas-proveedor-design.md).

## Para qué
Saber cuánto se le debe a cada proveedor, qué está vencido y con qué se pagó. Hoy las facturas tienen vencimiento, pero nada dice si se
pagaron, y las notas de crédito de las devoluciones no descuentan de ningún lado.

**No incluye:** pagos sin factura (anticipos), retenciones, seguimiento de cheques ni conexión con el banco.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. El pago dice qué facturas cubre** | **Elegida.** El sistema propone primero las que vencen antes y se puede cambiar. Se sabe qué falta de cada factura. |
| B. Saldo general | Más corta de cargar, pero supone qué facturas están pagas y puede no coincidir con lo que dice el proveedor. |
| C. Un pago por factura | Simple, pero una transferencia por tres facturas se carga tres veces. |

## Reglas
1. `Saldo = facturas − pagos − notas de crédito`, sin lo anulado. Se calcula siempre; no se guarda. En negativo es a favor de la librería.
2. Un pago cubre una o varias facturas del mismo proveedor, enteras o en parte, nunca más de lo que falta. Dinero más notas usadas es
   igual a lo repartido entre las facturas.
3. Medios: efectivo de la caja, transferencia, cheque u otro. En efectivo hace falta la caja abierta con ese dinero, la fecha es hoy y el
   egreso se crea solo. Los demás no tocan la caja y admiten fecha pasada, no futura.
4. Acreditar una devolución genera su nota de crédito. También se carga una nota sin devolución, con motivo. Una nota se puede usar en
   partes, y un pago puede ser sólo con notas, sin dinero.
5. Un pago no se edita: se anula con motivo, y sus facturas y notas vuelven a quedar pendientes. En efectivo, sólo con esa misma caja
   abierta, y el egreso se anula junto con él. Ese egreso no se anula desde la caja.
6. Una factura con pagos no se anula sin anular antes el pago. Una nota usada, tampoco. Anular la nota de una devolución no cambia la
   devolución: sirve para sacar una que ya se había descontado antes de esta versión.
7. "Pago a proveedor" deja de ofrecerse, y se rechaza, en los movimientos manuales de caja. Los ya cargados quedan como están.
8. Permiso nuevo `PagarProveedor` para pagar, cargar notas y anular ambos. De entrada sólo lo tiene Administrador. Ver las cuentas no
   lo exige, como ver las facturas.
9. Al empezar, las facturas cargadas figuran impagas y las notas de devoluciones ya acreditadas, disponibles. Lo que ya se había pagado
   se registra con su fecha real; si fue en efectivo, como "otro".

## Concurrencia
Pagar bloquea primero la caja (si hay efectivo), después las facturas y después las notas, siempre por número. Con eso bloqueado se
calcula lo que falta. Anular una factura o una nota bloquea esa misma fila, y anular un pago, la caja y el pago.

## Pantallas
- **Inventario, pestaña "Cuentas":** arriba los proveedores (saldo, vencido, próximo vencimiento), los vencidos primero; abajo los
  movimientos del elegido (fecha, movimiento, debe, haber, saldo), el último primero. Botones: Registrar pago, Nota de crédito, Anular.
- **Registrar pago:** importe, medio, fecha y referencia; facturas y notas para tildar, con el importe editable.
- **Facturas:** agrega cuánto falta pagar de cada una.
- **Inicio:** avisa las facturas vencidas y las que vencen en los próximos 7 días, contando hoy.

## Base de datos
Migración `PagosProveedor`: tablas `PagosProveedor` (`PAP_`), `PagosFactura` (`PFA_`), `NotasCreditoProveedor` (`NCP_`) y `CreditosPago`
(`CRP_`), las notas de las devoluciones ya acreditadas y el permiso.
