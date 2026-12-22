# CU-03 — Cobrar Cuenta Corriente

Especificación detallada del estado de cuenta y el cobro de la deuda de un cliente en **Scriptum** (Sistema de Gestión de
Librería). Redactada a partir del código real: `Vista/FrmCuentaCorriente.cs`, `Vista/FrmCobroCuenta.cs`,
`Vista/FrmGestionarClientes.cs`, `Controladora/CuentaCorrienteService.cs` y `Controladora/CajaService.cs`.

---

## 1. Identificación

| Campo | Valor |
|---|---|
| **Código** | CU-03 |
| **Nombre** | Cobrar Cuenta Corriente |
| **Prioridad / Criticidad** | Alta: registra dinero que entra y deuda de clientes |
| **Actor principal** | Vendedor / Cajero o encargado con el permiso de cobro |
| **Actores secundarios** | Ninguno externo. La base de datos SQL Server participa como sistema de persistencia. |
| **Disparador** | El actor selecciona un cliente en *Gestionar clientes* y presiona "Cuenta corriente". |

**Permisos requeridos:**

| Permiso | Tipo | Efecto |
|---|---|---|
| `FrmGestionarClientes` | Formulario | Habilita la sección *Clientes* del menú. |
| `CobrarCuentaCorriente` | Acción | Hace visible "Cuenta corriente". `CuentaCorrienteService` lo vuelve a exigir al consultar, cobrar, anular y emitir el recibo. |
| `VerTickets` | Acción (opcional) | Permite ver el comprobante de una compra o de una devolución desde el estado de cuenta. |

**Descripción / Objetivo:**
Permite al actor ver cuánto debe un cliente y por qué, y registrar lo que paga, entero o en parte. El cobro baja la deuda, queda
asociado a la caja abierta y emite un recibo. Vender fiado es parte de CU-01 (A13), y devolver una compra fiada, de CU-02 (A7).

---

## 2. Precondiciones

1. El actor tiene una sesión iniciada, con el formulario `FrmGestionarClientes` y la acción `CobrarCuentaCorriente`.
2. El cliente está registrado y no es "Consumidor Final".
3. Para cobrar o anular hay **una caja abierta**. Para consultar no hace falta.

---

## 3. Postcondiciones

### 3.1 De éxito

1. Se persiste un **`CobroCuenta`** con cliente, caja, medio de pago, importe, lo que quedó debiendo, fecha, usuario y observación.
2. El saldo del cliente baja por ese importe y su disponible sube en igual medida.
3. Si se cobró en efectivo, el importe suma al efectivo esperado de la caja abierta.
4. El recibo queda disponible para imprimirlo en cualquier momento (formato `RC-000123`).

### 3.2 De fallo

1. Si se rechaza por una regla o falla técnicamente, se hace **rollback**: no queda ningún cobro.
2. La pantalla conserva lo cargado. Si la deuda cambió, propone la nueva.

---

## 4. Flujo principal

| # | Actor | Sistema |
|---|---|---|
| 1 | Selecciona un cliente en *Gestionar clientes* y presiona **"Cuenta corriente"**. | |
| 2 | | Muestra el límite, lo que debe, el disponible y todos los movimientos, con el saldo después de cada uno. |
| 3 | Presiona **"Registrar cobro"**. | |
| 4 | | Verifica que haya una caja abierta y muestra la deuda, propone cobrarla entera y ofrece los medios activos. |
| 5 | Ajusta el importe si paga una parte, elige el medio y, si quiere, escribe una observación. | |
| 6 | | En efectivo, muestra el vuelto según lo recibido. |
| 7 | Presiona **"Registrar cobro"**. | |
| 8 | | Inicia una transacción y bloquea la caja abierta y el cliente. |
| 9 | | Vuelve a controlar contra la base: deuda actual, importe y medio de pago. |
| 10 | | Guarda el cobro y confirma la transacción. |
| 11 | | Informa el número de recibo y cuánto queda debiendo, y pregunta si desea verlo para imprimirlo. |
| 12 | Responde **Sí**. | |
| 13 | | Muestra el recibo. El estado de cuenta queda actualizado. Fin del caso de uso. |

---

## 5. Flujos alternativos

**A1 — Sólo consultar** (paso 3)
1. El actor mira el estado de cuenta y presiona "Cerrar". No se guarda nada.

**A2 — Ver el comprobante de un movimiento** (paso 3)
1. El actor elige un renglón y presiona "Ver comprobante". El sistema muestra el ticket de la venta, el comprobante de la
   devolución o el recibo del cobro.

**A3 — Cancelar el cobro** (antes del paso 7)
1. El actor presiona "Cancelar". El sistema vuelve al estado de cuenta sin cambios.

**A4 — Anular un cobro mal cargado**
1. El actor elige el cobro y presiona "Anular cobro". El sistema pide motivo y confirmación.
2. La deuda vuelve a subir, aunque supere el límite, y el cobro deja de contar en la caja.
3. El cobro sigue a la vista, tachado y con el motivo. Su recibo sale marcado como anulado.

**A5 — Cliente con saldo a favor** (paso 2)
1. Si se devolvió o anuló una compra fiada que ya estaba paga, el sistema muestra "Tiene a favor" en lugar de "Debe".
2. No hay nada que cobrar. El saldo a favor se usa solo en su próxima compra fiada.

---

## 6. Flujos de excepción

| # | Paso | Condición | Mensaje / respuesta |
|---|---|---|---|
| E1 | 4 | No hay una caja abierta. | *"No hay una caja abierta. Abrila desde Ventas para poder cobrar."* |
| E2 | 7 | El importe es cero. | *"El importe tiene que ser mayor a cero."* |
| E3 | 8 | La caja se cerró desde otro puesto. | *"La caja #N ya no está abierta. Actualizá la pantalla."* |
| E4 | 9 | La deuda cambió desde otro puesto. | *"El saldo cambió: ahora es $…. Revisalo antes de cobrar."* |
| E5 | 9 | El importe supera la deuda. | *"… debe $…: no se puede cobrar más que eso."* |
| E6 | 9 | El medio de pago se desactivó. | *"Ese medio de pago no existe, está inactivo o no sirve para cobrar una deuda."* |
| E7 | 8–10 | Error técnico. | *"No se pudo registrar el cobro."* No se realizó ningún cambio. |
| E8 | A4 | La caja del cobro ya se cerró. | *"Sólo se puede anular un cobro mientras su caja siga abierta."* |
| E9 | A4 | El efectivo cobrado ya salió de la caja. | *"No se puede anular: ese efectivo ya salió de la caja."* |

---

## 7. Reglas de negocio

| ID | Regla |
|---|---|
| RN-01 | `Saldo = Compras con cuenta corriente − Devoluciones por ese medio − Cobros`, sin contar lo anulado. No se guarda: se calcula siempre. |
| RN-02 | `Disponible = Límite de crédito − Saldo`. Bajar el límite por debajo de la deuda no la cambia: sólo impide seguir fiando. |
| RN-03 | Un cobro es mayor a cero y no supera la deuda. No se cobran adelantos. |
| RN-04 | Se cobra con cualquier medio activo, menos la propia cuenta corriente, y sin recargo ni descuento. |
| RN-05 | Un cobro no es una venta: no suma a lo vendido ni a los reportes de ventas, porque la compra ya se contó al fiarla. |
| RN-06 | Todo cobro pertenece a la caja abierta. Sólo los cobros en efectivo suman al efectivo esperado; el resto se informa aparte. |
| RN-07 | Un cobro no se modifica ni se borra: se anula con motivo mientras su caja siga abierta. |
| RN-08 | A un cliente dado de baja se le puede cobrar igual, pero no se da de baja a uno con saldo distinto de cero. |
| RN-09 | La deuda no tiene vencimiento ni intereses. |

---

## 8. Requisitos especiales

- **Doble envío:** mientras se registra, la pantalla queda bloqueada y no se puede volver a registrar ni cerrar.
- **Concurrencia:** se bloquean siempre en el mismo orden la caja, el cliente, la venta y los libros. Dos puestos no pueden cobrar la
  misma deuda dos veces ni fiar por encima del límite a la vez.
