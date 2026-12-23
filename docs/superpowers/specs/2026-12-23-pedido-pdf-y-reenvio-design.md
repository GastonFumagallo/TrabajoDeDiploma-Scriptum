# Pedido en PDF, reenvío y reclamo por correo: diseño

## Para qué
Hoy el correo sale una sola vez, al emitir, y no se puede volver a mandar. Quien compra ve qué está atrasado, pero reclama por fuera
del sistema y no le queda constancia.

**No incluye:** reclamos automáticos, copia a otros destinatarios, plantillas editables ni saber si el proveedor leyó el correo.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Historial de envíos** | **Elegida.** Cada correo queda con fecha, usuario, destinatario y tipo: se puede mostrar cuándo se reclamó. Suma una tabla. |
| B. Sólo el último envío | Cada correo pisa al anterior. |

## Reglas
1. Hay dos tipos de correo: **Pedido** (al emitir y al reenviar) y **Reclamo**.
2. **Reenviar** se puede en *Solicitada* y *Recibida parcialmente*. **Reclamar**, sólo si además la orden está atrasada.
3. Los dos exigen `GenerarOrdenReposicion`, un proveedor con email y la versión actual de la orden.
4. **Pedido:** lista los libros con lo pedido, la fecha prometida si la hay y las observaciones, y adjunta el PDF. Si ya llegó una parte,
   el correo y el PDF suman las columnas "Recibido" y "Falta", para que el proveedor no mande todo de nuevo. El reenvío lo dice en el asunto.
5. **Reclamo:** lista sólo lo que falta, con la fecha prometida y los días de atraso. No adjunta el PDF, que lista el pedido completo.
6. Se puede agregar una **nota** de hasta 500 caracteres, que va en el correo y queda en el historial.
7. Ni el PDF ni el correo muestran costos.
8. Sólo se guardan los envíos que salieron. Reenviar o reclamar no cambia el estado ni la versión de la orden. Si falla, se informa el motivo.
9. Si el correo sale pero no se puede guardar en el historial, se avisa que salió y que no hay que repetirlo.
10. El correo se envía fuera de toda transacción. Si otro puesto cancela la orden mientras sale, el correo no se puede deshacer: el
    historial lo muestra.
11. **PDF:** número, fecha, proveedor, libros con ISBN y cantidad, observaciones y fecha prometida. Se guarda en cualquier estado.
    Si es *Pendiente* dice "BORRADOR" y si es *Cancelada*, "CANCELADA". Se arma con lo guardado: si hay cambios sin guardar, primero pide guardarlos.

## Pantallas
- **Orden**, a la derecha de la cabecera: "Guardar PDF", "Enviar correo" (menú con "Reenviar el pedido" y "Reclamar lo pendiente") y
  "Ver envíos". Cada uno se ve sólo si corresponde; en modo recepción no se ve ninguno.
- **Estado de la orden:** `Último correo: reclamo, 22/12/2026 10:15 (ana)`.
- **Antes de enviar:** una ventana con el destinatario, los libros que van y la nota.
- **Ver envíos:** fecha, tipo, usuario, destinatario y nota, el más nuevo primero.

## Datos
- Tabla `EnviosOrden`: `ENV_ID`, `OR_ID` (se borra con la orden), `ENV_Fecha datetime2`, `ENV_Tipo nvarchar(10)` (`PEDIDO` o `RECLAMO`, con control),
  `ENV_Usuario nvarchar(100) NULL`, `ENV_Email nvarchar(320) NULL`, `ENV_Nota nvarchar(500) NULL`.
- `OR_FechaEnvioCorreo` pasa a la tabla como `PEDIDO` y se elimina. De esos envíos no se sabe quién ni a qué dirección: quedan en `NULL`
  y la pantalla muestra "—".
- Volver atrás la migración recupera la fecha del último `PEDIDO`; el resto del historial se pierde.
- No hay permisos nuevos.
