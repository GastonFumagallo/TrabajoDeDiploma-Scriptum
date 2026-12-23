# Defensa — Iteración 2: órdenes de reposición

Guía para explicar qué se profesionalizó y por qué. El detalle funcional está en `CU-04-gestionar-ordenes-de-reposicion.md`.

## 1. Problema

| Antes | Consecuencia |
|---|---|
| Una orden se recibía una sola vez y se cerraba. | Si llegaba la mitad, el resto se perdía de vista. |
| Las reglas de cada estado estaban repartidas en comparaciones de texto. | Agregar un estado obligaba a revisar el servicio y dos pantallas. |
| Los permisos se controlaban sólo en la pantalla y el usuario lo informaba ella. | Otro camino al servicio los salteaba. |
| Nada avisaba que otro puesto había cambiado la orden. | El último en guardar pisaba al anterior. |
| No se sabía para cuándo prometía entregar cada proveedor. | Nadie reclamaba un pedido demorado hasta que faltaba el libro. |
| El mínimo, el punto y el óptimo se cargaban a ojo. | Se pedía de más de lo que no se vende y de menos de lo que sí. |
| El correo se enviaba antes de guardar el cambio. | Podía salir un pedido de una orden recién cancelada. |

## 2. Solución

- **Entregas parciales:** cada entrega es una `RecepcionOrden` con remito, cantidades y costos. La orden sigue abierta mientras falte algo.
- **Patrón State:** cada estado es una clase que dice qué permite y a cuál pasa.
- **Permisos y usuario en el servicio:** cada operación exige su permiso y toma el usuario de la sesión.
- **Versión y bloqueo:** si otro cambió la orden, no se guarda nada y se cargan los datos actuales.
- **Correo:** primero se confirma el cambio, después se envía. Si no sale, la orden vuelve a borrador. El pedido va con su PDF.
- **Reenvío y reclamo:** se puede repetir el pedido o reclamar sólo lo que falta de una orden atrasada. Cada correo queda en un historial.
- **Anular una entrega mal cargada:** no se borra. Queda marcada con usuario y motivo, su stock sale y la orden puede reabrirse.
- **Fecha prometida:** se propone según el plazo del proveedor y se confirma al emitir. La lista muestra las atrasadas y el reporte, quién cumple.
- **Borradores todo o nada:** se crean todos en un solo guardado, o ninguno.
- **Parámetros según las ventas:** el sistema sugiere mínimo, punto y óptimo con lo vendido y el plazo del proveedor. El encargado elige cuáles aplicar.

## 3. Patrones de diseño del sistema

| Patrón | Dónde | Para qué |
|---|---|---|
| **State** | `Modelo/EstadosOrden` | Comportamiento de la orden según su estado. |
| **Strategy** | Medios de pago | Ajuste y reglas de cada medio al cobrar una venta. |
| **Facade** | `FacadeVentas` | Una sola entrada a las operaciones de venta. |
| **Singleton** | Servicios de `Controladora` | Una única instancia de cada servicio. |

### Quién es quién en State

| Rol | Clase |
|---|---|
| Contexto | `OrdenReposicion`: guarda el código del estado y le delega las operaciones. |
| Estado abstracto | `EstadoOrdenBase`: define las operaciones y las rechaza por defecto. |
| Estados concretos | `EstadoPendiente`, `EstadoSolicitada`, `EstadoRecibidaParcial`, `EstadoRecibida`, `EstadoCancelada`. |
| Creación | `EstadosOrdenFactory`: del texto guardado en la base a la clase. |

### State frente a Strategy

La estructura es parecida: una clase delega en otra que se puede cambiar. La diferencia es la intención.

| | State | Strategy |
|---|---|---|
| Qué varía | Lo que se puede hacer según el momento. | La forma de hacer un mismo cálculo. |
| Quién elige | El propio estado decide el siguiente. | Se elige desde afuera (el medio de pago). |
| Se conocen entre sí | Sí: *Solicitada* sabe pasar a *Recibida*. | No: una estrategia ignora a las demás. |

### State frente a una tabla de transiciones

Una tabla (estado, operación → estado nuevo) alcanza si sólo cambia el estado. Acá cada operación además valida un motivo, guarda
fechas y usuario, o decide el destino según lo que falte. Esa lógica igual terminaría en condicionales al lado de la tabla.

## 4. Versión y bloqueo

1. La pantalla recuerda la versión que leyó (`OR_Version`).
2. Al guardar, el servicio lee la orden bloqueándola (`UPDLOCK, ROWLOCK`) dentro de una transacción.
3. Si la versión no coincide, se rechaza. Si coincide, la aumenta en 1 y sigue.

El bloqueo resuelve el choque **en el mismo instante**; la versión, el choque **con minutos de diferencia**. Hacen falta los dos.

## 5. Doce preguntas

**1. ¿Por qué State y no un `switch`?**
Porque el `switch` se repetía en cada operación y en cada pantalla. Ahora las reglas de un estado están en una sola clase.

**2. ¿Qué hubo que tocar para agregar *Recibida parcialmente*?**
Su clase, su lugar en la fábrica y las transiciones que llegan a ella. Las pantallas preguntan `PuedeRecibir`, no el nombre del estado.
Para agregar una *operación* (anular una entrega) alcanzó con sumarla al estado abstracto, que la rechaza por defecto, y redefinirla
en los dos estados que la permiten. Los otros tres no se tocaron.

**3. ¿Por qué se guarda un texto y no la clase?**
La base guarda datos, no comportamiento. La fábrica obtiene la clase a partir del texto. Como los estados no tienen datos propios,
alcanza una instancia de cada uno.

**4. ¿Por qué no se guarda la cantidad recibida en la orden?**
Porque sería el mismo dato en dos lugares y podrían no coincidir. Se suma siempre desde las entregas.

**5. ¿Qué pasa si dos personas cargan la misma entrega?**
Entra la primera. La segunda ya no tiene la versión actual, así que se rechaza y el stock suma una sola vez. Hay una prueba que lo verifica.

**6. ¿Por qué no se cancela una orden recibida en parte?**
Porque esa mercadería ya está en el stock. Se cierra con faltante: conserva lo que llegó y explica por qué no se espera el resto.

**7. ¿Por qué el correo se envía fuera de la transacción?**
Porque no se puede deshacer, y porque mantendría la orden bloqueada mientras responde el servidor. Si falla, se compensa volviendo
la orden a borrador, salvo que otro ya la haya cambiado.

**8. ¿Y si el programa se corta justo después de confirmar y antes de enviar?**
La orden queda *Solicitada* y la pantalla muestra "Sin envío de correo registrado". Desde ahí se manda con "Enviar correo". Que salga solo
requeriría una cola de correos pendientes.

**9. ¿Por qué se controlan los permisos dos veces?**
La pantalla los usa por comodidad, para no mostrar lo que no corresponde. El servicio los exige por seguridad.

**10. ¿Cómo se probó?**
Pruebas unitarias de todas las combinaciones de estado y operación. Pruebas de integración contra SQL Server para permisos, versión,
correo (reemplazado, sin enviar), entregas, reportes y migración, con varias que corren operaciones a la vez.

**11. ¿Por qué *Atrasada* no es un estado?**
Porque nadie la pasa a ese estado: el paso del tiempo sí. Haría falta un proceso diario que la actualice, y sólo cambiaría un color, no lo
que se puede hacer con la orden. Se calcula comparando la fecha prometida con la de hoy.

**12. ¿Por qué se guardan dos fechas prometidas?**
La actual dice cuándo reclamar. La original mide al proveedor: si se midiera con la actual, alcanzaría con reprogramar para cumplir siempre.

**13. ¿Por qué el reclamo no lleva el PDF?**
Porque el PDF es el pedido completo y el reclamo pide una sola cosa: lo que falta. Al reenviar un pedido recibido en parte sí va, y muestra
lo recibido y lo que falta para que no manden todo de nuevo.

**14. ¿Por qué un historial y no la fecha del último correo?**
Porque la fecha se pisaba: después de reclamar ya no se sabía cuándo se pidió ni cuántas veces se insistió.
