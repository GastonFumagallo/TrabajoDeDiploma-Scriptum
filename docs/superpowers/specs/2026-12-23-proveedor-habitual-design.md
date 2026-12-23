# Elegir el proveedor habitual de cada libro: diseño

## Para qué
Hoy el "proveedor habitual" es siempre el activo más barato: nadie lo elige. Decide a quién se le pide y con qué plazo se calculan los
parámetros sugeridos, y puede cambiar solo cuando una entrega actualiza los costos. El encargado tiene que poder elegirlo.

**No incluye:** marcar muchos libros a la vez, elegir proveedor según su puntualidad ni repartir un libro entre varios.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Una marca en la relación entre el libro y el proveedor** (`PL_Habitual`) | **Elegida.** Se va sola al quitar el proveedor, y un índice único impide dos marcas en un libro. |
| B. Un campo en el libro con el proveedor elegido | Hay que controlar aparte que siga asociado al libro. |

## Reglas
1. Cada libro tiene un proveedor marcado o ninguno. Los que ya existen quedan sin marcar: nada cambia hasta que alguien elija.
2. **Habitual** es el marcado, si está activo; si no hay, el activo más barato. A igual precio, el que se cargó primero.
3. Vale igual en Inventario, al generar órdenes y al sugerir parámetros.
4. Una entrega actualiza precios, pero nunca pone ni saca la marca. Tampoco la baja del proveedor: al reactivarlo vuelve a valer.
5. **Aviso de precio:** al generar órdenes desde Inventario, si otro proveedor activo es al menos 5 % más barato que el habitual, se
   muestra el libro, ese proveedor y los dos precios. Se puede seguir igual; nunca cambia el proveedor.
6. La marca se guarda con la ficha del libro, con su control de versión, y queda en su trazabilidad.

## Pantallas
- **Ficha del libro:** columna "Habitual" con una casilla por proveedor. Marcar una desmarca la otra; desmarcarla deja el libro sin
  marca. Debajo: "Sin marcar ninguno, se usa el más barato."
- **Ver proveedores:** columna "Habitual" con *Elegido*, *Por precio* o *Inactivo*. El habitual va primero.
- **Generar orden de reposición:** el aviso de precio, antes de abrir la orden o de crear los borradores.

## Base de datos
Migración `ProveedorHabitual`: columna `PL_Habitual bit NOT NULL DEFAULT 0` y un índice único por libro, sólo sobre las filas marcadas.
