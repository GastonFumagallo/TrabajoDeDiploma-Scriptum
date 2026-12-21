# Devoluciones parciales de ventas — Diseño

Aprobado el 21/12/2026, con un plazo de 30 días. Base: `master` en `6e2962d`.

## Para qué

Hoy una venta sólo se puede anular entera. Si el cliente devuelve un libro de tres, no hay forma de registrarlo.
Hace falta reintegrarle lo que pagó por ese libro, reponer el stock y que la caja cierre bien.

**No puede pasar:**
- Que varias devoluciones sumen más de lo cobrado.
- Que cambie una venta registrada, el arqueo de una caja cerrada o un período ya informado.
- Que salga más efectivo del que hay en la caja.

## Enfoques

| Enfoque | A favor | En contra |
|---|---|---|
| **A. Comprobante de devolución propio (elegido)** | La venta no se toca. Cada devolución guarda fecha, usuario, motivo y caja | Tres tablas nuevas y hay que ajustar los reportes |
| B. Venta en negativo | Los totales se restan solos | Cuenta como venta: distorsiona cantidades, ticket promedio y ranking |
| C. Columna "devueltos" en el detalle, más un egreso de caja | Mínimo | No distingue varias devoluciones, y las de tarjeta no quedan registradas |

## Reglas

### 1. Cuánto se reintegra

La parte proporcional de lo cobrado, con el descuento manual y el ajuste del medio de pago incluidos:

```
objetivo  = redondear(Total de la venta × valor de lista devuelto acumulado / Subtotal de la venta)
reintegro = máximo(0, objetivo − lo ya reintegrado)
```

- El valor de lista es precio unitario del detalle × cantidad. Los acumulados cuentan sólo devoluciones vigentes.
- Redondeo a 2 decimales, alejándose de cero, como en la venta.
- Se calcula línea por línea, en el orden de los detalles: así cada línea guarda su importe y todas suman el total.
- Devolver todo da el total exacto. Con Subtotal 0 el reintegro es 0.
- El IVA contenido usa la misma cuenta sobre `VEN_IVA`.

| Caso | Resultado |
|---|---|
| 2 Rayuela de $ 18.000 y 1 Ficciones de $ 12.000, 10 % de descuento, total $ 43.200. Vuelve una Rayuela | $ 16.200 |
| 3 libros iguales cobrados $ 10.000, de a uno | 3.333,33 + 3.333,34 + 3.333,33 |

### 2. Varias devoluciones

Se admiten hasta la cantidad vendida de cada detalle, descontando lo ya devuelto en devoluciones vigentes.

### 3. Anulación total y anulación de una devolución

- Anular corrige una venta mal hecha. Devolver registra que el cliente trajo libros.
- Una venta con devoluciones vigentes no se anula: *"La venta tiene devoluciones. Devolvé lo que queda en lugar de
  anularla."*
- Devolver todo deja la venta como "Devuelta", no como "Anulada".
- Una devolución se anula con motivo (5 a 250 caracteres), sólo si su caja sigue abierta y si hay stock para volver a
  descontar los libros repuestos. No se borra y deja de contar en todos los cálculos. El dinero vuelve a la caja.

### 4. Dinero y caja

- Se devuelve por el mismo medio con el que se cobró, aunque ese medio esté inactivo.
- Toda devolución exige una caja abierta, sea cual sea el medio, y queda asociada a ella. Tiene que ser la que muestra
  la pantalla: si otro puesto la cerró y abrió otra, se rechaza.
- El efectivo no puede superar lo que hay en la caja. En los otros medios, el sistema registra la devolución y el
  reintegro se hace por fuera.
- `esperado = inicial + ventas en efectivo + ingresos − egresos − reintegros − devoluciones en efectivo`.
- El total vendido de la caja no cambia, aunque la venta sea del mismo turno.
- Las cajas cerradas no cambian: el total nuevo queda en null, que se lee como 0.

### 5. Stock

- En cada línea se indica cuántos se devuelven y, de ésos, cuántos están dañados.
- Los sanos vuelven al stock con un movimiento `DEVOLUCION`. Anular la devolución genera `ANULACION_DEVOLUCION`.
- Los dañados no entran al stock: quedan en el detalle de la devolución y su costo sigue contando como pérdida.
- Un libro dado de baja también repone su stock, igual que en la anulación.

### 6. Cambio de libro

Es una devolución más una venta nueva a los precios de hoy. Al terminar, se ofrece abrir la venta con el mismo cliente
(sólo con el permiso `RealizarVenta`). En efectivo, el cliente entrega o recibe la diferencia. Con tarjeta hay que
reintegrar y volver a cobrar.

### 7. Plazo, motivo y permiso

- `Ventas:DiasDevolucion`, 30 por defecto. Se cuentan días de calendario: vendida el 1, el 31 todavía se acepta. Con 0,
  sólo se acepta el mismo día.
- El motivo es obligatorio, de 5 a 250 caracteres.
- El permiso `RegistrarDevolucion` se exige en la pantalla y en el servicio, para registrar y para anular. El usuario
  sale de la sesión.
- Lo reciben Administrador y todo grupo que ya tenga `AnularVenta`. En `Libreria` son Administrador y Vendedores.
- **Límite conocido:** la anulación sigue sin plazo. Quien la tenga habilitada puede anular entera una venta vieja.

### 8. Historial, comprobantes y reportes

La devolución resta en **su propia fecha**, no en la de la venta.

- **Listado:** columna "Devuelto" y estados "Devolución parcial" y "Devuelta". El filtro de estado suma "Con
  devoluciones"; "Completadas" sigue incluyendo todas las no anuladas.
- **Métricas del listado:** recaudado = vendido − devuelto. Lo devuelto sale de las devoluciones hechas en el período,
  sobre ventas que cumplen los demás filtros.
- **Ticket promedio:** vendido ÷ cantidad de ventas, sin restar devoluciones, en el listado y en los reportes.
- **Reportes:** vendido, devuelto y neto por período y por medio de pago. El costo descuenta sólo los libros sanos.
  El ranking de productos resta unidades y valor de lista; el de clientes, lo reintegrado.
- Un período con más devoluciones que ventas puede dar negativo.
- "Stock sin movimiento" no cambia: una venta devuelta cuenta como movimiento.
- **Exportación:** columna "Devuelto" y totales de vendido, devuelto y recaudado.
- **Comprobante propio**, `DV-000007`, que menciona la venta. El ticket original suma al pie las devoluciones vigentes.

### 9. Operaciones a la vez

Orden de bloqueo: caja, venta, libros (por Id). La anulación de ventas pasa a bloquear la fila de la venta **antes** de
evaluarla: sin caja abierta no hay otro bloqueo que la separe de una devolución.

| Coinciden | Resultado |
|---|---|
| Dos devoluciones | La segunda ve lo que dejó la primera. Si cambió el importe de la pantalla, se rechaza |
| Devolución y anulación | Gana una sola |
| Devolución y cierre | Entra en el arqueo o se rechaza |
| Devolución y egreso por el mismo efectivo | Gana uno; la caja nunca queda en negativo |

### 10. Pagos combinados, después

El reintegro se guarda aparte y apunta al pago original. Hoy hay uno por devolución; después podrá haber varios, con
tope en lo cobrado por cada pago. Quedará por definir cómo se reparte.

## Pantallas

```
┌ Devolución de TK-000123 ────────────────────────────────────┐
│ Cliente: Ana Pérez    Venta: 18/12/2026    Efectivo         │
│                                                             │
│ Libro        Precio     Vendidos  Ya dev.  Devolver  Dañados│
│ Rayuela      $ 18.000      2         0       [1]       [0]  │
│ Ficciones    $ 12.000      1         0       [0]       [0]  │
│                                          [Devolver todo]    │
│ Motivo [ Ya lo tenía                                     ]  │
│                                                             │
│ Precio de lista                               $ 18.000,00   │
│ Descuentos y recargos de la venta            -$  1.800,00   │
│ A DEVOLVER                                    $ 16.200,00   │
│ En efectivo, de la caja #12                                 │
│                          [Registrar devolución] [Cancelar]  │
└─────────────────────────────────────────────────────────────┘
```

- **Ventas:** botón "Devolver libros", visible con el permiso y habilitado si la venta no está anulada ni devuelta
  entera. "Anular venta" se deshabilita si tiene devoluciones vigentes.
- **Detalle de la venta:** columna "Devueltos" y lista de devoluciones, con reimprimir y anular. Las anuladas, tachadas.
- **Cierre e historial de cajas:** línea "Devoluciones en efectivo". Las de otros medios, aparte y a título informativo.

## Datos

Una migración, `DevolucionesParciales`. No modifica ventas ni cajas anteriores.

| Tabla | Columnas |
|---|---|
| `Devoluciones` | `DEV_ID`, `VEN_ID`, `CAJ_ID`, `DEV_Fecha`, `DEV_Usuario`, `DEV_Motivo`, `DEV_Subtotal`, `DEV_Total`, `DEV_IVA`, `DEV_Anulada`, `DEV_FechaAnulacion`, `DEV_MotivoAnulacion`, `DEV_UsuarioAnulacion` |
| `DetallesDevolucion` | `DDV_ID`, `DEV_ID`, `DV_ID`, `DDV_Cantidad`, `DDV_Danados`, `DDV_Importe` |
| `ReintegrosDevolucion` | `RDV_ID`, `DEV_ID`, `PAG_ID`, `RDV_Monto` |
| `Cajas` | `CAJ_DevolucionesEfectivo`, nula |

Los detalles y reintegros se borran con su devolución; las demás claves no arrastran nada. La base exige cantidades
mayores a 0, dañados entre 0 y la cantidad, y reintegros mayores a 0.

Todos los puestos se actualizan junto con la base: una versión vieja no restaría las devoluciones del arqueo. Aplicarla
en `Libreria` requiere resguardo y visto bueno del usuario.

## Queda afuera

Pagos combinados, devolver por otro medio, vales o saldo a favor, devoluciones sin comprobante de venta, reclamos al
proveedor por dañados, nota de crédito fiscal y cambio en un solo paso.

## Decisiones tomadas al escribirlo

Son detalles que no estaban en lo conversado:

- La devolución exige que la caja sea la misma que muestra la pantalla, como los movimientos de caja.
- Con el plazo en 0 se aceptan devoluciones del mismo día, no se desactivan.
- El permiso para anular una devolución es el mismo que para registrarla.
- El ranking de productos resta a precio de lista, porque así suma las ventas hoy.
