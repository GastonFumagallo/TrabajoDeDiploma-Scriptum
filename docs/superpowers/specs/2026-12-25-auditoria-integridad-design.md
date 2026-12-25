# Proteger los registros de auditoría: diseño

## Para qué
Cada PC se conecta a la base con su usuario de Windows. Quien tenga ese acceso puede cambiar o borrar una fila de auditoría desde
SQL Server Management Studio sin que nadie se entere. Se busca que quede a la vista.

**No incluye:** impedir el cambio ni recuperar el valor original. Para eso están los permisos de SQL Server y los resguardos.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Sellos encadenados, aparte** | **Elegida.** Funciona con SQL Server 2019 y no hace esperar a ninguna caja. Deja sin proteger el rato hasta que se sella. |
| B. Sellos dentro de cada operación | No deja ese rato, pero todas las ventas tendrían que esperarse entre sí para encadenarse. |
| C. Tablas "ledger" del motor | También impiden el cambio, pero exigen SQL Server 2022, hay que rehacer las tablas y no se puede volver atrás. |

## Reglas
1. Se sellan los cambios de libros, de fichas y de permisos, los eventos de seguridad, los movimientos de stock y las sesiones cerradas.
2. Cada sello (`SellosAuditoria`) lleva la huella del contenido del registro y un código que además incluye el del sello anterior.
   Los sellos se numeran de corrido: un salto indica que falta uno.
3. Se sella al abrir el menú, cada un minuto, al salir, antes de un resguardo desde el programa y antes de verificar. Sella una sola PC por
   vez; las demás lo dejan para la próxima. Un registro que se está guardando no se espera: se sella después, sin importar su número.
4. Cada PC guarda en un archivo el último sello que vio. Antes de avanzarlo comprueba que siga en la base: si no está, no lo toca, para no
   perder la prueba. Sólo avanza si después de esa marca hay una restauración hecha desde el programa.
5. "Verificar integridad" (permiso `VerAuditoria`) informa los registros modificados, los borrados, los sellos que faltan o fueron alterados y
   la marca de la PC que no coincide. Deja el evento `AUDITORIA_VERIFICADA` con el resultado y menciona la última restauración.
6. Una sesión ya cerrada no se vuelve a escribir: si se la cerró en forma forzada desde otra PC, salir de la primera no lo pisa.

## Límites
- No ve lo alterado antes de sellarse, ni una fila falsa agregada a mano.
- Lo anterior a la primera vez se sella como esté.
- No hay clave secreta: quien rehaga toda la cadena y cambie además el archivo de cada PC no sería detectado.
- Una alteración detectada se sigue informando siempre. Si la base se restauró por fuera del programa, la PC lo informa como una falta hasta que
  se borre su archivo de marca.
