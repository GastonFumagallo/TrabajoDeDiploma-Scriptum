# Mínimo, punto de reposición y óptimo según las ventas: diseño

## Para qué
Los tres valores que deciden cuándo y cuánto pedir se cargan a mano en cada libro. Un libro que vende 20 por mes y otro que vende 1
pueden tener los mismos. El sistema tiene que proponerlos con lo que se vendió y con lo que tarda el proveedor, y dejar la decisión
al encargado.

**No incluye:** cambios automáticos, avisos programados, temporadas (marzo escolar, fiestas), tendencias, estimar lo que no se vendió
por falta de stock, ni usar la demora real del proveedor en lugar de su plazo.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Sugerir en una lista y aplicar lo que se marca** | **Elegida.** Se ve el antes y el después, y nada cambia sin una decisión. |
| B. Recalcular solo, todas las noches | Un mes raro cambiaría los pedidos sin que nadie lo note. |
| C. Sugerir dentro de "Mínimo / óptimo", libro por libro | Con cientos de libros no se usaría. |

## El cálculo
Usa tres números, que se pueden cambiar en la ventana. No se guardan: al volver a abrirla, son los habituales.

| Número | Habitual | Límites |
|---|---|---|
| Período de ventas | 90 días | 30 a 365 |
| Margen de seguridad | 7 días | 0 a 60 |
| Cobertura (para cuántos días se compra) | 30 días | 7 a 180 |

Con `venta diaria = unidades netas ÷ días contados`:

- **Mínimo** = venta diaria × margen.
- **Punto de reposición** = venta diaria × (plazo del proveedor + margen).
- **Óptimo** = punto de reposición + venta diaria × cobertura.

Cada uno se redondea hacia arriba; el óptimo se calcula sobre el punto ya redondeado. Así siempre se cumple
mínimo ≤ punto ≤ óptimo.

| Ejemplo (habituales) | Vendidos | Plazo | Mínimo | Punto | Óptimo |
|---|---|---|---|---|---|
| Rayuela | 45 | 7 | 4 | 7 | 22 |
| Dune | 9 | 10 | 1 | 2 | 5 |

## Reglas
1. **Unidades netas:** lo vendido en los últimos días completos (hoy no cuenta), sin las ventas anuladas y menos lo devuelto de esas
   mismas ventas. Una devolución anulada no resta.
2. **Días contados:** todo el período. Si el libro entró al catálogo después del inicio (su primer movimiento de stock partió de cero y
   no hay ventas anteriores), se cuenta desde ese día.
3. **Plazo:** el del proveedor habitual, que hoy es el activo con menor precio.
4. **No se sugiere nada, y se dice por qué,** si el libro:
   - no tuvo ventas en el período;
   - vendió menos de 3 unidades: es muy poco para calcular;
   - tiene menos de 30 días en el catálogo;
   - no tiene un proveedor activo, o su proveedor no tiene plazo de entrega cargado.
5. Si el libro **se quedó sin stock** en el período, se sugiere igual con el aviso "Estuvo sin stock: puede quedar corto".
6. Sólo entran los libros activos.
7. **Aplicar** cambia los libros marcados, todos juntos o ninguno. Si alguien cambió los valores de un libro después de abrir la lista,
   o lo dio de baja, ese libro se saltea y se informa.
8. Cada cambio queda en la auditoría del libro, igual que al editarlo a mano, con el usuario.
9. Pide el permiso `AjustarStock`, el mismo del botón "Mínimo / óptimo". No hay permisos nuevos.

## Pantalla
En Inventario, el botón **"Sugerir parámetros"**, junto a "Mínimo / óptimo". Abre una ventana con todo el catálogo activo:

```
Ventas de los últimos [90] días   Margen [7] días   Cobertura [30] días   [Recalcular]
Mostrar: [Con cambios v]                                       [Marcar todos] [Desmarcar]

[ ] Libro     Proveedor        Plazo  Vendidos  Mínimo   Punto   Óptimo    Aviso
[x] Rayuela   Distrib. Rosario   7       45     3 → 4    8 → 7   30 → 22
[ ] Dune      Mayorista S. Fe   10        9     3 → 1    8 → 2   25 → 5    Estuvo sin stock…

12 con cambios · 40 sin cambios · 8 sin sugerencia                 [Aplicar a 1 libro] [Cerrar]
```

- Al abrir no hay nada marcado.
- "Mostrar" tiene: Con cambios, Sin sugerencia (con el motivo) y Todos. Sólo se marcan los que tienen cambios.
- Si se cambia un número, hay que recalcular antes de aplicar.
- Aplicar pide confirmación con la cantidad de libros. Al terminar se actualiza el inventario.
- Para ajustar un valor a gusto sigue estando "Mínimo / óptimo".

## Código
- `Controladora/CalculadoraReposicion.cs`: el cálculo y los motivos, sin base de datos.
- `InventarioService`: `SugerirParametrosAsync` (sólo lectura) y `AplicarParametrosAsync`. Este último comparte la escritura y la
  auditoría con `ActualizarParametrosAsync`, que queda para un solo libro.
- `Vista/DlgSugerirParametros.cs`.
- No hay migración: usa ventas, devoluciones, movimientos y plazos que ya se guardan.

**Corrección que va junto:** hoy el permiso `AjustarStock` sólo oculta los botones; el servicio no lo exige. Se exige en
`AjustarStockAsync`, `ActualizarParametrosAsync` y lo nuevo, como ya hacen las órdenes.

## Pruebas
- **Unitarias:** los dos ejemplos, redondeo, cada motivo de la regla 4, sus bordes (2 y 3 unidades, 29 y 30 días), libro nuevo y límites
  de los tres números.
- **Integración:** ventas anuladas, devoluciones y devoluciones anuladas; ventas de hoy y de antes del período; proveedor más barato
  inactivo; aplicar varios con auditoría; un libro cambiado por otro usuario se saltea; sin permiso se rechaza.
- **Pantalla:** recorrido con una base descartable.
- Se actualizan `CU-04` y la defensa de la Iteración 2.
