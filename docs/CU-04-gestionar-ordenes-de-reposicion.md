# CU-04 — Gestionar Órdenes de Reposición

Especificación detallada del pedido de libros a un proveedor y de su recepción en **Scriptum** (Sistema de Gestión de Librería).
Redactada a partir del código real: `Vista/FrmGestionarInventario.cs`, `Vista/FrmOrdenReposicion.cs`,
`Vista/FrmRecepcionesOrden.cs`, `Vista/DlgFechaOrden.cs`, `Vista/DlgEnviarCorreo.cs`,
`Vista/DlgSugerirParametros.cs`, `Vista/DlgRevisarPrecios.cs`, `Controladora/PreciosService.cs`, `Vista/PanelAvisos.cs`, `Controladora/AvisosInicioService.cs`, `Controladora/InventarioService.cs`, `Controladora/CalculadoraReposicion.cs`,
`Controladora/OrdenReposicionService.cs`, `Controladora/PedidoPdf.cs`,
`Servicios/ServiciosOrdenReposicion.cs` y `Modelo/EstadosOrden`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-04 |
| **Nombre** | Gestionar Órdenes de Reposición |
| **Prioridad / Criticidad** | Alta: suma stock y actualiza los costos |
| **Actor principal** | Encargado, o quien tenga el permiso de cada operación |
| **Actores secundarios** | Proveedor (recibe el pedido por correo) y servidor de correo. |
| **Disparador** | El actor detecta libros con stock bajo en *Inventario*, o crea una orden desde la pestaña *Órdenes de reposición*. |

**Permisos requeridos:**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarInventario` | Formulario | Habilita la sección *Inventario* del menú. |
| `GenerarOrdenReposicion` | Acción | Crear, editar, generar borradores, emitir, cambiar la fecha prometida, reenviar el pedido y reclamar. |
| `RegistrarRecepcionOrden` | Acción | Registrar las entregas del proveedor. |
| `CancelarOrden` | Acción | Cancelar una orden o cerrarla con faltante. |
| `AnularRecepcionOrden` | Acción | Anular una entrega mal cargada. De entrada sólo lo tiene Administrador. |
| `AjustarStock` | Acción | Sugerir y cambiar el mínimo, el punto de reposición y el óptimo. |
| `ModificarLibro` | Acción | Revisar el precio de venta de los libros cuyo costo cambió. Sin él se recibe igual. |

Las acciones se controlan dos veces: la pantalla oculta lo que no corresponde y el servicio lo vuelve a exigir.

**Descripción / Objetivo:**
Permite pedir libros a un proveedor, registrar lo que llega en una o en varias entregas y sumar ese stock. La orden queda abierta
mientras falte mercadería, y cada entrega conserva su fecha, usuario, remito, cantidades y costos.

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada, con el formulario `FrmGestionarInventario` y el permiso de la operación.
2. Para pedir: el proveedor y los libros están activos.
3. Para emitir por correo: el proveedor tiene un email cargado.

---

## 3. Postcondiciones

### 3.1 De éxito

1. La orden queda en el estado que corresponde (ver sección 8) y con su versión aumentada en 1.
2. Por cada entrega se persiste una **`RecepcionOrden`** con sus renglones, el stock de cada libro sube por lo que llegó y se
   registra un `MovimientoStock` con la referencia de la orden (`OC-000123`).
3. Si se eligió actualizar costos, cambian el último costo del libro y el precio pactado con ese proveedor. Los dos
   quedan en la trazabilidad del libro, con el número de orden.
   Si algún costo cambió, la entrega guarda el costo y el precio de venta anteriores.
4. Si se anula una entrega, queda marcada con fecha, usuario y motivo. Su stock sale con un movimiento *Anulación de recepción*
   y la orden se recalcula con las que siguen vigentes.
5. Por cada correo que sale se persiste un **`EnvioOrden`** con fecha, tipo, usuario, destinatario y nota.

### 3.2 De fallo

1. Si se rechaza por una regla o falla técnicamente, se hace **rollback**: no cambian ni la orden, ni el stock, ni los costos.
2. Si al emitir el correo no sale, la orden vuelve a borrador y se informa el motivo. Si falla un reenvío o un reclamo, la orden no cambia.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | En *Inventario*, marca los libros con stock bajo y pide generar las órdenes. | |
| 2 | | Agrupa los libros por proveedor (el de menor precio pactado), sugiere cantidades y crea un borrador por cada uno. |
| 3 | Abre un borrador, ajusta cantidades y costos y presiona **"Emitir al proveedor"**. | |
| 4 | | Guarda los cambios, propone la fecha de entrega (RN-14) y pregunta si se envía por correo. |
| 5 | Confirma o corrige la fecha prometida y presiona **"Enviar por correo"**. | |
| 6 | | Marca la orden como *Solicitada* con esa fecha, envía el correo con el PDF adjunto y lo guarda en el historial. |
| 7 | Cuando llega la mercadería, presiona **"Registrar recepción"**. | |
| 8 | | Muestra lo pedido, lo recibido y lo pendiente, y propone que llegó todo lo que faltaba, al costo de la última entrega (o al pactado, si es la primera). |
| 9 | Corrige lo que llegó y su costo, escribe el remito y presiona **"Confirmar recepción"**. | |
| 10 | | Avisa si llega de más, si cambió algún costo y si la orden queda abierta, y pide confirmación. |
| 11 | Confirma. | |
| 12 | | En una transacción, bloquea la orden, compara la versión, guarda la entrega y suma el stock. |
| 13 | | No falta nada: la orden queda *Recibida*. Fin del caso de uso. |

---

## 5. Flujos alternativos

**A1 — Entrega parcial** (paso 13)
1. Todavía falta mercadería: la orden queda *Recibida parcialmente* e informa cuántas unidades faltan.
2. Cada nueva entrega repite los pasos 7 a 12, hasta completar la orden.

**A2 — Cerrar con faltante** (después de A1)
1. El proveedor avisa que no va a mandar el resto. El actor presiona "Cerrar con faltante" y escribe el motivo.
2. La orden queda *Recibida*, con el motivo a la vista. No se mueve stock.

**A3 — Orden manual** (paso 1)
1. El actor presiona "Nueva orden", elige el proveedor y agrega los libros. Sigue en el paso 3.

**A4 — Emitir sin correo** (paso 5)
1. El actor presiona "Marcar como solicitada" porque el pedido se hizo por otro medio. La orden queda *Solicitada* y sin envíos registrados.

**A5 — Recibir un borrador** (paso 7)
1. Se pidió sin emitirla. La orden se recibe igual desde *Pendiente*, aunque el actor no pueda editarla.

**A6 — Cancelar** (antes de la primera entrega)
1. El actor presiona "Cancelar orden" y escribe el motivo. La orden queda *Cancelada*.

**A7 — Ver las entregas**
1. El actor presiona "Recepciones" y ve cada entrega con su remito y sus libros. Las anuladas figuran en gris, con el motivo.
2. Desde ahí puede devolver libros de una entrega al proveedor (CU-05).

**A8 — Anular una entrega mal cargada** (desde A7)
1. El actor elige la entrega y presiona "Anular entrega".
2. El sistema muestra cuánto stock sale de cada libro, si se reabre una orden cerrada con faltante y que los costos no se revierten.
3. El actor confirma y escribe el motivo.
4. El sistema descuenta el stock, marca la entrega y recalcula el estado (RN-12). Para corregirla, se carga de nuevo (paso 7).

**A9 — Emitir sin fecha** (paso 5)
1. El actor destilda la fecha porque el proveedor no la informó. La orden queda sin fecha y no figura atrasada.

**A10 — Cambiar la fecha prometida** (orden *Solicitada* o *Recibida parcialmente*)
1. El actor presiona "Cambiar fecha", elige la nueva y escribe el motivo.
2. El sistema la guarda con el motivo y el usuario, y conserva la fecha original.
3. Si la orden no tenía fecha, el botón dice "Cargar fecha", no pide motivo y admite una fecha pasada, desde el día del pedido.

**A11 — Revisar las atrasadas**
1. La pestaña muestra cuántas órdenes están atrasadas. El actor elige el estado "Atrasadas" y las ve desde la más vieja.

**A12 — Reenviar el pedido** (orden *Solicitada* o *Recibida parcialmente*)
1. El actor presiona "Enviar correo" y "Reenviar el pedido" ("Enviar el pedido", si todavía no salió ningún correo).
2. El sistema muestra el destinatario y los libros, y permite agregar una nota.
3. El actor confirma. El sistema envía el correo con el PDF y lo guarda en el historial. La orden no cambia.

**A13 — Reclamar lo pendiente** (la misma situación, con la orden atrasada)
1. El actor presiona "Enviar correo" y "Reclamar lo pendiente". Sigue como A12, sólo con lo que falta y sin PDF (RN-19).

**A14 — Guardar el PDF** (cualquier estado)
1. El actor presiona "Guardar PDF" y elige dónde. Si hay cambios sin guardar, el sistema pide guardarlos antes.
2. El sistema lo crea y ofrece abrirlo.

**A15 — Ver los envíos**
1. El actor presiona "Ver envíos" y ve cada correo que salió, el más nuevo primero.

**A16 — Sugerir los parámetros de stock** (antes del paso 1)
1. El actor presiona "Sugerir parámetros". El sistema compara el mínimo, el punto y el óptimo de cada libro con los que corresponden a sus ventas (RN-23).
2. El actor puede cambiar el período, el margen o la cobertura y recalcular.
3. Marca los libros que quiere cambiar, presiona "Aplicar" y confirma.
4. El sistema los guarda todos juntos y los audita. Los pedidos siguientes usan el óptimo nuevo (RN-01).

**A17 — Elegir el proveedor habitual de un libro** (antes del paso 1)
1. En la ficha del libro, el actor marca "Habitual" en uno de sus proveedores y guarda. Si lo desmarca, se vuelve al más barato (RN-28).

**A18 — Otro proveedor es más barato** (paso 1)
1. El sistema muestra cada libro, el otro proveedor y los dos precios (RN-30). El actor sigue con el habitual o cancela.

**A19 — Entrar desde un aviso del inicio**
1. Al entrar a Inicio, el sistema muestra qué hay pendiente: libros para pedir, órdenes atrasadas, borradores y devoluciones sin respuesta.
2. El actor presiona "Ver" y el sistema abre Inventario en esa pestaña, ya filtrada.

**A20 — Revisar los precios de venta** (después del paso 12, o desde A7)
1. Si la entrega cambió algún costo, el sistema muestra esos libros con el costo anterior y el nuevo, el precio, cómo queda el margen y un precio propuesto (RN-35).
2. El actor puede cambiar el redondeo, corregir un precio o destildar libros. Los aumentos vienen marcados y las bajas no.
3. Presiona "Cambiar precios" y confirma. El sistema los guarda todos juntos y registra cada cambio en la trazabilidad, con el número de orden.
4. Con "Ahora no" no cambia nada. Se vuelve desde A7, con "Revisar precios".

---

## 6. Flujos de excepción

| # | Paso | Condición | Mensaje / respuesta |
|---|---|---|---|
| E1 | 2 | Un borrador no se puede crear. | Informa el proveedor y el motivo. No se crea ninguno. |
| E2 | 2 | Un libro no tiene proveedor asociado. | Lo informa y genera los demás. |
| E3 | 6 | El proveedor no tiene email. | *"El proveedor no tiene un email cargado."* La orden sigue en borrador. |
| E4 | 6 | El correo no sale. | La orden vuelve a borrador y se ofrece marcarla como solicitada igual. |
| E5 | 6 | El correo salió, pero se cortó la conexión con la base. | Avisa que el correo se envió y que no hay que repetir el pedido. |
| E6 | 3–12 | Otro puesto cambió la orden. | *"Otro usuario modificó la orden. Se cargaron los datos actuales."* No se guarda nada. |
| E7 | 9 | No se cargó ninguna unidad. | *"Cargue al menos una unidad recibida. …"* |
| E8 | A2, A6, A8 | El motivo tiene menos de 5 caracteres. | Pide completarlo. |
| E9 | A6 | Ya entró mercadería. | *"La orden está recibida parcialmente y no se puede cancelar."* Corresponde A2. |
| E10 | 12 | Error técnico. | *"No se pudo registrar la recepción. No se modificó el stock."* |
| E11 | A8 | De algún libro ya no hay stock suficiente. | Informa cada libro, lo que hay y lo que hace falta. No se anula nada. |
| E12 | A8 | Otro puesto ya la anuló. | Se rechaza por versión (E6). El stock se descuenta una sola vez. |
| E13 | 5, A10 | Al emitir o reprogramar, la fecha ya pasó. | *"La fecha prometida no puede ser anterior a hoy."* No se emite ni se cambia. |
| E14 | A10 | Al cargar la primera fecha, es anterior al pedido. | *"La fecha prometida no puede ser anterior al pedido."* No se guarda. |
| E15 | 6 | El correo no sale y otro puesto cambió la orden mientras se enviaba. | Lo avisa. La orden no vuelve a borrador y se cargan los datos actuales. |
| E16 | A12, A13 | El correo no sale. | Informa el motivo. No queda en el historial. |
| E17 | A12, A13 | El correo salió, pero no se pudo guardar en el historial. | Avisa que se envió y que no hace falta repetirlo. |
| E18 | A13 | La orden no está atrasada. | La opción aparece deshabilitada; el servicio responde *"La orden no está atrasada."* |
| E19 | A14 | El archivo está abierto en otro programa. | Lo informa y no lo modifica. La orden queda igual. |
| E20 | 6, A12, A13 | El servidor de correo no responde en 30 segundos. | Avisa que el correo pudo haber salido igual y que hay que confirmarlo con el proveedor antes de repetirlo. Sigue como E4 o E16. |
| E21 | A16 | Otro usuario cambió o dio de baja un libro después de abrir la lista. | Ese libro no se toca y se nombra en el aviso. Los demás se guardan. |
| E22 | A8 | De esa entrega ya se devolvieron libros al proveedor (CU-05). | Nombra la devolución. No se anula nada. |
| E23 | A8 | La entrega está en una factura del proveedor (CU-06). | Nombra la factura. No se anula nada. |
| E24 | A20 | Otro usuario cambió el precio o el costo, o dio de baja el libro. | Ese libro no se toca y se nombra en el aviso. Los demás se guardan. |
| E25 | A20 | El precio escrito no supera el costo. | *"El precio tiene que ser mayor que el costo (…)."* |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | `Sugerido = Stock óptimo − Stock actual − Pendiente de otras órdenes activas`, con un mínimo de 1. |
| RN-02 | `Pendiente = Pedido − Recibido`, por libro y nunca menor a cero: lo que sobra de uno no compensa lo que falta de otro. |
| RN-03 | Lo recibido no se guarda en la orden: se calcula siempre sumando sus entregas vigentes. |
| RN-04 | Se puede recibir más de lo pedido. La pantalla lo advierte antes de confirmar. |
| RN-05 | Sólo se edita y se emite una orden en borrador. |
| RN-06 | Una orden con mercadería recibida no se cancela: se cierra con faltante, con motivo. |
| RN-07 | Los borradores automáticos se crean todos o ninguno. |
| RN-08 | Una orden se recibe aunque su proveedor o uno de sus libros se haya dado de baja después de pedirla. |
| RN-09 | El costo que se propone al recibir es el de la última entrega de ese libro en la orden. Si es la primera, el pactado. |
| RN-10 | El usuario de cada operación es el de la sesión, no uno que informe la pantalla. |
| RN-11 | Una entrega anulada no se borra ni se recupera. No cuenta en lo recibido, el monto, lo pendiente, el costo propuesto ni los reportes. |
| RN-12 | Al anular, la orden queda *Solicitada* si no quedan entregas, *Recibida parcialmente* si falta algo, o *Recibida* si no falta nada. El cierre con faltante queda sin efecto. |
| RN-13 | Anular no revierte los costos del libro ni del proveedor, porque pudieron cambiar después. |
| RN-14 | Al emitir se propone *hoy + plazo de entrega del proveedor*, en días corridos (de 1 a 365). Si no tiene plazo cargado se usa el real (RN-33); si tampoco lo hay, no se propone ninguna. |
| RN-15 | Una orden está atrasada si espera mercadería y su fecha prometida ya pasó. El mismo día todavía no lo está. Es un cálculo, no un estado. |
| RN-16 | Cambiar una fecha exige un motivo de 5 caracteres o más. Se conservan la primera fecha y el último motivo. |
| RN-17 | *A tiempo* (reporte de compras por proveedor) = órdenes completas hasta la **primera** fecha prometida ÷ órdenes recibidas que tenían fecha. La cerrada con faltante cuenta como incumplida. Se mide con la fecha en que se **registró** la última entrega: si se anula y se carga otro día, vale ese día. Sin órdenes con fecha se muestra "—". |
| RN-18 | El pedido, en el correo y en el PDF, lista lo pedido y la fecha prometida. Si ya llegó una parte, agrega lo recibido y lo que falta, para que el proveedor no mande todo de nuevo. |
| RN-19 | El reclamo lista sólo lo que falta, con la fecha prometida y los días de atraso. Va sin PDF, porque éste lista el pedido completo. |
| RN-20 | Ni el PDF ni los correos muestran costos. |
| RN-21 | El PDF de un borrador dice "BORRADOR" y el de una cancelada, "CANCELADA". |
| RN-22 | Reenviar y reclamar son siempre manuales. No cambian el estado ni la versión de la orden. |
| RN-23 | Con `venta diaria = (vendidos − devueltos) ÷ días contados`: `mínimo = venta diaria × margen`, `punto = venta diaria × (plazo del proveedor + margen)` y `óptimo = punto + venta diaria × cobertura`, redondeados hacia arriba. De entrada: 90 días de ventas, 7 de margen y 30 de cobertura. |
| RN-24 | No cuentan las ventas de hoy ni las anuladas. Si el libro entró al catálogo dentro del período, se cuentan los días desde entonces. |
| RN-25 | No se sugiere nada, y se dice por qué, si el libro vendió menos de 3 unidades, tiene menos de 30 días en el catálogo, no tiene un proveedor activo o éste no tiene plazo, ni cargado ni real. |
| RN-26 | Si el libro estuvo sin stock en el período, se sugiere igual y se avisa que puede quedar corto. |
| RN-27 | Los parámetros nunca cambian solos: siempre los aplica una persona. |
| RN-28 | El proveedor habitual de un libro es el marcado en su ficha, si está activo. Si no hay, es el activo más barato. Vale para el inventario, las órdenes y los parámetros sugeridos. |
| RN-29 | Cada libro tiene a lo sumo un proveedor marcado. Una entrega o la baja del proveedor no cambian la marca. |
| RN-30 | Se avisa si otro proveedor activo es al menos 5 % más barato que el marcado. Es sólo un aviso: no cambia el pedido. |
| RN-31 | Los avisos del inicio los ve quien puede entrar a Inventario. Cada uno cuenta lo mismo que la lista que abre, y no se muestra si está en cero. |
| RN-32 | *Falta pedir* = libros en el punto de reposición o por debajo a los que, sumando lo ya pedido, les falta para llegar al óptimo. |
| RN-33 | *Plazo real* de un proveedor = mediana de los días corridos entre que se emitió cada orden y su última entrega sin anular, en las últimas 10 recibidas del último año. El mismo día cuenta 1. Incluye las cerradas con faltante y deja afuera las que no tienen fecha de pedido. Con menos de 3 órdenes no hay plazo real. |
| RN-34 | El plazo cargado manda y nunca cambia solo. Si es menor que el real, se avisa al sugerir parámetros. La ficha del proveedor ofrece copiar el real. |
| RN-35 | `Precio propuesto = Precio anterior × Costo nuevo ÷ Costo anterior`, redondeado hacia arriba a 1, 10, 100 o 500 pesos (al abrir, 100). No se propone si no había costo, si el libro ya se vendía sin ganancia, o si el costo bajó y el redondeo no deja un precio menor. |
| RN-36 | Recibir nunca cambia el precio de venta. Un precio se revisa una vez por entrega: si después cambiaron el precio o el costo, el libro se muestra sin propuesta. |

---

## 8. Estados de la orden

| Estado | Editar | Emitir | Recibir | Cancelar | Cerrar con faltante | Anular una entrega | Cambiar la fecha |
|---|:-:|:-:|:-:|:-:|:-:|:-:|:-:|
| Pendiente (borrador) | Sí | Sí | Sí | Sí | — | — | — |
| Solicitada | — | — | Sí | Sí | — | — | Sí |
| Recibida parcialmente | — | — | Sí | — | Sí | Sí | Sí |
| Recibida | — | — | — | — | — | Sí | — |
| Cancelada | — | — | — | — | — | — | — |

Diagramas: `docs/diagrama-estados-orden.puml` y `docs/diagrama-patron-state.puml`.

---

## 9. Requisitos especiales

- **Doble envío:** mientras se guarda, la pantalla queda bloqueada. Si la misma entrega se carga desde dos puestos, entra una sola vez.
- **Concurrencia:** se bloquea primero la orden y después los libros, siempre por número. Dos recepciones no se traban entre sí.
- **Correo:** se envía fuera de la transacción y después de confirmar el cambio, porque un correo enviado no se puede deshacer.

---

## 10. Casos de prueba

Cada uno tiene su prueba automática en `Pruebas` o `Pruebas.Integracion`. Los de pantalla (CP-12, CP-13, CP-17, CP-18, CP-26, CP-27, CP-29, CP-39 y CP-48) se recorrieron con el
programa contra una base de prueba.

| ID | Caso | Datos | Resultado esperado |
|---|---|---|---|
| CP-01 | Operación no permitida por el estado | Cada estado con cada operación | Se rechaza con el motivo y la orden no cambia. |
| CP-02 | Sin permiso | Usuario sin la acción correspondiente | Acceso denegado y sin cambios. |
| CP-03 | Dos ediciones de la misma orden | Dos puestos con la misma versión | Se guarda la primera; la segunda recibe el aviso. |
| CP-04 | Entrega parcial | Pedido 10, llegan 6 | Stock +6, *Recibida parcialmente*, faltan 4. |
| CP-05 | Se completa la orden | Llegan los 4 restantes, a otro costo | Stock +4, *Recibida*, monto con los dos costos. |
| CP-06 | Costo de la segunda entrega | Pactado $100, la última llegó a $120 | Propone $120. |
| CP-07 | La misma entrega desde dos puestos | Dos recepciones simultáneas de 6 | Stock +6, una sola recepción. |
| CP-08 | Falla el correo | El servidor no responde | Vuelve a borrador e informa el motivo. |
| CP-09 | Falla el correo y otro ya canceló | Cancelación durante el envío | Sigue *Cancelada*. |
| CP-10 | Se envía el correo y falla la base | Error al guardar el envío | Avisa que el correo salió. |
| CP-11 | Borradores con un proveedor que falla | Un costo inválido | No se crea ninguno. |
| CP-12 | Recibir de más | Faltan 24, llegan 26 | Lo advierte antes de confirmar. |
| CP-13 | Cerrar con faltante | Faltan 10, con motivo | *Recibida*, motivo a la vista, stock igual. |
| CP-14 | Anular la única entrega | Pedido 10, llegaron 6 | Stock −6, *Solicitada*, faltan 10, la entrega queda en el historial. |
| CP-15 | Anular sin stock suficiente | Llegaron 5 de cada libro, de uno quedan 2 | Lo informa. No cambia ningún stock ni la orden. |
| CP-16 | La misma anulación desde dos puestos | Dos anulaciones simultáneas de 3 | Stock −3 una sola vez. |
| CP-17 | Anular en una orden cerrada con faltante | Una entrega de 6, cerrada | Avisa que se reabre. Queda *Solicitada*, sin motivo de cierre. |
| CP-18 | Fecha propuesta al emitir | Proveedor con plazo de 7 días; otro sin plazo ni entregas | Propone hoy + 7; el otro, sin fecha. |
| CP-19 | Emitir con una fecha pasada | Ayer | Se rechaza y no sale el correo. |
| CP-20 | Reprogramar una atrasada | Prometida hace 3 días, nueva en 4, con motivo | Deja de estar atrasada y conserva la fecha original. |
| CP-21 | Filtro *Atrasadas* | Prometidas ayer, hace 8 días, hoy, mañana y sin fecha | Sólo las dos primeras, la más vieja antes. |
| CP-22 | *A tiempo* en el reporte | Cuatro recibidas: en fecha, tarde, reprogramada y cerrada con faltante | 25 %. |
| CP-23 | Reenviar un pedido | Solicitada, con nota | Sale con PDF, queda en el historial y la versión no cambia. |
| CP-24 | Reclamar una entrega parcial | Pedido 10, llegaron 6, otro libro completo, 3 días de atraso | Reclama 4 del primero, sin PDF. |
| CP-25 | Correo a una orden que no espera nada | Borrador, recibida y cancelada | Se rechaza y no sale. |
| CP-26 | PDF del pedido | Título con "ř", 200 libros, borrador | Se lee bien, no falta ninguno y dice "BORRADOR" en cada página. |
| CP-27 | Guardar el PDF sobre un archivo abierto | Archivo bloqueado | Lo informa y no lo modifica. |
| CP-28 | El servidor de correo no contesta | Se conecta y se calla, antes o después de recibir el mensaje | Corta al límite y avisa que pudo haber salido. |
| CP-29 | Sugerir parámetros | 45 vendidos en 90 días, plazo de 7 | Mínimo 4, punto 7, óptimo 22. Nada cambia hasta aplicar. |
| CP-30 | Ventas que no cuentan | Una anulada, una de hoy, una de hace 91 días y una devolución | Sólo suma lo vendido en el período, menos lo devuelto. |
| CP-31 | Libro nuevo | Entró hace 45 días; otro, hace 29 | Se calcula con 45 días; el otro no tiene sugerencia. |
| CP-32 | Aplicar cuando otro cambió un libro | Cuatro libros, uno cambiado y uno dado de baja | Se guardan y auditan dos; los otros dos se nombran. |
| CP-33 | Proveedor marcado que no es el más barato | Uno a $ 100, marcado, y otro a $ 90 | Se pide al marcado y se usa su plazo. |
| CP-34 | El marcado se da de baja y se reactiva | Los mismos dos proveedores | Se usa el más barato; al reactivarlo, vuelve el marcado. |
| CP-35 | Aviso de precio | Marcado a $ 100; otro a $ 95 y a $ 95,01 | Avisa con $ 95; con $ 95,01, no. |
| CP-36 | Aviso de libros para pedir | Punto 5, óptimo 10, stock 5 y 6; con stock 0, pedidos 9 y 10 | Avisa con stock 5 y con 9 pedidos; con stock 6 o 10 pedidos, no. |
| CP-37 | Aviso de atrasadas | Prometidas hoy, hace 2 días y hace 9 | "2 órdenes atrasadas, la más vieja desde hace 9 días". |
| CP-38 | Avisos sin acceso a Inventario | Usuario sin el formulario | No recibe ninguno. |
| CP-39 | "Ver" de cada aviso | Uno de cada tipo | Abre la pestaña y el filtro que corresponden, con la misma cantidad. |
| CP-40 | Plazo real | Órdenes que tardaron 9, 15 y 12 días; con sólo dos | 12 días, entre 9 y 15; con dos, todavía no se sabe. |
| CP-41 | Órdenes que no cuentan para el plazo real | Una abierta, una sin fecha de pedido y una de hace más de un año | No se cuentan. |
| CP-42 | Plazo real de una cerrada con faltante | Entregas a los 2 y 7 días, otra anulada a los 15, cierre a los 20 | 7 días. |
| CP-43 | Sugerir parámetros con el plazo real | Tarda 7 días: sin plazo cargado; con 1 cargado | Usa 7 y lo dice; usa 1 y avisa que tarda 7. |
| CP-44 | Precio propuesto | Costo $ 9.000 → $ 15.500, precio $ 15.000 | $ 25.900 redondeando a 100; $ 25.834, a 1. |
| CP-45 | Costo que baja apenas | $ 10.000 → $ 9.999, precio $ 16.050 | No propone: redondear a 100 lo subiría. |
| CP-46 | Revisar dos veces la misma entrega | Precio ya cambiado de $ 200 a $ 240 | No propone ni cambia otra vez. |
| CP-47 | Ficha abierta antes de cambiar el precio | Se guarda la ficha con el precio viejo | Se rechaza y queda el precio nuevo. |
| CP-48 | Recibir con costos distintos y revisar los precios | Tres aumentos, una baja y un costo igual | Muestra cuatro libros, con tres marcados; el que igualó el costo no aparece. |
| CP-49 | Trazabilidad de lo que cambia una entrega | Costo y proveedor de $ 100 a $ 120; proveedor que no figuraba en el libro | Registra los dos valores juntos, con la orden; registra que se agregó. |
