# Eventos de seguridad sin pérdidas: diseño

## Para qué
Los eventos de `AuditoriaSeguridad` se guardaban aparte y después del cambio. Si ese segundo guardado fallaba, el cambio quedaba hecho y el
evento se perdía sin que nadie se enterara.

**No incluye:** registro de exportaciones e impresiones, protección de los registros contra cambios en la base, ni los cierres de sesión de
`AuditoriaSesiones`.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Según la operación** | **Elegida.** Los cambios de datos se guardan junto con su evento; el inicio de sesión y los resguardos siguen, y su evento espera en la PC. |
| B. Exigir siempre el evento | Es más simple, pero una falla de la auditoría impediría entrar a vender. |
| C. Sólo avisar la falla | Alguien se entera, pero el evento se pierde igual. |

## Reglas
1. **Juntos o ninguno:** medios de pago (alta, cambio, activar, desactivar), usuarios y grupos (alta, modificación, baja, reactivación,
   eliminación), blanqueo de clave, cambio de la clave propia y desbloqueo. Si el evento no se puede guardar, el cambio tampoco, y se pide
   reintentar.
2. **La operación sigue y el evento espera:** inicios de sesión, intentos fallidos, bloqueos automáticos, recuperación de clave por correo,
   resguardos, verificaciones y restauraciones.
3. Los eventos en espera se guardan en `%LocalAppData%\Scriptum\eventos-pendientes-<base>.jsonl`, uno por línea. El nombre de la base evita
   que los de una base de prueba terminen en la real. Nunca llevan claves.
4. Se cargan solos con el siguiente evento que se pueda guardar o al entrar a Inicio, con cualquier usuario. Conservan la fecha, el usuario y
   el equipo originales.
5. Cada uno lleva un código único (`AUD_Codigo`): si se corta la luz entre la carga y el borrado del archivo, no se carga dos veces. Tampoco si
   la base lo había guardado pero la respuesta no llegó.
6. `AUD_Codigo` sólo lo tienen los cargados desde el archivo: así se reconocen en "Eventos de seguridad" como "Cargado después".
7. Una línea ilegible se aparta en un archivo `.ilegibles` y no frena a las demás.
8. El ajuste de stock toma el usuario de la sesión, no de la pantalla.

## Pantallas
- **Inicio:** tarjeta "Auditoría" con la cantidad de eventos sin cargar en esa PC, sólo con el permiso `VerAuditoria`.
- **Auditoría → Eventos de seguridad:** columna "Carga".

## Límites
- El aviso muestra los eventos de la PC en la que se está.
- Quien tenga acceso a esa PC puede borrar el archivo antes de que se cargue.
- Si tampoco se puede escribir el archivo, el evento se pierde.

## Migración
`AuditoriaEventosPendientes`: agrega `AUD_Codigo` (opcional) y su índice único. No cambia datos existentes.
