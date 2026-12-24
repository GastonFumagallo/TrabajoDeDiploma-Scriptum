# CU-06 — Registrar Factura de Proveedor

Especificación detallada de la carga de facturas de proveedores en **Scriptum** (Sistema de Gestión de Librería).
Redactada a partir del código real: `Vista/PanelFacturasProveedor.cs`, `Vista/FrmNuevaFacturaProveedor.cs`,
`Controladora/FacturaProveedorService.cs` y `Modelo/FacturaProveedor.cs`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-06 |
| **Nombre** | Registrar Factura de Proveedor |
| **Prioridad / Criticidad** | Media: controla lo que cobra el proveedor. No mueve stock, costos ni caja |
| **Actor principal** | Encargado, o quien tenga el permiso |
| **Disparador** | Llegó la factura de una o varias entregas. |

**Permisos requeridos:**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarInventario` | Formulario | Habilita la sección *Inventario*. Alcanza para ver las facturas. |
| `RegistrarFacturaProveedor` | Acción | Registrar y anular facturas. De entrada lo tienen los grupos que registran entregas. |

La pantalla oculta lo que no corresponde y el servicio lo vuelve a exigir.

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada y el permiso.
2. Las entregas que cubre la factura están registradas (CU-04), sin anular y sin facturar.

## 3. Postcondiciones

**De éxito:** se persiste una **`FacturaProveedor`** con las entregas que cubre, que dejan de figurar como sin facturar.

**De fallo:** se hace **rollback**: no se guarda nada.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | En *Inventario → Facturas*, presiona **"Nueva factura"** y elige el proveedor. | |
| 2 | | Muestra sus entregas sin facturar: orden, fecha, remito, unidades y lo recibido a costo real. |
| 3 | Tilda las entregas y copia de la factura el número, la fecha, el vencimiento si figura, el total y los otros importes. | |
| 4 | | Muestra lo recibido y si coincide. |
| 5 | Presiona **"Registrar factura"**. | |
| 6 | | Guarda la factura y la muestra en la lista. Fin del caso de uso. |

## 5. Flujos alternativos

**A1 — No coincide con lo recibido** (paso 5)
1. El sistema informa cuánto hay de más o de menos y pide confirmar.
2. El actor confirma. La factura se guarda y figura en rojo, *Con diferencia*. Si no confirma, sigue en el paso 3.

**A2 — Anular una factura mal cargada**
1. El actor la elige, presiona "Anular factura" y escribe el motivo. Queda *Anulada* en el historial, y sus entregas y su número se pueden volver a usar.

**A3 — Ver qué cubre una factura**
1. El actor la elige y abajo ve sus entregas, quién la registró y las observaciones. Puede filtrar por estado y por proveedor.

## 6. Flujos de excepción

| # | Paso | Condición | Respuesta |
|---|---|---|---|
| E1 | 6 | El número no tiene letra, punto de venta y número. | No se habilita "Registrar factura" y muestra un ejemplo. |
| E2 | 6 | Ese número ya está cargado para el proveedor. | Lo informa. No se guarda nada. |
| E3 | 6 | El vencimiento es anterior a la fecha, falta el total o los otros importes lo superan. | Informa el motivo. No se guarda nada. |
| E4 | 6 | Otro puesto facturó o anuló una de las entregas. | Lo informa y vuelve a leer las entregas, sin perder lo escrito. |
| E5 | A2 | Otro puesto ya la anuló. | Lo informa. |
| E6 | A2 | La cubre un pago (CU-07). | Nombra el pago. Antes hay que anularlo. |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | Una factura cubre entregas completas de un solo proveedor, y cada entrega está en una sola factura sin anular. |
| RN-02 | `Diferencia = Total − Otros importes − Recibido`, con lo recibido al costo real de cada entrega. |
| RN-03 | "Otros importes" es lo que no son libros: flete, percepciones o, en negativo, un descuento. |
| RN-04 | El número se guarda como `A 0003-00001245` y no se repite en el proveedor, salvo que la anterior esté anulada. |
| RN-05 | La fecha no puede ser futura. El vencimiento es opcional. |
| RN-06 | Una factura no se edita ni se borra: se anula con motivo. |
| RN-07 | Una entrega facturada no se puede anular sin anular antes la factura. |
| RN-08 | Lo devuelto al proveedor no cambia la comparación: el proveedor lo descuenta con una nota de crédito (CU-05). |
| RN-09 | Las entregas anteriores a esta función se pueden facturar, pero no se cuentan entre las que faltan. |

**Fuera de alcance:** los pagos y el saldo de cada proveedor (CU-07), facturar parte de una entrega, adjuntar el archivo y desglosar el IVA.

---

## 8. Casos de prueba

Los automáticos están en `Pruebas/FacturaProveedorTests.cs` y `Pruebas.Integracion/FacturasProveedorTests.cs`. CP-10 se recorrió con el
programa contra una base de prueba.

| ID | Caso | Resultado esperado |
|---|---|---|
| CP-01 | Registrar una factura por dos entregas, con flete | Coincide y las dos dejan de estar sin facturar. Stock, costos y orden no cambian. |
| CP-02 | Total distinto de lo recibido | Sólo se guarda si se confirmó esa misma diferencia. |
| CP-03 | Entrega ya facturada, anulada o de otro proveedor | Se rechaza y nada cambia. |
| CP-04 | Número repetido, escrito de otra forma | Se rechaza. En otro proveedor se acepta. |
| CP-05 | Datos incompletos o imposibles | Se rechaza con el motivo. |
| CP-06 | Anular y volver a cargar | La anulada queda en el historial y la nueva se guarda. |
| CP-07 | Anular una entrega facturada | Se rechaza y nombra la factura. |
| CP-08 | Dos puestos facturan lo mismo, o el mismo número, a la vez | Vale una sola. |
| CP-09 | Sin permiso | Acceso denegado y sin cambios. |
| CP-10 | Cargar en la pantalla una factura con diferencia, confirmarla y anularla | La lista, el detalle y la cantidad sin facturar se actualizan. |
