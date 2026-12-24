| UNIVERSIDAD ABIERTA INTERAMERICANA — Facultad de Tecnología Informática | | | |
|---|---|---|---|
| **Materia:** Ingeniería de Software | **Docente:** [completar] | | **Fecha:** [completar] |
| **Alumno:** [completar] | | **Legajo:** [completar] | |
| **Localización:** Rosario | **Comisión:** [completar] | **Turno:** [completar] | **Año:** 2026 |
| **SCRIPTUM** | | | **Versión:** 1 |
| Descripción Proyecto | | | |

---

# Propuesta de Proyecto

## Nombre del Proyecto

Sistema para la Gestión de Librerías.

## Siglas del Proyecto

SCRIPTUM

## Descripción

SCRIPTUM es una aplicación de escritorio orientada a la administración interna de una librería. Está
desarrollada en C# sobre .NET con interfaz Windows Forms, y persiste su información en una base de
datos SQL Server mediante Entity Framework Core. El sistema permite al personal de la librería registrar
las ventas de mostrador a través de un punto de venta ágil, controlar la caja diaria desde su apertura
hasta el arqueo de cierre, mantener actualizado el catálogo de libros y su stock, administrar la cartera
de clientes y de proveedores, y emitir órdenes de reposición de mercadería. Complementariamente, ofrece
reportes de gestión con gráficos y exportación a Excel y PDF. El acceso se controla mediante usuarios,
grupos y permisos configurables, de modo que cada integrante del personal (por ejemplo, el encargado y
los vendedores o cajeros) opera únicamente las funciones que le corresponden. El sistema estará
destinado exclusivamente al uso interno del personal de la librería.

## Motivación

Actualmente, los procesos de la librería se llevan de forma manual y descentralizada: las ventas se
anotan en papel o en planillas, el stock se controla por conteo visual y la caja se cuadra al final del
día sin un registro confiable de lo vendido por cada medio de pago. Esta situación genera problemas
concretos: libros que figuran disponibles pero ya no están en góndola, demoras en el cobro mientras se
busca un título o se calcula un descuento, diferencias de caja que no pueden explicarse y pedidos a
proveedores que se realizan tarde, cuando el producto ya se agotó. Además, al no identificar los libros
por su ISBN, un mismo título puede registrarse más de una vez y distorsionar las existencias. Frente al
crecimiento del volumen de ventas y del catálogo, la librería necesita sistematizar sus operaciones para
reducir errores, agilizar la atención en el mostrador y contar con información confiable para la toma de
decisiones.

## Objetivos

### Objetivo General

Desarrollar un sistema de gestión interno para librerías que permita al personal registrar ventas de
mostrador, controlar la caja diaria, administrar el catálogo, el inventario, los clientes y los
proveedores, y consultar reportes de gestión, garantizando la integridad del stock, la trazabilidad de
cada operación y un control de acceso acorde al rol de cada usuario.

### Objetivos Específicos

- Autenticar a los usuarios del sistema y restringir sus funciones mediante grupos y permisos
  configurables por módulo, formulario y acción.
- Registrar, modificar, dar de baja y reactivar libros, identificándolos por ISBN y clasificándolos por
  género, con precio de costo, precio de venta y parámetros de stock (mínimo, punto de reposición y
  óptimo).
- Registrar ventas de mostrador mediante un punto de venta con búsqueda por ISBN, título, autor o
  editorial, validación de stock en tiempo real, descuentos y ajustes según el medio de pago.
- Controlar la caja diaria: apertura con monto inicial, asociación de cada venta a la caja abierta,
  arqueo con detección de faltantes o sobrantes, cierre y consulta del historial.
- Mantener el inventario actualizado: descontar stock en cada venta, reponerlo ante anulaciones y
  recepciones, permitir ajustes manuales y conservar el historial de movimientos de cada libro.
- Administrar clientes (con un cliente “Consumidor Final” por defecto) y proveedores, junto con los
  libros que provee cada uno y su precio de compra.
- Generar, emitir y recibir órdenes de reposición a proveedores a partir de los libros con stock bajo, y
  seguir las entregas atrasadas.
- Emitir reportes de ventas, productos, stock, clientes y compras, con gráficos y exportación a Excel y
  PDF.

## Alcance

SCRIPTUM será una herramienta de uso exclusivo del personal de la librería; los clientes finales no
acceden al sistema. Permitirá a los vendedores o cajeros registrar las ventas de mostrador sobre una caja
abierta, buscar libros por ISBN o por texto, aplicar descuentos autorizados y emitir el comprobante de
cada venta. El encargado podrá abrir y cerrar la caja diaria con su arqueo, administrar el catálogo y el
inventario, gestionar clientes y proveedores, emitir órdenes de reposición y consultar los reportes de
gestión. Por su parte, el administrador del sistema podrá dar de alta usuarios, organizarlos en grupos y
definir qué acciones puede realizar cada uno. El sistema opera en una única librería, con una sola caja
abierta a la vez, y puede usarse desde más de un puesto de forma simultánea sobre la misma base de
datos.

### Inclusiones

**Primera iteración — Seguridad, catálogo, ventas y caja**

- Gestión de seguridad: inicio y cierre de sesión, cierre automático por inactividad, bloqueo por
  intentos fallidos, recuperación y cambio de contraseña.
- Gestión de usuarios: alta, modificación, baja lógica, reseteo de clave y desbloqueo.
- Gestión de grupos y permisos: asignación de acciones por módulo y formulario.
- Gestión de libros: alta, modificación, baja lógica y reactivación, con ISBN, género y parámetros de
  stock.
- Gestión de géneros literarios.
- Gestión de clientes: alta, modificación, baja lógica y reactivación; cliente “Consumidor Final” por
  defecto.
- Gestión de medios de pago: alta, modificación (nombre, tipo y porcentaje de ajuste) y activación o
  desactivación.
- Control de caja diaria: apertura con monto inicial, ingresos y egresos de efectivo ajenos a las ventas,
  arqueo y cierre.
- Registro de ventas en el punto de venta (caso de uso core), con descuento de stock y emisión de ticket.
- Consulta, detalle, reimpresión de comprobante y anulación de ventas, con reintegro del efectivo desde la
  caja abierta.
- Devolución de parte de una venta, con reintegro de lo pagado, reposición del stock y comprobante propio.
- Cuenta corriente de clientes: venta fiada hasta un límite, cobro de la deuda con recibo y estado de cuenta.

**Segunda iteración — Proveedores, inventario, reposición y reportes**

- Gestión de proveedores: alta, modificación, baja lógica y reactivación, con los libros que provee y su
  precio de compra.
- Gestión de inventario: semáforo de estado de stock, ajustes manuales, conteo físico e historial de
  movimientos, y avisos en el inicio de lo que está pendiente.
- Gestión de órdenes de reposición: generación de borradores, emisión al proveedor por correo
  electrónico con el pedido en PDF, fecha prometida y aviso de atrasos, reenvío y reclamo con historial
  de correos, recepción de mercadería en una o varias entregas, anulación de entregas y cancelación.
- Devoluciones a proveedores: comprobante en PDF y respuesta del proveedor (reposición, nota de crédito
  o rechazo).
- Facturas de proveedores: carga por entrega, control contra lo recibido, vencimiento y anulación.
- Cuentas de proveedores: saldo, vencimientos, pagos y notas de crédito.
- Historial de cajas cerradas con desglose por medio de pago y totales de diferencias.
- Reportes de gestión con gráficos y exportación a Excel y PDF.
- Exportación e impresión de los listados de libros, clientes, proveedores, usuarios, ventas e
  inventario.

### Exclusiones

- Acceso al sistema por parte de los clientes de la librería y tienda de comercio electrónico.
- Facturación electrónica con AFIP/ARCA. El sistema emite un ticket interno (no fiscal).
- Integración con pasarelas de pago, terminales POSNET o lectores de tarjetas. El cobro con tarjeta o
  transferencia se registra, pero no se procesa.
- Vencimientos, intereses y recordatorios de pago en la cuenta corriente de clientes.
- Pagos combinados con más de dos medios en una misma venta.
- Pagos a proveedores sin factura, retenciones, seguimiento de cheques y conexión con el banco.
- Gestión de varias sucursales o de varias cajas abiertas en simultáneo.
- Liquidación de sueldos y gestión de recursos humanos del personal.

---

# Requerimientos

## Requerimientos Funcionales

| Código | Nombre | Descripción |
|---|---|---|
| **RF1** | Iniciar sesión *(primera iteración)* | El usuario debe poder iniciar sesión con nombre de usuario y contraseña. El sistema lo autentica, carga los permisos de sus grupos y de su configuración personal, y le muestra solo las secciones habilitadas. Tras 5 intentos fallidos consecutivos, la cuenta se bloquea durante 15 minutos. Si el usuario tiene una clave temporal, el sistema lo obliga a cambiarla antes de continuar. |
| **RF2** | Cerrar sesión *(primera iteración)* | El usuario debe poder cerrar su sesión activa, y el sistema lo redirige a la pantalla de inicio de sesión. Si no registra actividad durante 15 minutos, el sistema cierra la sesión automáticamente. Cada inicio y cierre queda registrado para auditoría. |
| **RF3** | Recuperar y cambiar contraseña *(primera iteración)* | El usuario que olvidó su contraseña puede solicitar una clave temporal indicando su usuario y correo; el sistema la envía por correo electrónico con una vigencia de 30 minutos. Desde el menú, cualquier usuario puede cambiar su contraseña, que debe tener al menos 8 caracteres, combinar letras y números y no contener el nombre de usuario. |
| **RF4** | Gestionar usuarios *(primera iteración)* | El administrador podrá dar de alta, modificar, dar de baja y reactivar usuarios, asignándoles uno o más grupos. Al crear un usuario, el sistema genera una clave temporal. También podrá resetear la clave y desbloquear cuentas bloqueadas. El nombre de usuario y el correo no pueden repetirse. |
| **RF5** | Gestionar grupos y permisos *(primera iteración)* | El administrador podrá crear, modificar y eliminar grupos (por ejemplo, Administrador, Encargado, Vendedor), activarlos o desactivarlos y asignarles permisos desde un árbol organizado por módulo, formulario y acción. Los usuarios heredan los permisos de todos sus grupos. |
| **RF6** | Gestionar libros *(primera iteración)* | El encargado podrá dar de alta, modificar, dar de baja (baja lógica) y reactivar libros, con ISBN (opcional, único), título, autor, editorial, género, año de publicación, descripción, precio de costo, precio de venta, stock inicial, stock mínimo, punto de reposición y stock óptimo. El sistema muestra el margen calculado y permite asociar proveedores con su precio de compra. Los libros dados de baja no se ofrecen en el punto de venta. |
| **RF7** | Gestionar géneros *(primera iteración)* | El encargado podrá registrar géneros literarios con nombre y descripción, para clasificar los libros y filtrarlos en listados, inventario y reportes. |
| **RF8** | Gestionar clientes *(primera iteración)* | El vendedor o encargado podrá dar de alta, modificar, dar de baja y reactivar clientes, con documento (DNI o CUIT, sin repetir), nombre y apellido, teléfono, correo, dirección, localidad y límite de crédito. El sistema mantiene un cliente “Consumidor Final” que se usa por defecto en las ventas y no puede darse de baja. |
| **RF9** | Gestionar medios de pago *(primera iteración)* | El encargado, con el permiso correspondiente, podrá registrar medios de pago, modificarlos y activarlos o desactivarlos. Cada medio tiene un tipo (efectivo, débito, crédito, transferencia, cuenta corriente u otro) y un porcentaje de ajuste entre −50 % y +50 % que se aplica sobre el total; los valores iniciales son tarjeta de crédito +10 %, tarjeta de débito −5 %, transferencia −2 % y efectivo sin ajuste. Un cambio de porcentaje solo afecta a las ventas futuras, y el tipo no puede cambiarse si el medio ya tiene ventas. Solo los medios activos se ofrecen al vender y siempre queda al menos uno. El medio de cuenta corriente es único y viene desactivado. |
| **RF10** | Controlar caja diaria *(primera iteración)* | El encargado podrá abrir la caja indicando el monto inicial en efectivo; solo puede haber una caja abierta a la vez. Al cerrarla, el sistema muestra las ventas del turno totalizadas por medio de pago (una venta pagada con dos medios suma a cada uno lo suyo) y el efectivo esperado (monto inicial más ventas en efectivo, cobros de cuenta corriente en efectivo e ingresos, menos egresos, reintegros y devoluciones en efectivo). El encargado ingresa el efectivo contado; si hay diferencia, la observación es obligatoria. El cierre deja registrados el arqueo y la diferencia. Con la caja abierta, el usuario autorizado podrá registrar ingresos (cambio, aporte, otro) y egresos (retiro, gasto, otro) de efectivo; el pago a un proveedor en efectivo crea su egreso (RF21); un egreso no puede superar el efectivo de la caja. Un movimiento no se modifica ni se borra: se anula con motivo mientras la caja siga abierta. |
| **RF11** | Registrar venta *(primera iteración — CORE)* | El vendedor podrá registrar una venta de mostrador: buscar libros por ISBN, título, autor o editorial; armar el carrito validando el stock disponible; elegir cliente (o Consumidor Final) y medio de pago; aplicar un descuento manual (hasta 30 %, solo con permiso); e ingresar el monto recibido en efectivo para calcular el vuelto. El pago puede dividirse entre dos medios distintos, cada uno con su propio recargo o descuento. Con el permiso correspondiente, todo o una parte puede venderse con cuenta corriente a un cliente registrado, sin superar su disponible. El sistema exige una caja abierta, revalida precios y stock contra la base de datos, descuenta el stock, asocia la venta a la caja y emite el comprobante, todo en una única transacción. Después de una devolución se puede iniciar una venta para el mismo cliente, para resolver un cambio de libro. |
| **RF12** | Gestionar ventas *(primera iteración)* | El usuario podrá consultar las ventas filtrando por período, cliente o DNI, número de comprobante, estado y medio de pago, con totales de recaudación, cantidad de ventas, ticket promedio y anuladas; al filtrar por un medio, los totales suman solo lo cobrado con él. Podrá ver el detalle de una venta, reimprimir su comprobante y anularla indicando un motivo; la anulación devuelve el stock y conserva la venta en el historial. Si la venta se cobró en efectivo en una caja ya cerrada, el dinero se descuenta de la caja abierta, que debe tener efectivo suficiente; el arqueo cerrado no cambia. Con el permiso correspondiente podrá registrar la devolución de algunos libros dentro de los 30 días de la venta (plazo configurable), indicando cuáles están dañados y el motivo. El sistema reintegra lo que se pagó por ellos, con los descuentos y recargos de la venta y repartido entre los medios con que se pagó (lo fiado se descuenta de la deuda); repone los libros sanos; descuenta el efectivo de la caja abierta y emite un comprobante. Una devolución se anula con motivo mientras su caja siga abierta, y una venta con devoluciones ya no se puede anular. |
| **RF13** | Consultar historial de cajas *(segunda iteración)* | El encargado podrá consultar las cajas cerradas filtrando por fecha y por cajero, y ver para cada una el desglose por medio de pago, las devoluciones, el arqueo, la diferencia y las observaciones, junto con el total recaudado, el total neto de diferencias y los faltantes acumulados. |
| **RF14** | Gestionar proveedores *(segunda iteración)* | El encargado podrá dar de alta, modificar, dar de baja y reactivar proveedores, con CUIT (único), razón social, condición fiscal, persona de contacto, teléfono, correo, dirección, plazo de entrega habitual (de 1 a 365 días corridos, opcional) y observaciones. El sistema muestra cuántos libros provee cada uno y cuántas órdenes activas tiene. Con tres o más órdenes recibidas en el último año, la ficha muestra cuántos días tarda de verdad y permite usar ese valor como plazo. |
| **RF15** | Gestionar inventario *(segunda iteración)* | El encargado podrá consultar las existencias con un semáforo de estado (normal, a reponer, crítico, sin stock) y el valor del stock a costo; ajustar el stock por ingreso, egreso o conteo físico indicando un motivo; modificar los parámetros de stock mínimo, punto de reposición y óptimo, a mano o eligiendo los que el sistema sugiere según las ventas y el plazo del proveedor (el cargado o, si falta, el que resulta de sus entregas); elegir el proveedor habitual de cada libro (si no se elige, es el más barato), y consultar el historial de movimientos de cada libro. Al entrar al sistema, el inicio avisa qué hay pendiente (libros para pedir, órdenes atrasadas, borradores, devoluciones sin respuesta y facturas de proveedores vencidas o por vencer) y lleva a cada lista. El stock nunca puede quedar negativo. |
| **RF16** | Gestionar órdenes de reposición *(segunda iteración)* | El encargado podrá generar órdenes de reposición a partir de los libros con stock bajo (el sistema las agrupa por proveedor y sugiere la cantidad hasta el stock óptimo), editarlas como borrador, emitirlas al proveedor por correo electrónico con el pedido en PDF, registrar cada entrega con su remito, la cantidad y el costo real recibidos (lo que incrementa el stock) y cancelarlas indicando un motivo. Si llega una parte, la orden queda abierta hasta completarse o hasta que se la cierre con faltante, indicando el motivo. Al emitir, el sistema propone la fecha prometida según el plazo del proveedor, cargado o real; cambiarla después exige un motivo, y las órdenes vencidas se señalan y se filtran como atrasadas. Mientras se espera mercadería, el pedido puede reenviarse, y si está atrasada, reclamarse lo que falta; cada correo enviado queda en un historial. Si una entrega cambia el costo de un libro, el sistema propone un precio de venta que conserva el margen, y el encargado elige cuáles aplicar. Si el servidor de correo no responde en 30 segundos, el sistema lo informa y advierte que el correo pudo haber salido. Con un permiso propio se puede anular una entrega mal cargada, con motivo: el stock se descuenta, la entrega queda en el historial y la orden se recalcula; si ya no hay stock suficiente o ya se devolvió parte de esa entrega, no se anula. Si otro usuario modificó la orden, el sistema avisa y no guarda los cambios. Detalle en CU-04. |
| **RF17** | Generar reportes *(segunda iteración)* | El encargado podrá generar reportes por período: ventas por período, ventas por medio de pago, ranking de libros más vendidos, stock sin movimiento, valorización del stock, mejores clientes, cuentas corrientes de clientes, compras por proveedor y órdenes de reposición. Una venta pagada con dos medios cuenta en cada uno solo por la parte que cubrió (en el ranking de libros cuenta la venta entera). El de compras por proveedor muestra además qué porcentaje de las órdenes se completó a tiempo, cuánto se le devolvió, su plazo cargado y el real, y cuántas facturas no coincidieron con lo recibido. Cada reporte se muestra como tabla y como gráfico, y puede exportarse a Excel o PDF. |
| **RF18** | Gestionar cuenta corriente de clientes *(primera iteración)* | El usuario con el permiso correspondiente podrá consultar el estado de cuenta de un cliente (límite, deuda, disponible y todos los movimientos con su saldo) y registrar lo que paga, total o parcialmente, con cualquier medio activo menos la propia cuenta corriente, sin recargo ni descuento. El cobro exige una caja abierta, no puede superar la deuda, emite un recibo y, si es en efectivo, suma a la caja. Se anula con motivo mientras su caja siga abierta. El saldo se calcula siempre a partir de las ventas, devoluciones y cobros. Un cliente con saldo distinto de cero no puede darse de baja. |
| **RF19** | Gestionar devoluciones a proveedores *(segunda iteración)* | El usuario con el permiso correspondiente podrá devolver al proveedor libros de una entrega registrada, por fallados, equivocados o sin vender, sin superar lo recibido ni lo que hay en stock. Al registrarla, los libros salen del stock y se puede guardar un comprobante en PDF. Después se carga la respuesta: el proveedor los repuso (vuelven al stock), los acreditó (con nota de crédito e importe) o los rechazó (con motivo, y se indica si vuelven al stock). Mientras no haya respuesta, puede anularse con motivo. Detalle en CU-05. |
| **RF20** | Registrar facturas de proveedores *(segunda iteración)* | El usuario con el permiso correspondiente podrá cargar la factura de una o varias entregas completas de un proveedor, con número, fecha, vencimiento opcional, total y otros importes (flete o percepciones). El sistema la compara con lo recibido a su costo real; si no coincide, pide confirmarla y deja la diferencia a la vista. No admite dos veces el mismo número de un proveedor ni la misma entrega. Una factura no se edita: se anula con motivo y sus entregas vuelven a quedar sin facturar. El sistema muestra cuántas entregas faltan facturar. Detalle en CU-06. |
| **RF21** | Gestionar cuentas de proveedores *(segunda iteración)* | El usuario podrá consultar cuánto se le debe a cada proveedor, qué está vencido, el próximo vencimiento y todos los movimientos con su saldo, que se calcula siempre a partir de las facturas, los pagos y las notas de crédito. Con el permiso correspondiente podrá registrar un pago por una o varias facturas, enteras o en parte: el sistema propone primero las que vencen antes. Puede ser en efectivo de la caja abierta (crea el egreso), por transferencia, cheque u otro medio, y puede descontar notas de crédito, tanto las de devoluciones acreditadas como las que se carguen aparte. No admite pagar más de lo que falta. Un pago no se edita: se anula con motivo y, si fue en efectivo, solo mientras esa caja siga abierta. Detalle en CU-07. |

## Requerimientos No Funcionales

| Código | Nombre | Descripción |
|---|---|---|
| **RNF1** | Seguridad y permisos | El sistema debe autenticar a los usuarios y autorizar cada sección y acción según los permisos de sus grupos y su configuración personal. Las contraseñas se almacenan con hash PBKDF2-SHA256 (600 000 iteraciones y salt aleatorio), nunca en texto plano. Las operaciones sensibles (abrir y cerrar caja, registrar ingresos y egresos, consultar el historial de cajas, registrar y anular ventas, vender y cobrar con cuenta corriente, aplicar descuentos, gestionar medios de pago, y generar, emitir, reprogramar, enviar, recibir, cancelar y cerrar órdenes de reposición, anular sus entregas, devolver libros al proveedor, registrar y anular sus facturas y pagarle) se validan también en la capa de negocio. |
| **RNF2** | Auditoría y trazabilidad | El sistema debe registrar los inicios y cierres de sesión, los eventos de seguridad (intentos fallidos, bloqueos, cambios de clave), los cambios en las fichas de libros, clientes, proveedores, usuarios y grupos, con cada permiso agregado o quitado (usuario, fecha, valor anterior y valor nuevo), y todo movimiento de stock con fecha, usuario, stock anterior, stock resultante y comprobante de referencia. Las ventas, las órdenes, sus entregas, las devoluciones a proveedores, sus facturas y sus pagos no se eliminan: se anulan o cancelan conservando fecha, usuario y motivo. Cada correo enviado al proveedor queda registrado con fecha, usuario y destinatario. Un evento de seguridad no se pierde si la base no lo acepta: el cambio que lo origina no se guarda, o el evento espera en la PC hasta poder cargarse. |
| **RNF3** | Usabilidad | La interfaz debe ser clara, minimalista y consistente en todas las pantallas: fondo azul claro, paneles en azul pizarra, texto blanco de alto contraste sobre los paneles y menú lateral sin bordes. Las operaciones frecuentes deben poder realizarse con el teclado (atajos F2 a F8, Enter, Esc y Supr), y los campos obligatorios deben señalarse con asterisco y validarse antes de guardar. |
| **RNF4** | Disponibilidad | El sistema debe estar disponible y operativo durante todo el horario de atención de la librería, y permitir que varios puestos trabajen en simultáneo sobre la misma base de datos. |
| **RNF5** | Integridad de datos | El sistema no debe permitir que el stock de un libro quede negativo, ni registrar ventas sin una caja abierta, ni tener más de una caja abierta a la vez. Cada venta, anulación, recepción, anulación de una entrega y cierre de caja debe ejecutarse en una única transacción: si algo falla, no queda ningún cambio a medias. Las modificaciones concurrentes sobre un mismo registro deben detectarse y no pisarse entre sí. |
| **RNF6** | Rendimiento en la búsqueda | En el punto de venta, la lectura de un ISBN con el lector de código de barras debe agregar el libro al carrito de forma inmediata, y la búsqueda por texto debe mostrar sugerencias mientras el vendedor escribe, sin demoras perceptibles. |
| **RNF7** | Mantenibilidad | El sistema debe respetar una arquitectura en capas (Vista, Controladora, Modelo y Servicios), de modo que las reglas de negocio no dependan de la interfaz y puedan modificarse sin afectar las demás capas. |
| **RNF8** | Plataforma | El sistema debe ejecutarse en equipos con Windows y .NET, y utilizar SQL Server como motor de base de datos. Los parámetros configurables (cadena de conexión, tasa de IVA, descuento máximo, servidor de correo) deben residir en un archivo de configuración y no en el código. |

---

# Prototipos de Interfaz Gráfica

Las siete pantallas siguientes corresponden a formularios que ya existen en el sistema, por lo que las
capturas pueden tomarse directamente de la aplicación. Los wireframes describen su disposición para
documentarla o replicarla en Figma o Draw.io.

**Convenciones visuales comunes a todas las pantallas:**

| Elemento | Estilo |
|---|---|
| Fondo de formularios | Azul claro `#D6E4F0` |
| Paneles, tarjetas y menú lateral | Azul pizarra `#4C6378`, sin bordes visibles |
| Botones | Azul oscuro `#34495E` con texto blanco; al pasar el mouse, `#6C8399` |
| Texto sobre paneles | Blanco `#FFFFFF` |
| Texto sobre fondo claro | Gris casi negro `#1F1F1F` |
| Grillas (`DataGridView`) | Fondo blanco, filas alternas gris `#F5F5F5`, líneas `#DCDCDC`, selección de fila completa |
| Validación | Mensaje de error junto al campo y aviso en ventana emergente; los obligatorios llevan `*` |

## 1. Inicio de Sesión

**a) Descripción funcional de los controles**

| Control | Tipo | Comportamiento |
|---|---|---|
| Logo SCRIPTUM | Imagen | Identidad del sistema, en el panel izquierdo. |
| USUARIO | Campo de texto | Obligatorio. |
| CONTRASEÑA | Campo de texto oculto | Obligatorio. |
| LOGIN | Botón | Autentica. Ante error muestra *“Usuario o clave incorrecta”* sin indicar cuál de los dos falló. Si la cuenta está bloqueada, informa los minutos restantes. |
| Olvidé mi contraseña | Enlace | Abre el formulario de recuperación (usuario y correo). |
| — | Diálogo emergente | Si el usuario ingresó con clave temporal, el sistema abre el cambio de contraseña obligatorio antes de mostrar el menú. |

**b) Wireframe**

```
┌──────────────────────────────────────────────────────────────────────┐
│ SCRIPTUM                                                   ─  □  ✕   │
├────────────────────────────┬─────────────────────────────────────────┤
│                            │                                         │
│                            │            INICIAR SESIÓN               │
│                            │                                         │
│        ┌──────────┐        │   USUARIO                               │
│        │  LOGO    │        │   ┌─────────────────────────────────┐   │
│        │ SCRIPTUM │        │   │                                 │   │
│        └──────────┘        │   └─────────────────────────────────┘   │
│                            │   CONTRASEÑA                            │
│   Sistema de Gestión       │   ┌─────────────────────────────────┐   │
│   para Librerías           │   │ ••••••••                        │   │
│                            │   └─────────────────────────────────┘   │
│   (panel azul pizarra)     │                                         │
│                            │        ┌─────────────────────┐          │
│                            │        │        LOGIN        │          │
│                            │        └─────────────────────┘          │
│                            │          Olvidé mi contraseña           │
│                            │                                         │
└────────────────────────────┴─────────────────────────────────────────┘
```

## 2. Menú Principal

**a) Descripción funcional de los controles**

| Control | Tipo | Comportamiento |
|---|---|---|
| Logo | Imagen | Encabezado del menú lateral. |
| INICIO, CLIENTES, LIBROS, PROVEEDORES, VENTAS, INVENTARIO, REPORTES, USUARIOS, GRUPOS | Botones del menú lateral | Abren cada sección dentro del panel central, sin ventanas nuevas. Solo se muestran los botones de las secciones a las que el usuario tiene permiso. El botón de la sección activa queda resaltado. |
| Título de sección | Etiqueta | Muestra el nombre de la sección abierta (por ejemplo, “VENTAS” o “HISTORIAL DE CAJAS”). |
| Panel central | Contenedor | Al iniciar muestra *“Bienvenido, [nombre]”* y luego aloja la sección elegida. |
| MI CLAVE | Botón | Abre el cambio de contraseña. |
| CERRAR SESIÓN | Botón | Pide confirmación si la sección activa tiene cambios sin guardar o una venta en curso, cierra la sesión y vuelve al inicio de sesión. |

**b) Wireframe**

```
┌──────────────────────────────────────────────────────────────────────┐
│ SCRIPTUM — Sistema de Gestión de Librerías                 ─  □  ✕   │
├────────────────┬─────────────────────────────────────────────────────┤
│  ┌──────────┐  │  INICIO                                             │
│  │   LOGO   │  ├─────────────────────────────────────────────────────┤
│  └──────────┘  │                                                     │
│                │                                                     │
│ ▌ INICIO       │                                                     │
│   CLIENTES     │                                                     │
│   LIBROS       │                                                     │
│   PROVEEDORES  │              Bienvenido, [Nombre]                   │
│   VENTAS       │                                                     │
│   INVENTARIO   │          (fondo azul claro #D6E4F0)                 │
│   REPORTES     │                                                     │
│   USUARIOS     │                                                     │
│   GRUPOS       │                                                     │
│                │                                                     │
│                │                                                     │
│   MI CLAVE     │                                                     │
│ CERRAR SESIÓN  │                                                     │
└────────────────┴─────────────────────────────────────────────────────┘
  menú lateral
  azul pizarra, sin bordes
```

## 3. Gestionar Libros

**a) Descripción funcional de los controles**

| Control | Tipo | Comportamiento |
|---|---|---|
| Nuevo (F2) | Botón | Abre el formulario de libro en modo alta. |
| Modificar (F3) | Botón | Abre el libro seleccionado en modo edición. También con doble click sobre la fila. |
| Dar de baja (F4) | Botón | Pide confirmación y realiza la baja lógica. Si el libro está inactivo, el botón pasa a **Reactivar**. |
| Exportar a Excel / Imprimir (Ctrl+P) | Botones | Exportan o imprimen el listado con los filtros aplicados. |
| Buscar (ISBN, título, autor o editorial) | Campo de texto | Filtra la grilla mientras se escribe. |
| Estado | Lista desplegable | Activos, inactivos o todos. |
| Género | Lista desplegable | Filtra por género. |
| Limpiar filtros | Botón | Restablece los filtros. |
| Grilla de libros | `DataGridView` | Columnas: ISBN, Título, Autor, Editorial, Género, Precio costo, Precio venta, Margen, Stock, Stock mínimo, Proveedores, Estado. Ordenable por columna. |
| Volver | Botón | Regresa al inicio. |

**b) Wireframe**

```
┌──────────────────────────────────────────────────────────────────────┐
│ [MENÚ]  │ LIBROS                                                     │
│         ├────────────────────────────────────────────────────────────┤
│         │ ┌──────────┐┌──────────────┐┌──────────────┐ ┌───────────┐ │
│         │ │Nuevo (F2)││Modificar (F3)││Dar baja (F4) │ │Exportar   │ │
│         │ └──────────┘└──────────────┘└──────────────┘ │a Excel    │ │
│         │                                              └───────────┘ │
│         │ Buscar (ISBN, título, autor o editorial)  Estado   Género  │
│         │ ┌──────────────────────────────────────┐ ┌──────┐┌──────┐  │
│         │ │                                      │ │Activo││Todos │  │
│         │ └──────────────────────────────────────┘ └──────┘└──────┘  │
│         │                                         [Limpiar filtros]  │
│         │ ┌────────────────────────────────────────────────────────┐ │
│         │ │ISBN │Título │Autor│Editorial│Género│P.venta│Stock│Estado│ │
│         │ ├─────┼───────┼─────┼─────────┼──────┼───────┼─────┼──────┤ │
│         │ │     │       │     │         │      │       │     │      │ │
│         │ │     │       │     │         │      │       │     │      │ │
│         │ │     │       │     │         │      │       │     │      │ │
│         │ └────────────────────────────────────────────────────────┘ │
│         │ [Imprimir (Ctrl+P)]                              [Volver]  │
└──────────────────────────────────────────────────────────────────────┘
```

## 4. Formulario Alta / Modificación de Libro

**a) Descripción funcional de los controles**

| Grupo | Control | Comportamiento |
|---|---|---|
| Datos del libro | ISBN | Opcional, 10 o 13 dígitos (se aceptan guiones); no puede repetirse. |
| | Título *, Autor *, Editorial * | Campos de texto obligatorios. |
| | Género * | Lista desplegable con los géneros registrados, con botón para agregar uno nuevo. |
| | Año de publicación, Descripción | Opcionales. |
| Precios | Precio de costo, Precio de venta * | Numéricos. La etiqueta **Margen** se recalcula al modificarlos. |
| Inventario | Stock inicial del alta | Solo en modo alta. En modificación se muestra el **Stock actual** de solo lectura (el stock se ajusta desde Inventario). |
| | Stock mínimo, Punto de reposición, Óptimo | Numéricos; definen el semáforo de inventario y la cantidad sugerida a reponer. |
| Proveedores | Grilla y botón **Agregar** | Proveedores del libro con su precio de compra. |
| Acciones | Guardar / Cancelar | Guardar valida los obligatorios y marca en el campo cada error. Cancelar descarta los cambios. |

**b) Wireframe**

```
┌──────────────────────────────────────────────────────────────────────┐
│ Libro                                                           ✕    │
├──────────────────────────────────────────────────────────────────────┤
│ ┌─ Datos del libro ────────────────────────────────────────────────┐ │
│ │ ISBN         [________________]  Opcional. 10 o 13 dígitos.      │ │
│ │ Título *     [___________________________________________]       │ │
│ │ Autor *      [______________________]  Editorial * [__________]  │ │
│ │ Género *     [Novela         ▼][+]     Año [____]                │ │
│ │ Descripción  [___________________________________________]       │ │
│ └──────────────────────────────────────────────────────────────────┘ │
│ ┌─ Precios ─────────────────────┐ ┌─ Inventario ───────────────────┐ │
│ │ Precio de costo   [________]  │ │ Stock inicial del alta [_____] │ │
│ │ Precio de venta * [________]  │ │ Stock mínimo           [_____] │ │
│ │ Margen: 35,0 %                │ │ Punto de reposición    [_____] │ │
│ └───────────────────────────────┘ │ Óptimo                 [_____] │ │
│                                   └────────────────────────────────┘ │
│ ┌─ Proveedores y precio de compra ─────────────────────────────────┐ │
│ │ [Proveedor           ▼] [Precio ______]  [Agregar]               │ │
│ │ ┌───────────────────────────────┬──────────────┬───────┐         │ │
│ │ │ Proveedor                     │ Precio compra│ Quitar│         │ │
│ │ └───────────────────────────────┴──────────────┴───────┘         │ │
│ └──────────────────────────────────────────────────────────────────┘ │
│ Los campos con * son obligatorios.        [ Guardar ]  [ Cancelar ]  │
└──────────────────────────────────────────────────────────────────────┘
```

## 5. Punto de Venta — Registrar Venta

**a) Descripción funcional de los controles**

| Zona | Control | Comportamiento |
|---|---|---|
| Encabezado | Fecha, usuario y caja | Muestra fecha y hora, el usuario y el número de caja abierta. Sin caja abierta muestra *“⚠ SIN CAJA ABIERTA (no se puede cobrar)”*. |
| | Comprobante | Indica que el número se asigna al registrar y cuál fue el último. |
| | Cliente (F3) | Lista desplegable con búsqueda; por defecto “Consumidor Final”. Botones **Consumidor final** y **+ Nuevo cliente** (alta rápida). |
| Carga | Buscar (F2) | ISBN, título, autor o editorial. Un ISBN leído con lector agrega 1 unidad directamente; un texto despliega hasta 30 sugerencias con precio y stock disponible. |
| | Cantidad y **Agregar** | Rechaza cantidades mayores al stock disponible (stock menos lo ya cargado), con aviso y sonido. |
| Carrito | Grilla `DataGridView` | Columnas: Producto, Precio unitario, Cantidad (editable), Subtotal, botones **−**, **+** y **Quitar**. Teclas `+`, `−` y `Supr`. |
| Cierre | Medio de pago (F4) | Lista de medios activos, con botón para administrarlos (permiso *GestionarMediosPago*). |
| | Dividir pago (F7) | Agrega un segundo medio. Se ingresa el importe del primero y el sistema calcula el resto, cada uno con su recargo o descuento. |
| | Descuento % | Habilitado solo con el permiso *AplicarDescuento*; tope 30 %. |
| | Importes | Subtotal, Descuento, Recargo o descuento por medio de pago, IVA y **TOTAL**, recalculados en cada cambio. |
| | Monto recibido (F6) y Vuelto | Solo en efectivo (con el pago dividido, solo por esa parte); si el monto no alcanza, muestra **Falta** en lugar de Vuelto. |
| Acciones | Registrar venta (F5) | Pide confirmación, registra y ofrece imprimir el ticket. Mientras registra, bloquea la pantalla. |
| | Cancelar (Esc) / Imprimir último ticket (F8) | Cancelar descarta el carrito previa confirmación. |

**b) Wireframe**

```
┌──────────────────────────────────────────────────────────────────────────────┐
│ [MENÚ]  │ VENTAS › NUEVA VENTA                                               │
│         ├────────────────────────────────────────────────────────────────────┤
│         │ Fecha: 18/11/2026 10:42 · Usuario: jperez · Caja #12               │
│         │ Comprobante: nuevo                                               │
│         │ Cliente (F3) [Consumidor Final                ▼] [C. final] [+]    │
│         ├────────────────────────────────────────────────────────────────────┤
│         │ Buscar libro (F2): ISBN, título, autor o editorial                 │
│         │ [______________________________________] Cant. [ 1 ] [Agregar]     │
│         │ ┌ sugerencias ─────────────────────────────────────────────┐       │
│         │ │ Rayuela — Cortázar          $18.500,00   (stock 4)       │       │
│         │ └──────────────────────────────────────────────────────────┘       │
│         │ ┌──────────────────────────────────────────────────────────────┐   │
│         │ │ Producto                  │ Precio  │ Cant.│ Subtotal│−│+│ ✕ │   │
│         │ ├───────────────────────────┼─────────┼──────┼─────────┼─┼─┼───┤   │
│         │ │ Rayuela — Cortázar        │18.500,00│   1  │18.500,00│−│+│ ✕ │   │
│         │ │ Ficciones — Borges        │15.200,00│   2  │30.400,00│−│+│ ✕ │   │
│         │ └──────────────────────────────────────────────────────────────┘   │
│         ├──────────────────────────────────────┬─────────────────────────────┤
│         │ Medio de pago (F4) [Efectivo   ▼][⚙] │ Subtotal         $48.900,00 │
│         │ Descuento %        [  0 ]            │ Descuento             $0,00 │
│         │ Monto recibido (F6)[ 50.000,00 ]     │ Recargo/desc. m.p.    $0,00 │
│         │ [Dividir pago (F7)]                  │ IVA                   $0,00 │
│         │                                      │ TOTAL            $48.900,00 │
│         │                                      │ Vuelto            $1.100,00 │
│         ├──────────────────────────────────────┴─────────────────────────────┤
│         │ [Cancelar (Esc)]  [Imprimir último (F8)]  [ REGISTRAR VENTA (F5) ] │
└──────────────────────────────────────────────────────────────────────────────┘
```

## 6. Gestión de Caja Diaria

La caja se opera desde la sección **Ventas**: el botón **Abrir caja** cambia a **Cerrar caja** cuando hay
una caja abierta, **Movimientos de caja** registra ingresos y egresos de efectivo, e **Historial de cajas** abre la
consulta de cajas cerradas.

**a) Descripción funcional de los controles**

| Pantalla | Control | Comportamiento |
|---|---|---|
| Apertura | Monto inicial en efectivo * | Numérico, mayor o igual a cero. |
| | Abrir caja / Cancelar | Requiere el permiso *AbrirCaja*. Rechaza la apertura si ya hay una caja abierta. |
| Movimientos | Efectivo en caja ahora | De solo lectura: lo que tiene que haber en la caja en ese momento. |
| | Grilla de movimientos | Fecha, tipo, concepto con su detalle, importe y usuario. Los anulados quedan tachados, con el motivo a la vista al pasar el mouse. |
| | Nuevo ingreso / Nuevo egreso | Requieren el permiso *RegistrarMovimientoCaja*. Piden concepto, importe mayor a cero y detalle (opcional en cambio y retiro). Un egreso no puede superar el efectivo de la caja. |
| | Anular | Pide motivo y confirmación. Solo con la caja abierta. No permite anular un ingreso cuyo efectivo ya salió. |
| Cierre | Ventas en la caja | Grilla con cantidad y total por medio de pago (solo ventas no anuladas). |
| | Total vendido / Ingresos y egresos / Reintegros y devoluciones en efectivo / Efectivo esperado | De solo lectura. Reintegros = efectivo devuelto por anular ventas de otras cajas. Efectivo esperado = monto inicial + ventas en efectivo + cobros en efectivo + ingresos − egresos − reintegros − devoluciones en efectivo. Las devoluciones por otros medios y los cobros de cuenta corriente se muestran solo si hubo. |
| | Efectivo contado en caja * | Lo ingresa el cajero; el sistema muestra la diferencia (faltante o sobrante). |
| | Observaciones | Obligatorias si hay diferencia. |
| | Actualizar totales / Cerrar caja / Cancelar | Cerrar requiere el permiso *CerrarCaja* y confirmación. |
| Historial | Filtros | Abiertas desde y hasta, Cajero (abrió o cerró), Buscar, Limpiar filtros. |
| | Indicadores | Cajas cerradas, Total recaudado acumulado, Total de diferencias (neto), Faltantes. |
| | Grilla de cajas y panel de detalle | Al seleccionar una caja, el detalle muestra el desglose por medio de pago, las devoluciones y las observaciones del cierre. *Ver movimientos* muestra sus ingresos y egresos en solo lectura. Paginación con ◀ ▶. |

**b) Wireframes**

```
 APERTURA                                 CIERRE
┌───────────────────────────────┐        ┌──────────────────────────────────────────┐
│ Abrir caja               ✕    │        │ Cerrar caja #12                     ✕    │
├───────────────────────────────┤        ├──────────────────────────────────────────┤
│                               │        │ Ventas en la caja                        │
│ Monto inicial en efectivo *   │        │ ┌──────────────────┬──────┬────────────┐ │
│ ┌───────────────────────────┐ │        │ │ Medio de pago    │ Cant.│ Total      │ │
│ │ $                  0,00   │ │        │ ├──────────────────┼──────┼────────────┤ │
│ └───────────────────────────┘ │        │ │ Efectivo         │  14  │ 210.300,00 │ │
│                               │        │ │ Tarjeta de débito│   6  │  95.180,00 │ │
│  [ Abrir caja ]  [ Cancelar ] │        │ └──────────────────┴──────┴────────────┘ │
└───────────────────────────────┘        │ Total vendido (todos los medios)         │
                                         │                            $305.480,00   │
                                         │ Ingresos / egresos de caja               │
                                         │                    $5.000,00 / -$3.000,00│
                                         │ Reintegros en efectivo           $0,00   │
                                         │ Devoluciones en efectivo         $0,00   │
                                         │ Efectivo esperado en caja  $232.300,00   │
                                         │ Efectivo contado en caja * [__________]  │
                                         │ Diferencia:                      $0,00   │
                                         │ Observaciones (obligatorias si hay       │
                                         │ diferencia) [__________________________] │
                                         │ [Actualizar totales] [Cerrar caja] [Canc]│
                                         └──────────────────────────────────────────┘
 HISTORIAL DE CAJAS
┌──────────────────────────────────────────────────────────────────────────────┐
│ [MENÚ]  │ HISTORIAL DE CAJAS                                                 │
│         ├────────────────────────────────────────────────────────────────────┤
│         │ Abiertas desde [__/__/__] Hasta [__/__/__] Cajero [Todos ▼]        │
│         │ [Buscar] [Limpiar filtros]                       [Volver a ventas] │
│         │ ┌────────────┐┌──────────────────┐┌─────────────────┐┌───────────┐ │
│         │ │Cajas       ││Total recaudado   ││Diferencias      ││Faltantes  │ │
│         │ │cerradas  18││acumulado $4,2 M  ││(neto)   −$1.200 ││   $3.500  │ │
│         │ └────────────┘└──────────────────┘└─────────────────┘└───────────┘ │
│         │ ┌──────────────────────────────────────┐┌────────────────────────┐ │
│         │ │N°│Apertura│Cierre│Cajero│Total│Dif.  ││ Detalle de la caja     │ │
│         │ ├──┼────────┼──────┼──────┼─────┼──────┤│ Efectivo    210.300,00 │ │
│         │ │12│18/11   │18/11 │jperez│305 k│  0,00││ Débito       95.180,00 │ │
│         │ │  │        │      │      │     │      ││ Observaciones del      │ │
│         │ └──────────────────────────────────────┘│ cierre: —              │ │
│         │                     ◀  1 / 3  ▶         └────────────────────────┘ │
└──────────────────────────────────────────────────────────────────────────────┘
```

## 7. Gestionar Clientes / Proveedores

Ambas pantallas comparten la misma estructura de listado (ABM) que Gestionar Libros, y cada una abre su
propio formulario de alta y modificación.

**a) Descripción funcional de los controles**

| Pantalla | Control | Comportamiento |
|---|---|---|
| Gestionar Clientes | Nuevo (F2), Modificar (F3), Dar de baja (F4), Exportar a Excel, Imprimir (Ctrl+P), Volver | Igual que en Libros. El cliente “Consumidor Final” no puede modificarse ni darse de baja. |
| | Buscar (DNI/CUIT, nombre, email o localidad), Estado, Localidad, Limpiar filtros | Filtros de la grilla. |
| | Grilla | Columnas: Tipo doc., Documento, Nombre, Teléfono, Email, Localidad, Límite de crédito, Ventas, Estado. |
| | Cuenta corriente | Requiere el permiso *CobrarCuentaCorriente*. Abre el estado de cuenta del cliente elegido; no está disponible para “Consumidor Final”. |
| Cuenta corriente | Límite, Debe (o “Tiene a favor”), Disponible | De solo lectura. Avisa si debe más que su límite. |
| | Grilla de movimientos | Fecha, comprobante, detalle, Debe, Pagó y Saldo. Los cobros anulados quedan tachados, con el motivo a la vista al pasar el mouse. |
| | Registrar cobro | Pide importe (propone toda la deuda), medio de pago y observación opcional. En efectivo, calcula el vuelto. Requiere una caja abierta y ofrece el recibo. |
| | Ver comprobante / Anular cobro / Cerrar | El comprobante es el ticket, la devolución o el recibo del renglón elegido. Anular pide motivo y confirmación, solo con su caja abierta. |
| Formulario Cliente | Documento *, Nombre y apellido *, Teléfono, Email, Dirección, Localidad, Límite de crédito | Documento de 7 u 8 dígitos (DNI) o CUIT de 11 dígitos con dígito verificador válido, sin repetir. Límite de crédito “0 = sin cuenta corriente”. |
| Gestionar Proveedores | Mismos botones que Clientes | Si el proveedor tiene órdenes de reposición activas, la baja lo advierte: esas órdenes siguen su curso, pero no se pueden crear nuevas. |
| | Buscar (CUIT, razón social, contacto o email), Estado, Condición fiscal, Limpiar filtros | Filtros de la grilla. |
| | Grilla | Columnas: CUIT, Razón social, Contacto, Teléfono, Email, Condición fiscal, Libros, Órdenes activas, Estado. |
| Formulario Proveedor | CUIT *, Razón social *, Condición fiscal, Contacto *, Teléfono *, Email, Dirección, Plazo de entrega, Observaciones | CUIT de 11 dígitos (se aceptan guiones), sin repetir. Condición fiscal: Responsable Inscripto, Monotributo, Exento o Consumidor Final. Plazo de entrega de 1 a 365 días corridos, vacío si no se sabe: con él se propone la fecha prometida al emitir una orden. Debajo se muestra el plazo real y un botón para usarlo. |

**b) Wireframes**

```
 GESTIONAR CLIENTES (Proveedores es análogo)
┌──────────────────────────────────────────────────────────────────────┐
│ [MENÚ]  │ CLIENTES                                                   │
│         ├────────────────────────────────────────────────────────────┤
│         │ [Nuevo (F2)] [Modificar (F3)] [Dar de baja (F4)] [Excel]   │
│         │ Buscar (DNI/CUIT, nombre, email o localidad)               │
│         │ [________________________________] Estado[Activo▼]         │
│         │ Localidad [Todas      ▼]                 [Limpiar filtros] │
│         │ ┌────────────────────────────────────────────────────────┐ │
│         │ │Documento │Nombre        │Teléfono│Email │Localidad│Est.│ │
│         │ ├──────────┼──────────────┼────────┼──────┼─────────┼────┤ │
│         │ │ —        │Consumidor F. │        │      │         │Act.│ │
│         │ │30.123.456│Ana López     │341-555…│ana@… │Rosario  │Act.│ │
│         │ └────────────────────────────────────────────────────────┘ │
│         │ [Imprimir (Ctrl+P)]                              [Volver]  │
└──────────────────────────────────────────────────────────────────────┘

 FORMULARIO CLIENTE                       FORMULARIO PROVEEDOR
┌──────────────────────────────────┐     ┌──────────────────────────────────┐
│ Cliente                     ✕    │     │ Proveedor                   ✕    │
├──────────────────────────────────┤     ├──────────────────────────────────┤
│ ┌─ Datos del cliente ──────────┐ │     │ ┌─ Datos del proveedor ────────┐ │
│ │ Documento *  [___________]   │ │     │ │ CUIT *        [____________] │ │
│ │              7 u 8 dígitos.  │ │     │ │ Razón social *[____________] │ │
│ │ Nombre y apellido *          │ │     │ │ Condición fiscal [_______ ▼] │ │
│ │ [__________________________] │ │     │ │ Contacto *    [____________] │ │
│ │ Teléfono [_______________]   │ │     │ │ Teléfono *    [____________] │ │
│ │ Email    [_______________]   │ │     │ │ Email         [____________] │ │
│ │ Dirección[_______________]   │ │     │ │ Dirección     [____________] │ │
│ │ Localidad[_______________]   │ │     │ │ Plazo de entrega [___] días  │ │
│ │ Límite de crédito [_______]  │ │     │ │ Observaciones [____________] │ │
│ │ 0 = sin cuenta corriente.    │ │     │ └──────────────────────────────┘ │
│ └──────────────────────────────┘ │     │ Los campos con * son             │
│ Los campos con * son obligatorios│     │ obligatorios.                    │
│        [ Guardar ] [ Cancelar ]  │     │        [ Guardar ] [ Cancelar ]  │
└──────────────────────────────────┘     └──────────────────────────────────┘

 CUENTA CORRIENTE                                          REGISTRAR COBRO
┌───────────────────────────────────────────────────┐    ┌──────────────────────────────────┐
│ Cuenta corriente · Ana López                 ✕    │    │ Registrar cobro             ✕    │
├───────────────────────────────────────────────────┤    ├──────────────────────────────────┤
│ Límite         Debe            Disponible         │    │ Ana López debe $25.000,00        │
│ $50.000,00     $25.000,00      $25.000,00         │    │ Importe que paga *  Medio *      │
│ ┌──────┬─────────┬────────┬───────┬──────┬──────┐ │    │ [   25.000,00]      [Efectivo ▼] │
│ │Fecha │Comprob. │Detalle │ Debe  │ Pagó │Saldo │ │    │ Recibido                         │
│ ├──────┼─────────┼────────┼───────┼──────┼──────┤ │    │ [   30.000,00]  Vuelto $5.000,00 │
│ │01/12 │TK-000120│Compra  │ 40.000│      │40.000│ │    │ Observación (opcional)           │
│ │10/12 │RC-000007│Cobro   │       │15.000│25.000│ │    │ [______________________________] │
│ └──────┴─────────┴────────┴───────┴──────┴──────┘ │    │                                  │
│ [Registrar cobro] [Ver comprobante] [Anular cobro]│    │  [Registrar cobro]  [Cancelar]   │
└───────────────────────────────────────────────────┘    └──────────────────────────────────┘
```
