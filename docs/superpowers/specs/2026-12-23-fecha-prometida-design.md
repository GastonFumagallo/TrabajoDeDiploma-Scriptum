# Fecha prometida y atrasos de las órdenes: diseño

## Para qué
Hoy una orden olvidada se ve igual que una recién emitida. Quien compra tiene que saber qué debía llegar, qué está atrasado y qué
proveedores cumplen.

**No incluye:** PDF de la orden, reenvío del correo ni mostrar la fecha en el correo (segunda parte), avisos automáticos por correo,
ni fechas por libro: la fecha es de toda la orden.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Proponerla con el plazo habitual del proveedor** | **Elegida.** Viene cargada y se corrige si hace falta. Agrega un dato a la ficha. |
| B. Cargarla siempre a mano | Es fácil dejarla vacía, y sin fecha no hay aviso. |
| C. Calcularla con entregas anteriores | Todavía hay muy pocas entregas para que sea confiable. |

## Reglas
1. El proveedor puede tener un **plazo de entrega habitual**, de 1 a 365 días corridos. Es opcional.
2. Al emitir se propone hoy más ese plazo. Se puede cambiar o emitir sin fecha. No se acepta una anterior a hoy.
3. Se guardan la fecha **original** y la **vigente**. Al emitir son iguales.
4. La fecha se cambia sólo en *Solicitada* o *Recibida parcialmente*, con el permiso `GenerarOrdenReposicion`:
   - **Reprogramar** exige motivo (mínimo 5 caracteres) y una fecha distinta, no anterior a hoy. La original no cambia. Quedan el
     último motivo y su usuario.
   - **Cargarla por primera vez** no pide motivo y define también la original. Puede ser pasada, pero no anterior al pedido: sirve
     para órdenes emitidas antes de esta versión, que ya pueden estar atrasadas.
5. Una orden está **atrasada** si está *Solicitada* o *Recibida parcialmente* y su fecha vigente es anterior a hoy. El día prometido
   todavía no es atraso. Se calcula al consultar; no se guarda.
6. Si falla el correo y la orden vuelve a borrador, las dos fechas se borran.
7. Anular una entrega conserva las fechas: si la orden se reabre, puede volver a figurar atrasada.
8. **A tiempo**, en el reporte de compras por proveedor: de las órdenes *Recibidas* con fecha original, cuántas llegaron completas
   hasta ese día. Las cerradas con faltante cuentan como incumplidas. Las que siguen abiertas todavía no cuentan.
   Si no hay ninguna con fecha, se muestra "—" y no 0 %.
9. Cambiar la fecha usa la versión de la orden, como toda otra operación.

## Pantallas
- **Proveedor:** campo "Plazo de entrega (días)"; vacío = sin plazo.
- **Emitir:** una ventana reemplaza al mensaje actual. Tiene la fecha con su casilla y los botones "Enviar por correo" (si hay correo),
  "Marcar como solicitada" y "Cancelar".
- **Orden:** muestra `Entrega prometida: 15/12/2026 · 8 días de atraso`, con la original si es distinta, y "Cambiar fecha"
  ("Cargar fecha" si no tiene).
- **Lista:** columnas "Prometida" y "Atraso", filtro "Atrasadas" y la cantidad de atrasadas en la pestaña, sin importar el filtro
  elegido. Las atrasadas se destacan. "Sin fecha" en las emitidas que no la tienen.

## Datos
- `Proveedores.PROV_PlazoEntregaDias int NULL`, con control de 1 a 365.
- `OrdenesReposicion`: `OR_FechaPrometida date NULL`, `OR_FechaPrometidaOriginal date NULL`, `OR_MotivoCambioFecha nvarchar(250) NULL`,
  `OR_UsuarioCambioFecha nvarchar(100) NULL`.
- Las órdenes existentes quedan sin fecha: no se inventa una. No hay permisos nuevos.
