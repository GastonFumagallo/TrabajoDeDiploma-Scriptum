# CU-05 — Devolver al Proveedor

Especificación detallada de la devolución de libros a un proveedor en **Scriptum** (Sistema de Gestión de Librería).
Redactada a partir del código real: `Vista/PanelDevolucionesProveedor.cs`, `Vista/FrmNuevaDevolucionProveedor.cs`,
`Vista/DlgRespuestaDevolucion.cs`, `Vista/FrmRecepcionesOrden.cs`, `Controladora/DevolucionProveedorService.cs`,
`Controladora/DevolucionProveedorPdf.cs` y `Modelo/DevolucionProveedor.cs`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-05 |
| **Nombre** | Devolver al Proveedor |
| **Prioridad / Criticidad** | Media: descuenta stock |
| **Actor principal** | Encargado, o quien tenga el permiso |
| **Actor secundario** | Proveedor (recibe los libros con su comprobante y responde) |
| **Disparador** | Llegaron libros fallados o equivocados, o hay libros sin vender que el proveedor acepta de vuelta. |

**Permisos requeridos:**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarInventario` | Formulario | Habilita la sección *Inventario*. Alcanza para ver las devoluciones y guardar el PDF. |
| `DevolverProveedor` | Acción | Registrar una devolución, cargar la respuesta y anularla. De entrada lo tienen los grupos que registran entregas. |

La pantalla oculta lo que no corresponde y el servicio lo vuelve a exigir.

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada y el permiso.
2. Los libros llegaron en una entrega registrada (CU-04) que no está anulada, y quedan en stock.

## 3. Postcondiciones

**De éxito:** se persiste una **`DevolucionProveedor`** con sus renglones. El stock baja y queda un `MovimientoStock` *Devolución a proveedor*
con la referencia `DP-000001`. Si después los libros vuelven, queda otro de *Reingreso*.

**De fallo:** se hace **rollback**: no cambian ni la devolución ni el stock.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | En *Inventario → Devoluciones a proveedores*, presiona **"Nueva devolución"** y elige el proveedor. | |
| 2 | | Muestra cada libro que entregó: la entrega, lo recibido, lo ya devuelto, el stock y el costo. |
| 3 | Escribe cuántos devuelve de cada uno, elige el motivo y presiona **"Registrar devolución"**. | |
| 4 | | Pide confirmación. |
| 5 | Confirma. | |
| 6 | | Descuenta el stock, deja la devolución *Pendiente* y ofrece guardar el comprobante en PDF. |
| 7 | Cuando el proveedor responde, elige la devolución y presiona **"Cargar respuesta"**. | |
| 8 | | Pregunta si la repuso, la acreditó o la rechazó. |
| 9 | Elige **"La repuso"** y guarda. | |
| 10 | | Suma los libros al stock y la deja *Repuesta*. Fin del caso de uso. |

## 5. Flujos alternativos

**A1 — Empezar desde la entrega** (paso 1)
1. En una orden, el actor presiona "Recepciones", elige la entrega y presiona "Devolver al proveedor". Sigue en el paso 2, sólo con esa entrega.

**A2 — La acreditó** (paso 9)
1. El actor carga el número de la nota de crédito y el importe (se propone el total a costo). Queda *Acreditada* y el stock no cambia. La nota queda disponible para descontarla al pagar (CU-07).

**A3 — La rechazó** (paso 9)
1. El actor escribe el motivo y marca si los libros vuelven al stock. Queda *Rechazada*.

**A4 — Anular una devolución mal cargada** (mientras está *Pendiente*)
1. El actor presiona "Anular devolución" y escribe el motivo. Los libros vuelven al stock y queda *Anulada*.

## 6. Flujos de excepción

| # | Paso | Condición | Respuesta |
|---|---|---|---|
| E1 | 3 | La cantidad supera lo que se puede devolver. | *"Ingrese una cantidad de 0 a 8."* No deja salir de la celda. |
| E2 | 6 | Mientras tanto se vendió, se devolvió o se anuló la entrega. | Informa el motivo, no guarda nada y vuelve a leer los números. |
| E3 | 10, A2–A4 | Otro puesto ya cargó la respuesta o la anuló. | Lo informa. El stock se mueve una sola vez. |
| E4 | 6 | El archivo del PDF está abierto en otro programa. | Lo informa. La devolución queda registrada y el PDF se puede guardar después. |
| E5 | A1 | De esa entrega no queda nada para devolver. | Lo informa y cierra la ventana. |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | Se devuelve por entrega y al costo de esa entrega. |
| RN-02 | `Máximo = lo menor entre (Recibido − Ya devuelto) y Stock`. Lo que volvió al stock no cuenta como ya devuelto. |
| RN-03 | El motivo es *Fallado*, *Equivocado* o *Sin vender*. |
| RN-04 | Una devolución se responde o se anula una sola vez. |
| RN-05 | La orden de origen no cambia, y lo que está por reponerse no cuenta como "En pedido": el proveedor todavía puede rechazarlo. |
| RN-06 | Una entrega con devoluciones que no estén anuladas no se puede anular. |
| RN-07 | *Compras por proveedor* muestra las unidades y el monto devueltos, sin contar lo anulado. |

**Fuera de alcance:** stock sin una entrega registrada (se saca con un ajuste), respuestas distintas para libros de una misma devolución y
el envío por correo.

---

## 8. Casos de prueba

Los automáticos están en `Pruebas.Integracion/DevolucionesProveedorTests.cs`. CP-10 se recorrió con el programa contra una base de prueba.

| ID | Caso | Resultado esperado |
|---|---|---|
| CP-01 | Registrar una devolución | Baja el stock y queda *Pendiente*. |
| CP-02 | Devolver más de lo entregado, o más que el stock | Se rechaza y nada cambia. |
| CP-03 | Reponer | El stock vuelve y se puede devolver otra vez. |
| CP-04 | Acreditar | Guarda la nota y el importe. El stock no cambia. |
| CP-05 | Rechazar, con y sin vuelta al stock | El stock vuelve sólo en el primer caso. |
| CP-06 | Anular, y responder una ya terminada | Anular devuelve el stock; lo segundo se rechaza. |
| CP-07 | Anular una entrega con devoluciones | Se rechaza y nombra la devolución. |
| CP-08 | Dos puestos devuelven o responden a la vez | Vale una sola. |
| CP-09 | Sin permiso | Acceso denegado y sin cambios. |
| CP-10 | Cantidad de más en la pantalla | Muestra el máximo y no deja seguir. |
