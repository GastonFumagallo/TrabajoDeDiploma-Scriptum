# Trazabilidad de clientes y proveedores: diseño

## Para qué
Los libros ya guardan quién cambió cada dato, cuándo y qué valor había. Los clientes y los proveedores no: un límite de crédito o un CUIT
cambiado no dejaba rastro.

**No incluye:** permisos antes y después, protección de los registros contra cambios en la base, avisos si falla la auditoría ni registro de
exportaciones.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Una tabla para los dos (`AuditoriaFichas`)** | **Elegida.** Una sola consulta, pestaña y migración. La base controla que cada fila sea de un cliente o de un proveedor. |
| B. Una tabla para cada uno | Repite tablas, consultas y pantallas. |
| C. Una tabla general, también para los libros | Obliga a mover la auditoría de libros, que ya funciona. |

## Reglas
1. **Clientes:** tipo y número de documento, nombre, teléfono, email, dirección, localidad, límite de crédito y estado.
2. **Proveedores:** CUIT, razón social, contacto, teléfono, email, dirección, condición fiscal, observaciones, plazo de entrega y estado.
3. Operaciones: alta (los campos con valor), modificación, baja y reactivación. Una fila por campo que cambió; las de una misma operación
   comparten lote. Guardar sin cambios, o repetir una baja, no registra nada.
4. El cambio y su registro se guardan en la misma transacción: los dos o ninguno.
5. El usuario sale de la sesión, no de la pantalla. También en la ficha del libro.
6. "Consumidor Final" no se audita: lo crea el sistema y no se puede modificar.
7. El servicio exige `AgregarX`, `ModificarX` o `EliminarX` al guardar clientes, proveedores y libros. Para reactivar alcanza con agregar o
   eliminar, porque se puede hacer desde el alta y desde el listado.
8. En la venta, el botón de cliente nuevo sólo aparece con `AgregarCliente`.
9. Las fichas anteriores no tienen registrada el alta: su estado original se reconstruye desde el primer cambio de cada campo.

## Pantallas
- **Auditoría → Clientes y proveedores:** filtros por período, usuario, tipo, operación y nombre o documento (con o sin guiones). Exporta e
  imprime con los permisos de auditoría que ya existían.
- **Historial de la ficha:** estado original, estado actual y cambios. Comparte la ventana con la trazabilidad de libros (`FrmTrazabilidad`).

## Migración
`20261224181816_AuditoriaFichas`: crea la tabla, sus índices y el control de una sola ficha por fila. No cambia datos existentes.
