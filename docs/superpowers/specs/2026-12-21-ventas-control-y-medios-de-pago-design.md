# Ventas: controles y medios de pago configurables

Fecha: 2026-12-21 · Estado: **aprobado el 2026-12-21** · Base: `master` en `f75f9ac`

## 1. Objetivo

Que el módulo de ventas sea confiable para operar: que la caja cierre bien aunque se anulen ventas viejas, que
los permisos se cumplan siempre y que los recargos por medio de pago se cambien sin tocar código.

**Incluye:** los cinco problemas del punto 1 y los medios de pago configurables del punto 2.

**No incluye:** devoluciones parciales, pago combinado, promociones, ventas en espera, retiros e ingresos
manuales de caja, factura electrónica ni formato de ticket térmico (80 mm).

**No puede pasar:**
- Que cambie el importe de una venta ya registrada o el arqueo de una caja ya cerrada.
- Que al actualizar cambien los totales que hoy se cobran.
- Que una prueba automática escriba en la base real.

## 2. Alternativas evaluadas

### 2.1 Reintegro de una venta de una caja cerrada

| Opción | A favor | En contra |
|---|---|---|
| **A. Guardar en la venta qué caja pagó el reintegro (elegida)** | Una columna nueva. El arqueo lo calcula con una consulta. | Admite un solo reintegro por venta. Alcanza, porque la anulación es total. |
| B. Tabla general de movimientos de caja | Sirve también para retiros y gastos. | Agrega una función que está fuera del alcance. |
| C. Prohibir anular ventas de cajas cerradas | Muy simple. | El cliente vuelve al día siguiente y no se lo puede atender. |

Las devoluciones parciales, si se hacen después, tendrán su propio comprobante y su propia caja. No dependen de
esta columna.

### 2.2 Ajuste por medio de pago

| Opción | A favor | En contra |
|---|---|---|
| **A. Tipo y porcentaje en la base, conservando el patrón Strategy (elegida)** | Se configura sin programar. El patrón documentado en la entrega sigue vigente. | Débito, crédito y transferencia quedan con el mismo cálculo y distinto porcentaje. |
| B. Tipo y porcentaje, sin Strategy | Menos clases. | Obliga a rehacer el patrón en la entrega y la defensa. |
| C. Porcentajes en `appsettings.json` | Sin migración. | Hay que cambiarlo en cada PC, y pueden quedar distintos. |

## 3. Diseño

### 3.1 Anulación y caja

| Venta original | Pagada en | Qué pasa al anular |
|---|---|---|
| Caja todavía abierta | Cualquier medio | Igual que hoy: la venta sale del arqueo. |
| Caja cerrada, o venta anterior al control de caja | Efectivo | Exige una caja abierta. El reintegro se descuenta del efectivo esperado de esa caja. |
| Caja cerrada, o venta anterior al control de caja | Otro medio | Se anula sin exigir caja: no sale efectivo del cajón. |

- **Efectivo esperado** = monto inicial + ventas en efectivo − reintegros en efectivo.
- Si el efectivo esperado no cubre el reintegro, se rechaza: *"La caja abierta no tiene efectivo suficiente para
  reintegrar $X."*
- La anulación bloquea la caja abierta antes de tocar la venta y el stock, en el mismo orden que el registro.
  Así una anulación y un cierre simultáneos no se cruzan.
- Se reintegra lo cobrado (`PAG_Monto`), no lo que entregó el cliente.
- La confirmación avisa de dónde sale el dinero: *"Se devuelven $X en efectivo de la caja #12."*
- El cierre y el historial muestran una línea **"Reintegros en efectivo"**. El total vendido no cambia.

```
Monto inicial               $ 20.000,00
Ventas en efectivo          $ 85.000,00
Reintegros en efectivo     -$ 12.000,00   (1 venta de cajas anteriores)
Efectivo esperado           $ 93.000,00
```

**Datos:**
- `Ventas.CAJ_ReintegroID`: nula, clave foránea a `Cajas`, sin borrado en cascada. Se completa solo en el caso
  de la segunda fila de la tabla.
- `Cajas.CAJ_ReintegrosEfectivo`: `decimal(18,2)`, nula. Es la foto al cerrar; en cajas anteriores se lee como 0.

### 3.2 Permisos y usuario

| Operación | Permiso exigido en el servicio |
|---|---|
| Registrar venta | `RealizarVenta` |
| Registrar con descuento mayor a 0 | además `AplicarDescuento` |
| Anular venta | `AnularVenta` |
| Agregar, editar, activar o desactivar medios de pago | `GestionarMediosPago` (nuevo) |

- El usuario de la venta, la anulación y los movimientos de stock se toma de la sesión. Se quitan
  `SolicitudVenta.Usuario` y el parámetro `usuario` de `AnularVentaAsync`.
- Sin permiso se lanza `AccesoDenegadoException`, y las pantallas la muestran con `ManejadorErrores`.
- `GestionarMediosPago` se asigna solo al grupo Administrador. **Los cajeros pierden el botón de medios de pago**
  hasta que un administrador se lo habilite a su grupo.
- Esto resuelve, para ventas, los pendientes 1 y 2 de `docs/SEGURIDAD.md`.

### 3.3 Precios que cambian con el carrito armado

1. El servicio sigue rechazando la venta si el total no coincide con el que vio el cajero.
2. La pantalla recarga catálogo, caja **y medios de pago**, y actualiza el precio de cada línea del carrito.
3. El aviso dice qué cambió: *"Rayuela: $ 18.000 → $ 19.500"* o *"Tarjeta de crédito: +10 % → +12 %"*.
4. El cajero revisa el total nuevo y vuelve a registrar. Nunca se cobra el precio nuevo sin confirmación.

El mensaje del servicio deja de culpar solo a los precios, porque ahora también puede cambiar el porcentaje.

### 3.4 Ticket

- La impresión continúa en tantas páginas como haga falta, con "Página N" desde la segunda.
- Los títulos largos bajan de renglón en lugar de cortarse, y el total nunca se separa del pago.
- Se respetan los márgenes de la impresora y se agrega "Atendió", que hoy solo aparece en pantalla.
- El avance se reinicia en `BeginPrint`: la vista previa y la impresión recorren el mismo documento.

### 3.5 Medios de pago configurables

**Datos nuevos en `MetodosPago`:**
- `MP_Tipo`: Otro = 0, Efectivo = 1, Débito = 2, Crédito = 3, Transferencia = 4.
- `MP_PorcentajeAjuste`: `decimal(5,2)`, entre −50 y 50. Positivo es recargo y negativo es descuento.

**Cálculo:**
- `MetodoPagoStrategyFactory` elige la estrategia por tipo, nunca por nombre.
- Cada estrategia recibe el porcentaje y expone si admite vuelto (solo Efectivo). Se agrega
  `OtroMedioStrategy` para billeteras y similares.
- `Total = Base × (1 + porcentaje / 100)`, con el redondeo actual.
- El arqueo también identifica el efectivo por tipo.

**Reglas:**
- El nombre es obligatorio, único sin distinguir mayúsculas ni espacios de los extremos, y de hasta 60
  caracteres, el máximo que guarda el arqueo.
- El tipo no se puede cambiar si el medio ya tiene ventas: alteraría cómo se interpretan los pagos anteriores.
- No se puede desactivar el último medio activo.
- Cambiar el porcentaje afecta solo a ventas futuras. Cada venta ya guarda su ajuste en pesos.
- Altas y cambios quedan en `AuditoriaSeguridad` con el valor anterior y el nuevo.

**Pantalla:**

```
┌ Medios de pago ───────────────────────────────────────────┐
│ Nombre               Tipo            Ajuste      Estado   │
│ Efectivo             Efectivo         0,00 %     Activo   │
│ Tarjeta de crédito   Crédito        +10,00 %     Activo   │
│ Mercado Pago         Otro            +6,00 %     Activo   │
│                                                           │
│ Nombre [Mercado Pago      ]  Tipo [Otro ▾]                │
│ Ajuste [ 6,00] %   Sobre $ 10.000 se cobran $ 10.600      │
│                                                           │
│ [Nuevo]  [Guardar]  [Desactivar]                 [Cerrar] │
└───────────────────────────────────────────────────────────┘
```

## 4. Migración

Una sola migración, `VentasControlYMediosPago`:

1. Agrega las cuatro columnas, la clave foránea y la restricción de rango del porcentaje.
2. Completa los medios existentes con las reglas actuales, incluidas las variantes con y sin tilde:
   Efectivo 0, débito −5, crédito +10, transferencia −2. El resto queda como Otro con 0 %, igual que hoy.
3. Crea `GestionarMediosPago` y lo asigna al grupo Administrador.

- El SQL que use columnas nuevas va dentro de `EXEC(N'...')`.
- No se recalculan ventas, cajas ni arqueos anteriores.
- Se actualizan `scripts/crear-base-de-datos.sql` y `scripts/datos-de-prueba.sql`. Este último inserta medios sin
  tipo ni porcentaje, y sin el cambio quedarían todos sin ajuste.
- Todos los puestos deben actualizar la aplicación junto con la base. Una versión vieja seguiría usando los
  porcentajes fijos y no registraría los reintegros.
- Se prueba en una base descartable. Aplicarla en `Libreria` requiere un resguardo y el visto bueno del usuario.

## 5. Pruebas

**Unitarias** (`Pruebas`):
- Se adaptan las de `CalculadoraVenta` para armar los medios con tipo y porcentaje. Los importes esperados no
  cambian.
- Se agregan: medio "Otro" con recargo, porcentajes límite, vuelto solo en efectivo, un nombre que no influye en
  el cálculo y la división del ticket en páginas.

**Integración** (proyecto nuevo `Pruebas.Integracion`), contra SQL Server:
- Usa su propia configuración y la base `Libreria_Pruebas`. Si el nombre de la base no termina en `_Pruebas`, no
  arranca. Es necesario porque el proyecto `Pruebas` actual copia la configuración de la aplicación, que apunta a
  la base real.

| Caso | Resultado esperado |
|---|---|
| Registrar una venta | Guarda venta, detalle, pago y movimientos, y descuenta stock |
| Dos ventas simultáneas del último ejemplar | Una se registra y la otra se rechaza |
| Anular con la caja original abierta | La venta sale del arqueo y no hay reintegro |
| Anular en efectivo con la caja original cerrada | Resta en la caja actual y no cambia el arqueo viejo |
| Lo mismo sin caja abierta, o sin efectivo suficiente | Se rechaza sin cambiar nada |
| Anular tarjeta con la caja original cerrada | Se anula sin afectar el efectivo |
| Anular dos veces a la vez | Un solo reintegro y una sola reposición de stock |
| Cerrar la caja durante una venta o una anulación | La operación entra en el arqueo o se rechaza |
| Registrar, descontar, anular o editar medios sin permiso | Acceso denegado y sin cambios |
| Cambiar precio o porcentaje con el carrito armado | Se rechaza y no se guarda nada |
| Migrar una base con medios existentes | Conserva los ajustes actuales |

**Manual:** carrito que se actualiza tras un cambio de precio, pantalla de medios de pago, cierre con reintegro y
ticket de más de 40 libros en la vista previa.

## 6. Documentación

Actualizar RN-05 y los permisos en `CU-01-registrar-venta.md`, los pendientes en `SEGURIDAD.md`, y en la entrega
final la anulación, los medios de pago, el Strategy, el diagrama de clases y los casos de prueba. Los `.docx`
quedan para el final, cuando el código esté aprobado.

## 7. Orden de trabajo

1. Guardar en un commit propio los cambios pendientes del repositorio.
2. Medios de pago: migración, cálculo y pantalla.
3. Permisos y usuario de sesión.
4. Anulación y caja.
5. Precios del carrito y ticket.
6. Documentación.

Cada paso se entrega con sus pruebas. La migración va completa en el paso 2, para tener una sola.

## 8. Decisiones a revisar

Son propuestas de este diseño, no pedidos explícitos:

- Los cajeros dejan de administrar medios de pago por defecto.
- Un reintegro en efectivo se rechaza si la caja abierta no tiene saldo suficiente.
- El ajuste admite entre −50 % y +50 %.
- El tipo de un medio queda fijo desde su primera venta.
