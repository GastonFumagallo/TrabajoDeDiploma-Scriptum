# Plazo real del proveedor: diseño

## Para qué
El plazo de entrega se escribe a mano, y de él salen el punto de reposición sugerido y la fecha que se propone al emitir. Si dice 5 días y
el proveedor tarda 12, se pide tarde y nadie se entera. Las entregas ya registradas alcanzan para saber cuánto tarda.

**No incluye:** puntajes ni rankings de proveedores, plazo por libro, ni historial del plazo.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Mostrar el plazo real y que el usuario decida** | **Elegida.** Un plazo cargado nunca cambia solo. |
| B. Reemplazar siempre el cargado por el real | Las sugerencias cambiarían sin que nadie lo note, y se perdería lo acordado. |
| C. Guardar un historial del plazo | Exige otra tabla, y hoy no hay datos para llenarla. |

## Cómo se mide
1. Por orden: días corridos desde que se emitió hasta su última entrega sin anular. Si llegó el mismo día cuenta 1, el menor plazo que se
   puede cargar.
2. Cuentan las órdenes en estado Recibida, también las cerradas con faltante: en ésas vale la última entrega, no la fecha del cierre.
   No cuentan las que siguen abiertas ni las que no tienen fecha de pedido.
3. Se toman las últimas 10 recibidas en el último año. El plazo real es la mediana, redondeada hacia arriba.
4. Con menos de 3 órdenes no hay plazo real.
5. Se calcula al consultarlo; no se guarda.

La entrega vale con la fecha en que se registra: cargarla dos días tarde suma dos días.

## Dónde se usa
| Lugar | Qué cambia |
|---|---|
| Ficha del proveedor | "Tarda 12 días (entre 9 y 15, en 7 órdenes)" y un botón "Usar 12", que completa el campo. Se guarda con la ficha. |
| Sugerir parámetros | Usa el cargado y avisa si es menor que el real. Si no hay uno cargado, usa el real y lo dice. |
| Emitir una orden | Propone la fecha con el cargado y dice cuánto tarda de verdad. Si no hay uno cargado, la propone con el real. |
| Compras por proveedor | Plazo cargado, plazo real y facturas con diferencia. El plazo real es el mismo de la ficha, no el del período. |

No cambia la base de datos ni agrega permisos.
