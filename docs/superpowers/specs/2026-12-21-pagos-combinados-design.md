# Pagos combinados: diseño

**Estado:** aprobado el 21/12/2026.

## Para qué

Que un cliente pueda pagar una misma venta con dos medios, por ejemplo una parte en efectivo y el resto con tarjeta. Hoy el
cajero tiene que elegir uno solo o partir la venta en dos.

**Objetivos**

- Cobrar con dos medios sin complicar la venta común, que sigue igual que hoy.
- Que la caja, las devoluciones, el ticket y los reportes sepan cuánto se cobró con cada uno.

**No incluye:** más de dos medios, dos tarjetas del mismo medio, señas o pagos en distintos momentos, cuenta corriente, ni
cambiar los pagos de una venta ya registrada.

**Sería un fracaso si** cobrar con un solo medio lleva más pasos que ahora, o si la caja no cierra por un centavo.

## Enfoques

**Pantalla**

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (elegido)** | Botón "Dividir pago" que agrega un segundo medio en la misma pantalla | La venta común no cambia; todo queda a la vista | Hasta dos medios |
| B | Ventana aparte con una lista de pagos | Sin límite de medios | Más pasos y otra pantalla para un caso poco frecuente |

**Datos**

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (elegido)** | `Venta.MP_ID` queda vacío si la venta es combinada; el detalle está en `PagosVenta` | No pierde datos y no miente: no hay un único medio | Migración chica |
| B | Guardar en la venta un medio "principal" | Sin migración | Todo lo que lea ese dato mostraría un solo medio |
| C | Quitar `Venta.MP_ID` | Un único lugar para el dato | Borra una columna y cambia más código y diagramas |

## Reglas

### 1. Recargos y descuentos: a cada parte, el suyo

Decisión del usuario. El descuento manual se aplica primero, sobre toda la venta. Lo que queda es la **base** a cubrir.

```
Base         = Subtotal − Descuento manual
Cubre 1      = redondear(Importe 1 / (1 + ajuste 1))
Cubre 2      = Base − Cubre 1
Importe 2    = redondear(Cubre 2 × (1 + ajuste 2))
Total        = Importe 1 + Importe 2
```

El cajero carga el **importe que cobra** con el primer medio; el segundo es siempre el resto. Ejemplo con una base de $60.000:

| Primer medio | Cubre | Resto | Total |
|---|---|---|---|
| Efectivo $20.000 | $20.000 | Crédito (+10 %): $44.000 | **$64.000** |
| Débito (−5 %) $19.000 | $20.000 | Efectivo: $40.000 | **$59.000** |

El importe cargado se guarda tal cual y el redondeo queda en lo que cubre, así lo cobrado siempre suma el total exacto.
`CalculadoraVenta` sigue siendo la única fórmula, para la pantalla y para el registro. Con un solo medio da lo mismo que hoy.

### 2. Validaciones

- Los dos medios son distintos y están activos.
- El primero cubre más de $0 y menos que la base; si no, es un pago con un solo medio.
- El vuelto existe sólo sobre la parte en efectivo: lo recibido tiene que alcanzar para esa parte.
- Si cambian los precios o los ajustes antes de registrar, se rechaza como hoy, porque el total ya no coincide.

### 3. Caja y anulación

El arqueo ya suma pago por pago: cada medio recibe lo suyo y la venta cuenta una sola vez en la cantidad de ventas. Al anular
una venta de otra caja, de la abierta sale sólo la parte en efectivo; lo otro se devuelve por fuera del sistema y se avisa.

### 4. Devoluciones

El total a devolver se calcula igual que hoy. Se reparte en proporción a lo cobrado con cada medio. En el primer ejemplo,
devolver la mitad da $32.000: $10.000 en efectivo y $22.000 a la tarjeta.

- Se redondea el acumulado, como ya hace `CalculadoraDevolucion`. Ningún medio devuelve más de lo que cobró, y al devolver
  todo cada uno queda en cero.
- El control de efectivo disponible mira sólo la parte en efectivo.
- Se guarda un `ReintegroDevolucion` por medio, si es mayor a cero. Las tablas no cambian.
- La pantalla, el mensaje final y el comprobante muestran cuánto se devuelve por cada medio.

### 5. Ventas y reportes

- La columna muestra "Efectivo + Tarjeta de crédito", en el orden en que se cargaron.
- Al filtrar por un medio aparecen todas las ventas que lo usaron, también las combinadas. Los totales de arriba suman sólo
  lo cobrado y devuelto **con ese medio**, para que coincidan con la caja.
- En "Ventas por medio de pago", cada medio suma lo suyo. Una venta combinada cuenta en los dos, pero una sola vez en el
  total de ventas.
- Con filtro por medio, en ventas por período y mejores clientes los importes son sólo los de ese medio, y el costo se
  toma en la misma proporción. Las unidades y el ranking de productos cuentan la venta entera: un libro no se divide.

## Datos

- `Venta.MP_ID` y `VEN_MetodoPago` pasan a opcionales; vacíos si la venta es combinada.
- `PagoVenta.PAG_Ajuste` nuevo: el recargo o descuento de ese pago. Las ventas existentes toman `VEN_AjusteMedioPago`.
- `SolicitudVenta` recibe la lista de pagos en lugar de un único medio.

La migración no borra nada. Si hay ventas combinadas, volver atrás se rechaza en lugar de perder el dato.

## Pantalla de venta

```
 Un solo medio (como hoy)                  Dividido
┌───────────────────────────────────┐    ┌───────────────────────────────────┐
│ Medio (F4)  [Efectivo       ▼][⚙] │    │ Medio (F4)  [Efectivo       ▼][⚙] │
│ [+ Dividir pago (F7)]             │    │ Importe     [   20.000,00 ]       │
│ Recibido (F6) [  60.000,00 ]      │    │ Resto con   [Tarjeta créd.  ▼]    │
│                                   │    │   $ 44.000,00 (incluye +10 %)     │
│                                   │    │ [Quitar división (F7)]            │
│ TOTAL                 $ 60.000,00 │    │ Recibido (F6) [  20.000,00 ]      │
└───────────────────────────────────┘    │ TOTAL                 $ 64.000,00 │
                                         └───────────────────────────────────┘
```

"Recibido" se muestra sólo si una de las partes es en efectivo. La confirmación y el ticket listan cada medio con su importe.
Después de registrar o cancelar, la pantalla vuelve a un solo medio.

## Casos a cuidar

| Caso | Qué pasa |
|---|---|
| Se agregan o quitan libros con el pago dividido | Se mantiene el primer importe y se recalcula el resto |
| El primer importe ya cubre todo | Lo avisa y no deja registrar hasta corregirlo o quitar la división |
| Hay un solo medio activo | "Dividir pago" queda deshabilitado |
| Un medio se desactiva después de la venta | Se puede devolver igual |
| Devoluciones sucesivas, con una anulada en el medio | Cada medio respeta su tope |

## Pruebas

- **Cálculo:** los dos ejemplos, centavos que no dan justo, ajustes de ±50 %, descuento manual y que un solo medio no cambie.
- **Reparto de devoluciones:** parciales sucesivas, anulación intermedia y devolución total.
- **Con base de datos:** registrar, rechazos, arqueo, anulación desde otra caja, efectivo insuficiente, filtros y reportes.
- **Migración:** con ventas existentes, sin cambiar sus importes.
- **Pantallas:** recorrido con capturas sobre una copia descartable, también en pantalla chica.

## Documentación

CU-01 (RN-05, RN-06, RN-08 y RN-12), CU-02, diagrama de clases (venta con 1 a 2 pagos y medio opcional) y entrega final, donde
hoy figuran como exclusión. `docs/Defensa-Iteracion-1-Ventas.md` es del usuario y no se modifica: su explicación de "un único
pago por venta" quedaría desactualizada.
