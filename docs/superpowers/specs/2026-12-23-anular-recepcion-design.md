# Anular una entrega de una orden de reposición: diseño

Aprobado por el usuario el 23/12/2026. Caso de uso: `docs/CU-04-gestionar-ordenes-de-reposicion.md`.

## 1. Para qué

Si se carga mal una entrega (40 en vez de 4), hoy sólo se puede ajustar el stock a mano. La orden, el monto y los reportes quedan
mal para siempre. Se necesita deshacer la entrega completa y dejar registro de quién lo hizo y por qué.

**Incluye:** anular una entrega entera, de una orden *Recibida parcialmente* o *Recibida*, también si se cerró con faltante.

**No incluye:** corregir cantidades o costos (se anula y se carga de nuevo), anular un solo libro de la entrega, deshacer una
anulación, devolver mercadería al proveedor ni revertir costos.

**Sería un fracaso si** el stock queda negativo o no coincide con sus movimientos, si una entrega anulada sigue sumando en algún
total, o si se pierde el historial.

## 2. Enfoques

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (elegido)** | Marcar la entrega como anulada | Igual que ventas, devoluciones, cobros y movimientos de caja; conserva todo | Cada consulta tiene que excluirlas |
| B | Agregar una entrega en negativo | Los totales se compensan solos | La base exige cantidades mayores a cero y confunde al leer |
| C | Borrar la entrega | Nada que excluir | Se pierde el historial |

## 3. Reglas

1. Exige un permiso nuevo, `AnularRecepcionOrden`. La migración lo crea y lo asigna sólo al grupo Administrador.
2. El motivo es obligatorio, de 5 a 250 caracteres, como en las demás anulaciones.
3. Sale del stock todo lo que entró con esa entrega. Si de algún libro no alcanza, porque ya se vendió o se ajustó, no se anula
   nada y se informan todos los libros que no alcanzan, con lo que hay y lo que hace falta.
4. Cada libro deja un movimiento `ANULACION_RECEPCION`, en negativo, con la referencia de la orden y el motivo.
5. El estado se calcula con las entregas que quedan vigentes:

| Quedan entregas | Falta algo | Estado |
|---|---|---|
| No | — | *Solicitada*, aunque se haya recibido desde un borrador: ya se había pedido |
| Sí | Sí | *Recibida parcialmente* |
| Sí | No | *Recibida* (se anuló una entrega de más) |

6. La fecha y el usuario de recepción de la orden pasan a ser los de la última entrega vigente, o quedan vacíos.
7. Un cierre con faltante queda sin efecto y se borra su motivo. La pantalla lo avisa antes de confirmar.
8. Los costos del libro y del proveedor no se tocan: pudieron cambiar después. La pantalla lo avisa.
9. Se bloquea la orden y se compara la versión, como en las demás operaciones. Después se tocan los libros por `LIB_ID`
   ascendente. Dos anulaciones simultáneas descuentan una sola vez.
10. Una entrega anulada no cuenta en lo recibido, el monto, lo pendiente, "En pedido", el costo propuesto para la próxima
    entrega ni los reportes. Sólo se ve en **Recepciones**.
11. Volver atrás la migración elimina las entregas anuladas. La versión anterior no las distingue y las contaría como recibidas.

## 4. Pantalla

```
Recepciones de OC-000009
 Fecha             Remito        Recibió    Unidades      Monto  Estado
 23/12/2026 12:42  0001-PRUEBA1  pantallas         6  121.800,00
 23/12/2026 12:43  0001-PRUEBA2  pantallas         1   19.700,00  Anulada        (en gris)
 ---------------------------------------------------------------------------
 Libro                                    Cantidad  Costo unit.   Subtotal
 Rayuela                                         1    19.700,00  19.700,00
 Anulada el 23/12/2026 13:05 por pantallas: Remito cargado dos veces
                                              [Anular entrega]  [Cerrar]
```

- **Anular entrega** aparece sólo con el permiso y se habilita con una entrega vigente elegida.
- Antes de pedir el motivo, confirma: libros con `stock actual → stock resultante`, reapertura si estaba cerrada, y que los costos
  no se revierten.
- Mientras se carga una entrega nueva, **Recepciones** se abre sólo para consultar. Si no, se perdería lo cargado.
- Al anular, la ventana se cierra y la orden muestra su nuevo estado.
- El botón **Recepciones** sigue visible aunque todas las entregas estén anuladas.
