# Avisos de reposición en el inicio: diseño

## Para qué
Para enterarse de que falta pedir un libro o reclamar una orden hay que entrar a Inventario y revisar cada pestaña. Al entrar al sistema
se tiene que ver qué está pendiente, y llegar a eso con un clic.

**No incluye:** avisos por correo, avisos de otros módulos (caja, cuentas corrientes) ni actualización sola mientras el inicio está abierto.

## Formas consideradas
| Forma | Resultado |
|---|---|
| **A. Una tarjeta en el inicio** | **Elegida.** Dice qué pasa, lleva al lugar y no interrumpe. |
| B. Una ventana al iniciar sesión | Interrumpe siempre y se termina cerrando sin leer. |
| C. Un número sobre el botón Inventario | Ocupa poco, pero no dice qué pasa ni lleva al lugar. |

## Avisos
| Aviso | Cuenta | "Ver" abre |
|---|---|---|
| Libros para pedir | Activos, en el punto de reposición o por debajo, con unidades que todavía no se pidieron. Dice cuántos están sin stock. | Existencias, "Falta pedir" |
| Órdenes atrasadas | Las del filtro "Atrasadas". Dice los días de la más vieja. | Órdenes, "Atrasadas" |
| Borradores | Órdenes que no se emitieron. | Órdenes, "Pendientes (borrador)" |
| Devoluciones | Las que el proveedor no respondió. | Devoluciones, "Pendientes" |

## Reglas
1. No se avisa un libro bajo que ya está pedido: no hay nada que hacer hasta que llegue.
2. Cada número sale del mismo criterio que la lista que abre.
3. Los ve quien puede entrar a Inventario. El servicio también lo controla.
4. Lo que está en cero no se muestra. Sin avisos, la tarjeta no aparece.
5. Se consultan cada vez que se entra a Inicio. La pantalla abre enseguida y los avisos aparecen al terminar.
6. Si la consulta falla, la tarjeta lo dice y el error queda en el registro. No se abre ningún mensaje.

No cambia la base de datos ni agrega permisos.
