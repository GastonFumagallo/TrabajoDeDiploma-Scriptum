# Precio de venta al recibir: diseño

## Para qué
Al recibir mercadería se actualiza el costo del libro, pero nadie revisa el precio de venta. Si el proveedor aumentó, el libro se sigue
vendiendo con menos margen, o por debajo del costo, sin ningún aviso. La ficha exige que el precio supere al costo; la recepción no pasa
por ese control.

**No incluye:** margen fijo por género o editorial, aumentos masivos, impresión de etiquetas ni revisar entregas anteriores a este cambio.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Revisar los precios después de recibir** | **Elegida.** La mercadería entra sin demoras, y los precios se revisan ahí o más tarde. |
| B. Cambiar los precios dentro de la recepción | Un problema con un precio frenaría el ingreso de los libros. |
| C. Actualizar los precios solos | Un costo mal cargado cambiaría precios al público sin que nadie lo vea. |

## Reglas
1. Entran los libros de la entrega cuyo costo cambió al recibir. Con "Actualizar costos" destildado no entra ninguno.
2. **Precio propuesto** = precio anterior × costo nuevo ÷ costo anterior: conserva el margen. Se redondea hacia arriba a 1, 10, 100 o
   500 pesos (al abrir, 100; no se guarda).
3. No se propone, y se escribe a mano, si el libro no tenía costo, si ya se vendía sin ganancia, si el costo nuevo es 0, o si el costo bajó
   y el redondeo no deja un precio menor que el actual.
4. Los aumentos vienen marcados y las bajas no. El precio nuevo se puede corregir; tiene que ser mayor que el costo.
5. Un libro ya no se puede revisar desde la entrega si después cambió su precio o su costo, o si se dio de baja. Se muestra con el motivo.
   Así, abrir dos veces la ventana no aumenta dos veces. Si se saltean varias entregas, la última conserva el margen que quedaba, no el
   original: los dos márgenes están a la vista.
6. "Ahora no" no cambia nada: se vuelve desde Recepciones, con "Revisar precios".
7. Pide el permiso `ModificarLibro`, el mismo de la ficha. Quien no lo tiene recibe igual, con un aviso de que quedan precios para revisar.
8. Aplicar cambia los libros marcados en una transacción. Si otro usuario cambió uno mientras tanto, ése se saltea y se informa.
9. Cada cambio queda en la trazabilidad del libro como "Revisión de precio", con el usuario y el número de orden. Sube la versión de la
   ficha, para que una ficha abierta antes no pise el precio nuevo.

## Datos
Migración `PreciosAlRecibir`: `DetallesRecepcion` suma `DRE_CostoAnterior` y `DRE_PrecioAnterior`, los dos con valor o los dos vacíos. Quedan
vacíos en las entregas anteriores y en los libros cuyo costo no cambió.
