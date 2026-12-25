# Registro de exportaciones e impresiones: diseño

## Para qué
Hoy se puede exportar o imprimir la lista completa de clientes, de ventas o de la propia auditoría sin que quede ningún rastro.

**No incluye:** tickets, recibos ni los PDF de una orden o una devolución. Son comprobantes de una sola operación, que ya queda registrada.
Tampoco cambia quién puede exportar.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Eventos de seguridad** | **Elegida.** Usa la pantalla, los filtros y la espera en la PC que ya existen. No necesita migración. |
| B. Tabla y pestaña propias | Permite filtrar por listado o por cantidad de filas, pero suma una migración y otra pantalla para pocos registros. |

## Reglas
1. Exportar (`DATOS_EXPORTADOS`): Clientes, Libros, Proveedores, Usuarios, Auditoría, Ventas, Inventario y Reportes.
2. Imprimir (`DATOS_IMPRESOS`): Clientes, Libros, Proveedores, Usuarios, Auditoría y los historiales de trazabilidad.
3. El detalle lleva el listado, la cantidad de filas, el formato y el nombre del archivo (al exportar) y los filtros.
4. Los filtros son los de los datos que salieron, aunque después se hayan cambiado en la pantalla sin volver a buscar.
5. Se registra cuando el archivo ya se guardó o cuando se mandaron todas las hojas a la impresora. La vista previa, cancelar o una falla no
   dejan evento. Imprimir dos veces deja dos.
6. Si la base no acepta el evento, la exportación no se frena y el evento espera en la PC (ver "Eventos de seguridad sin pérdidas").

## Límites
- No detecta copiar filas con Ctrl+C, una foto ni una captura de pantalla.
- Registra que se mandó a imprimir, no que el papel haya salido.
- Guarda el nombre del archivo, no qué se hizo después con él.
