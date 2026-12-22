# Cuenta corriente de clientes: diseño

**Estado:** pendiente de aprobación.

## Para qué

Que la librería pueda fiarle a un cliente conocido, sepa en todo momento cuánto le debe y registre lo que va pagando. Hoy el
límite de crédito se carga en la ficha del cliente, pero ninguna venta lo controla y no hay saldo ni cobros.

**Objetivos**

- Vender fiado desde la misma pantalla de venta, entero o una parte.
- Que nadie pase su límite, aunque le vendan dos puestos a la vez.
- Cobrar la deuda, total o parcial, y que el dinero entre a la caja que corresponde.

**No incluye:** vencimientos, cuotas, intereses por mora, asignar un pago a una compra puntual, avisos al cliente, pagos
adelantados, devolver en efectivo un saldo a favor, cargar deudas anteriores al sistema ni cuenta corriente con proveedores.

**Sería un fracaso si** el saldo no coincide con las ventas y los cobros que lo forman, o si lo fiado aparece en la caja como
dinero que entró.

## Enfoques

**De dónde sale el saldo**

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (recomendado)** | Se calcula: compras fiadas − devoluciones − cobros, sin contar lo anulado | No puede desfasarse; igual que el arqueo de la caja; una sola tabla nueva (los cobros) | Una consulta más al vender |
| B | Tabla de movimientos de cuenta, con una copia de cada compra, devolución y anulación | El resumen se lee de un solo lugar | Repite datos que ya están en ventas y devoluciones; hay que mantenerlos iguales |
| C | Una columna "saldo" en el cliente | Lectura inmediata | Un error la descuadra y no se sabe por qué |

**Cómo se vende fiado**

| | Enfoque | A favor | En contra |
|---|---|---|---|
| **A (recomendado)** | Un tipo de medio de pago nuevo, "Cuenta corriente" | Reutiliza pagos combinados, recargo por medio, devoluciones, reportes y ticket | Hay que distinguirlo del dinero real en la caja |
| B | Una casilla "fiado" en la venta | — | Otro camino para todo lo anterior y no permite fiar sólo una parte |

## Reglas

### 1. Saldo y límite

```
Saldo      = Compras con cuenta corriente − Devoluciones por ese medio − Cobros      (nada anulado cuenta)
Disponible = Límite − Saldo
```

- Saldo mayor a cero: el cliente debe. Menor a cero: tiene saldo a favor, que se usa solo en su próxima compra fiada.
- Una compra se acepta si la parte fiada, con su recargo, no supera el disponible.
- Límite 0 = sin cuenta corriente, como hoy. Si le queda saldo a favor, puede usarlo.
- Bajar el límite por debajo de la deuda se permite: no cambia lo que debe, sólo impide seguir fiando.

Ejemplo, con un límite de $50.000:

| Operación | Saldo | Disponible |
|---|---|---|
| Compra fiada de $30.000 | $30.000 | $20.000 |
| Compra de $35.000: $15.000 en efectivo y $20.000 fiados | $50.000 | $0 |
| Paga $25.000 | $25.000 | $25.000 |
| Devuelve libros de la primera compra por $10.000 | $15.000 | $35.000 |

### 2. Vender fiado

- Exige un cliente identificado y activo. Consumidor Final no puede.
- Exige el permiso nuevo `VenderCuentaCorriente`. Sin él, el medio no se ofrece, y el servicio lo vuelve a controlar.
- Se puede combinar con otro medio. El recargo arranca en 0 % y se cambia desde la administración de medios.
- Hay un único medio de este tipo. Se puede desactivar para dejar de fiar, sin afectar las deudas ni los cobros. Tiene que
  quedar siempre activo al menos un medio que no sea éste.

### 3. Cobrar

- Exige una caja abierta y el permiso nuevo `CobrarCuentaCorriente`.
- El importe va de más de $0 hasta el total de la deuda.
- Se cobra con un medio activo que no sea cuenta corriente, **sin su recargo ni descuento**: lo que se paga es lo que baja la
  deuda. Para pagar con dos medios se registran dos cobros.
- Emite un recibo propio (`RC-000123`) con el importe, el medio y el saldo que queda.
- Se le puede cobrar a un cliente dado de baja. Un cliente con saldo distinto de cero no se puede dar de baja.
- Un cobro no se modifica ni se borra: se anula con motivo mientras su caja siga abierta y, si fue en efectivo, mientras
  alcance el efectivo. La deuda vuelve a subir.

### 4. Devoluciones y anulaciones

- La parte fiada baja la deuda; no sale dinero de la caja. En una venta combinada, el reparto es el que ya existe.
- Si el cliente ya había pagado esa compra, le queda saldo a favor.
- Anular una devolución vuelve a subir la deuda, aunque pase el límite: no es una compra nueva.
- Los avisos dicen "se descuentan de su cuenta corriente", no "por fuera del sistema".

### 5. Caja

- La venta fiada figura en el desglose por medio, porque se vendió en esa caja, pero no suma al efectivo esperado.
- Los cobros van en renglones aparte: en efectivo (suman al esperado) y por otros medios (informativo). No cuentan como
  ventas: la venta ya se contó el día que se fió.

```
Esperado = lo de hoy + Cobros de cuenta corriente en efectivo
```

- El cierre guarda los dos importes. Las cajas ya cerradas no cambian.

### 6. Listado y reportes

- La venta fiada cuenta como venta en su fecha. Un cobro posterior no la vuelve a contar.
- En *Gestionar ventas*, junto al total recaudado se aclara cuánto fue fiado.
- Reporte nuevo **"Cuentas corrientes"**: cliente, límite, saldo, disponible, última compra fiada y último cobro, de la mayor
  deuda a la menor. Muestra la situación de hoy, sin período.

## Datos

- `TipoMedioPago.CuentaCorriente` y un medio de ese tipo, creado por la migración con 0 % y **desactivado**, para que se
  empiece a fiar sólo cuando se decida.
- Tabla `CobrosCuenta`: cliente, caja, medio, importe, saldo posterior, fecha, usuario, observación y datos de anulación.
- `Cajas`: `CAJ_CobrosEfectivo` y `CAJ_CobrosOtrosMedios`, vacíos en las cajas ya cerradas.
- Permisos `VenderCuentaCorriente` y `CobrarCuentaCorriente`.

La migración no modifica ventas ni límites ya cargados. Volver atrás se rechaza si hay cobros o ventas fiadas.

**Dos puestos a la vez:** vender fiado y cobrar bloquean al cliente antes de calcular su saldo. El orden pasa a ser caja,
cliente, venta, libros.

## Pantallas

**Venta:** al elegir "Cuenta corriente" se muestra el disponible del cliente, o por qué no puede usarla.

**Cuenta corriente** (botón nuevo en *Gestionar clientes*):

```
┌─ Cuenta corriente · Ana Pérez ───────────────────────────────────────────┐
│ Límite  $ 50.000,00     Debe  $ 15.000,00     Disponible  $ 35.000,00    │
├──────────────────────────────────────────────────────────────────────────┤
│ Fecha       Comprobante  Detalle              Debe        Pagó     Saldo │
│ 05/01/2027  TK-000120    Compra          30.000,00            30.000,00  │
│ 08/01/2027  TK-000131    Compra (parte)  20.000,00            50.000,00  │
│ 15/01/2027  RC-000007    Cobro, efectivo           25.000,00  25.000,00  │
│ 16/01/2027  DV-000004    Devolución                10.000,00  15.000,00  │
├──────────────────────────────────────────────────────────────────────────┤
│ [Registrar cobro]  [Ver comprobante]  [Anular cobro]            [Cerrar] │
└──────────────────────────────────────────────────────────────────────────┘
```

Lo anulado no aparece en el resumen, salvo los cobros, que quedan tachados y con su motivo.

## Casos a cuidar

| Caso | Qué pasa |
|---|---|
| Dos puestos le fían al mismo cliente a la vez | El segundo ve el saldo actualizado y se rechaza si no alcanza |
| Baja el límite mientras se arma la venta | Se rechaza al registrar y conserva el carrito |
| Se cambia el cliente con "Cuenta corriente" elegida | Se recalcula el disponible; con Consumidor Final no deja registrar |
| Se anula una venta ya cobrada en parte | Lo cobrado queda como saldo a favor |
| Se anula un cobro después de otra compra | Se permite y puede quedar por encima del límite |
| Hay deuda y se desactiva el medio | No se fía más, pero se puede cobrar y devolver |
| Ya existe un medio llamado "Cuenta corriente" | La migración usa otro nombre y no toca el existente |

## Pruebas

- **Con base de datos:** el ejemplo completo, límites justos y por un centavo, combinadas, permisos, simultaneidad, cobros,
  anulaciones, arqueo, cierre y reportes.
- **Migración:** con datos existentes, y rechazo al volver atrás.
- **Pantallas:** recorrido con capturas sobre una base descartable, también en pantalla chica.

## Documentación

CU-01, CU-02, un CU-03 "Cobrar cuenta corriente", diagrama de clases y entrega final, donde hoy figura como exclusión. El Word,
el PDF y `docs/Defensa-Iteracion-1-Ventas.md` son del usuario y no se modifican.

## Decisiones tomadas

- **Del usuario:** sin vencimiento.
- **Propuestas, a confirmar con este diseño:** recargo configurable que arranca en 0 %; lo devuelto ya pagado queda como saldo
  a favor; cobros sin recargo; medio desactivado al instalar.
