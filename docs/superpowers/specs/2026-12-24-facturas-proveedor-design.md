# Facturas de proveedores: diseño

**Estado:** aprobado el 24/12/2026. Es la etapa 1; los pagos y el saldo son la etapa 2.

## Para qué
Saber qué entregas ya facturó el proveedor, si cobró lo que entregó y cuándo vence cada factura. Hoy la entrega guarda el remito y el
costo real, pero ninguna factura.

**No incluye:** pagos, saldo y notas de crédito descontadas (etapa 2: un saldo sin pagos sólo podría crecer), adjuntar el archivo,
desglosar el IVA, ni cambiar costos o stock.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. La factura cubre entregas completas** | **Elegida.** Rápida de cargar y permite controlar el total. No sirve si facturan media entrega. |
| B. Por renglón y cantidad | Cubre cualquier caso, pero hay que cargar libro por libro. |
| C. Sólo número y total | La más corta, pero no controla nada contra lo recibido. |

## Reglas
1. Una factura cubre una o varias entregas completas del mismo proveedor. Cada entrega va en una sola factura sin anular.
2. `Diferencia = Total − Otros importes − Recibido`, con lo recibido al costo real. "Otros importes" es para flete y percepciones, o un
   descuento en negativo. Con diferencia se pide confirmar, y queda a la vista en la lista.
3. El número se escribe como `A 0003-00001245` y se guarda siempre con ese formato, para que `a 3-1245` no pase por otra factura. No se
   repite en el mismo proveedor, salvo que la anterior esté anulada.
4. La fecha no puede ser futura. El vencimiento es opcional y no puede ser anterior a la fecha.
5. Una factura no se edita ni se borra: se anula con motivo y sus entregas vuelven a quedar sin facturar.
6. Una entrega facturada no se puede anular sin anular antes la factura.
7. Las entregas anteriores a esta versión se pueden facturar, pero no se cuentan como "sin facturar": si no, el aviso no bajaría nunca.
8. Permiso nuevo `RegistrarFacturaProveedor` para registrar y anular. De entrada lo tienen los grupos que registran entregas.

## Concurrencia
Registrar bloquea las órdenes de las entregas, igual que anular una entrega o devolver: dos personas no facturan lo mismo, ni se anula
una entrega mientras se factura. Anular bloquea la factura. El número repetido lo impide además un índice único.

## Pantallas
- **Inventario, pestaña "Facturas":** lista con filtros por estado y proveedor, y abajo las entregas de la elegida. El título dice cuántas
  entregas faltan facturar. Botones: Nueva factura y Anular factura.
- **Nueva factura:** proveedor, sus entregas sin facturar para tildar, número, fecha, vencimiento, otros importes, total y observaciones.
  Muestra lo recibido y la diferencia mientras se carga.

## Base de datos
Migración `FacturasProveedor`: tablas `FacturasProveedor` (`FAP_`) y `EntregasFacturadas` (`EFA_`), la columna
`RecepcionesOrden.REC_PreviaAFacturas` y el permiso.
