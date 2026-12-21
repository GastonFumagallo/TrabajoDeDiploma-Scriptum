# Ingresos y egresos de caja — Diseño

Aprobado el 21/12/2026. Permiso también para el grupo que hoy cierra la caja (Vendedores).

## Para qué

El efectivo esperado sale de `monto inicial + ventas en efectivo − reintegros`. Si alguien saca o pone plata por
otro motivo (un flete, cambio, un retiro), el arqueo da una diferencia falsa que sólo se explica con una
observación al cerrar. Cada movimiento tiene que quedar registrado cuando ocurre, con motivo y usuario.

## Enfoques

| Enfoque | A favor | En contra |
|---|---|---|
| **A. Tabla propia para movimientos manuales (elegido)** | No toca ventas ni reintegros; se suma al cálculo que ya existe | Ventas y movimientos en tablas distintas |
| B. Libro de caja único | Todo el efectivo en un lugar | Duplica los pagos y obliga a migrar el historial |
| C. Dos totales en `Cajas` | Mínimo | No queda quién, cuándo ni por qué |

## Reglas

1. Sólo efectivo y sólo sobre la caja abierta. Importe mayor a cero, hasta dos decimales.
2. Conceptos fijos. Ingreso: cambio, aporte, otro. Egreso: retiro, gasto, pago a proveedor, otro. El detalle es
   obligatorio salvo en cambio y retiro.
3. Un egreso no puede superar el efectivo de la caja. Se controla con la fila de la caja bloqueada.
4. No se edita ni se borra. Se anula con motivo mientras su caja siga abierta, y sigue visible. No se puede anular
   un ingreso si ese efectivo ya salió.
5. `esperado = inicial + ventas en efectivo + ingresos − egresos − reintegros`. Los anulados no suman.
6. El mismo saldo se usa al anular ventas: un egreso puede dejar sin fondos a un reintegro, y viceversa.
7. Las cajas ya cerradas no cambian: los totales nuevos quedan en null, que se lee como 0.
8. Permiso `RegistrarMovimientoCaja`, exigido en la pantalla y en el servicio. El usuario sale de la sesión.

## Pantallas

- **Ventas:** botón "Movimientos de caja", visible con el permiso y habilitado con caja abierta.
- **Movimientos de caja:** efectivo actual, lista del turno (los anulados, tachados), nuevo ingreso, nuevo egreso y
  anular.
- **Cierre:** una fila con ingresos y egresos, entre el total vendido y los reintegros.
- **Historial:** totales y lista de movimientos de la caja elegida.

## Queda afuera

Categorías editables, recibo impreso, movimientos que no sean en efectivo, vínculo con órdenes de compra y reporte
de gastos.

## Decisiones de diseño tomadas por mí

- La migración da el permiso a Administrador y a todo grupo que ya tenga `CerrarCaja`. En `Libreria` es exactamente
  Vendedores, y no depende de cómo se llame el grupo en otra instalación.
- El movimiento va dirigido a la caja que muestra la pantalla. Si otro puesto la cerró y abrió otra, se rechaza en
  vez de cargarlo en la nueva.
