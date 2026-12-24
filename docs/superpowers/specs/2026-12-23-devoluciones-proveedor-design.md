# Devolver mercadería al proveedor: diseño

## Para qué
Lo que llega fallado, equivocado o no se vende hoy sólo se puede sacar con un ajuste de stock: no queda asociado al proveedor ni a la
entrega, y nadie sabe si lo repuso o lo acreditó. Hay que registrar qué se le devolvió y cómo terminó.

**No incluye:** stock sin una entrega registrada (se saca con un ajuste), los fallados que devolvió un cliente (no vuelven al stock),
resultados mezclados en una misma devolución, enviarla por correo ni descontar el crédito de una deuda.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Elegir de lo que el proveedor entregó** | **Elegida.** Se conoce el costo real y no se puede devolver de más. |
| B. Elegir cualquier libro del proveedor | Sirve para stock anterior al sistema, pero sin tope ni costo confiable. |
| C. Un ajuste de stock con el proveedor anotado | Es la más corta, pero no se sabe cómo terminó. |

## Reglas
1. Se devuelve por renglón de entrega, al costo de esa entrega. El motivo es *Fallado*, *Equivocado* o *Sin vender*.
2. **Tope:** lo que entró en esa entrega menos lo que ya salió y no volvió, y nunca más de lo que hay en stock. Lo que se repuso, o
   volvió al rechazarse o anularse, se puede devolver otra vez.
3. Al registrarla, los libros salen del stock y queda **Pendiente**. Desde ahí termina una sola vez, en uno de estos estados:
   - **Repuesta:** los libros vuelven al stock.
   - **Acreditada:** con número de nota de crédito e importe (se propone el costo). El stock no cambia.
   - **Rechazada:** con motivo, y se indica si los libros vuelven al stock.
   - **Anulada:** se cargó mal; con motivo, y los libros vuelven al stock.
4. La orden de origen no cambia. Lo que está por reponerse no cuenta como "En pedido": el proveedor todavía puede rechazarlo.
5. Una entrega con devoluciones sin anular no se puede anular.
6. "Compras por proveedor" suma lo devuelto (todo menos lo anulado) en unidades y a costo, sobre las mismas órdenes que ya cuenta.
7. Permiso nuevo `DevolverProveedor`. De entrada lo tienen los grupos que pueden registrar entregas.

## Concurrencia
Registrar bloquea las órdenes de origen, igual que anular una entrega: dos personas no pueden devolver lo mismo, ni anular una entrega
mientras se devuelve. Resolver o anular bloquea la devolución. Los libros se mueven siempre por `LIB_ID`, como en ventas y entregas.

## Pantallas
- **Inventario, pestaña "Devoluciones a proveedores":** lista con filtros por estado y proveedor, y abajo los libros de la elegida.
  Botones: Nueva devolución, Cargar respuesta, Guardar PDF y Anular.
- **Nueva devolución:** proveedor, lo que entregó con cuánto se puede devolver, motivo, observaciones y total a costo.
- **Recepciones de una orden:** "Devolver al proveedor" abre la misma ventana con esa entrega.

## Base de datos
Migración `DevolucionesProveedor`: tablas `DevolucionesProveedor` (`DPR_`) y `DetallesDevolucionProveedor` (`DDP_`), y el permiso. Los movimientos de
stock usan los tipos `DEVOLUCION_PROVEEDOR` y `REINGRESO_PROVEEDOR`, con el número `DP-000001` como referencia.
