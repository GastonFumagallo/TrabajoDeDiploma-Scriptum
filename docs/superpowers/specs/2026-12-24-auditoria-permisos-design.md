# Trazabilidad de usuarios, grupos y permisos: diseño

## Para qué
Un cambio de permisos sólo dejaba un evento con la lista final, cortada en 400 caracteres y guardada después del cambio. No se podía saber
qué permiso se agregó o se quitó, ni buscar quién dio `AnularVenta`.

**No incluye:** protección de los registros contra cambios en la base, avisos si falla la bitácora de eventos ni registro de exportaciones.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Tabla propia (`AuditoriaPermisos`)** | **Elegida.** Guarda cada cambio completo y conserva el historial de los grupos eliminados. |
| B. Usar `AuditoriaFichas` | Tiene claves foráneas, y los grupos se borran de verdad: no permitiría borrarlos. |
| C. Ampliar el detalle de `AuditoriaSeguridad` | Sigue siendo un texto largo: no se filtra ni muestra el antes y el después. |

## Reglas
1. **Usuarios:** nombre completo, DNI, email, teléfono, estado, grupos y permisos directos. Ninguna clave se guarda.
2. **Grupos:** nombre, descripción, estado y permisos.
3. Una fila por dato, y una por cada grupo o permiso agregado o quitado. Las de una misma operación comparten lote.
4. Operaciones: alta, modificación, baja, reactivación, eliminación, permiso agregado o quitado y grupo agregado o quitado. En un alta o una
   eliminación, todas las filas llevan esa operación: así queda qué permisos tenía un grupo eliminado.
5. El cambio y su registro se guardan en la misma transacción: los dos o ninguno.
6. Guardar sin cambios, o repetir una baja, no registra nada, tampoco en la bitácora.
7. La tabla no tiene claves foráneas. Guarda el ID y el nombre del usuario o del grupo, y el ID y el nombre de cada permiso o grupo asignado.
   El ID evita que un grupo renombrado se confunda con otro.
8. La bitácora de eventos se mantiene, con un resumen: "Vendedores · 1 permiso agregado, 1 quitado".
9. Lo anterior a esta versión no se puede recuperar: el estado original se reconstruye deshaciendo los cambios registrados.
10. Lo que cambia en un grupo se ve en el historial del grupo, no en el de cada uno de sus usuarios.

## Pantallas
- **Auditoría → Usuarios y permisos:** filtros por período, usuario, tipo, operación y nombre o permiso. Exporta e imprime con los permisos de
  auditoría que ya existían.
- **Historial:** estado original, estado actual (un renglón "Sí / No" por cada permiso o grupo) y cambios. Incluye los grupos eliminados.

## Migración
`20261224202510_AuditoriaPermisos`: crea la tabla, sus índices y el control del tipo. No cambia datos existentes.
