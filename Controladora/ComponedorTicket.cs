using Modelo;

namespace Controladora
{
    public enum EstiloLinea { Normal, Titulo, Total, Anulado }

    /// <summary>
    /// Un renglón del ticket. <paramref name="UnirConSiguiente"/> pide que no haya un salto de página entre este
    /// renglón y el que sigue.
    /// </summary>
    public sealed record LineaTicket(string Texto, EstiloLinea Estilo = EstiloLinea.Normal, bool Centrada = false, bool UnirConSiguiente = false);

    /// <summary>
    /// Texto del comprobante, igual en pantalla y en papel, y su reparto en páginas. No dibuja: eso lo hace el formulario.
    /// </summary>
    public static class ComponedorTicket
    {
        public static IReadOnlyList<LineaTicket> Componer(TicketVentaDTO ticket, int anchoCaracteres)
        {
            int ancho = Math.Max(1, anchoCaracteres);
            var lineas = new List<LineaTicket>();
            var vacia = new LineaTicket("");
            var doble = new LineaTicket(new string('=', ancho));
            var simple = new LineaTicket(new string('-', ancho));

            void Texto(string texto) => lineas.AddRange(Partir(texto, ancho).Select(t => new LineaTicket(t)));
            void Centrado(string texto, EstiloLinea estilo = EstiloLinea.Normal) =>
                lineas.AddRange(Partir(texto, ancho).Select(t => new LineaTicket(t, estilo, Centrada: true)));
            void Bloque(IEnumerable<LineaTicket> bloque)
            {
                var b = bloque.ToList();
                lineas.AddRange(b.Select((l, i) => l with { UnirConSiguiente = i < b.Count - 1 }));
            }

            lineas.AddRange([doble, vacia]);
            Centrado("LIBRERIA SCRIPTUM", EstiloLinea.Titulo);
            lineas.AddRange([vacia, doble, vacia]);

            if (ticket.Anulada)
            {
                Centrado("COMPROBANTE ANULADO", EstiloLinea.Anulado);
                lineas.Add(vacia);
                Texto($"Anulada el {ticket.FechaAnulacion:dd/MM/yyyy HH:mm}");
                Texto($"Motivo: {ticket.MotivoAnulacion}");
                lineas.Add(vacia);
            }

            Texto($"Ticket: TK-{ticket.NumeroVenta:D6}");
            Texto($"Venta N°: {ticket.NumeroVenta}");
            Texto($"Fecha: {ticket.Fecha:dd/MM/yyyy HH:mm}");
            Texto($"Cliente: {ticket.Cliente}");
            Texto($"Método de Pago: {ticket.MetodoPago}");
            if (!string.IsNullOrEmpty(ticket.Usuario))
                Texto($"Atendió: {ticket.Usuario}");
            lineas.AddRange([vacia, simple]);

            foreach (var item in ticket.Detalles)
            {
                var importe = $"{item.Cantidad} x ${item.PrecioUnitario:N2} = ${item.Subtotal:N2}";
                const int sangria = 3;
                Bloque(Partir(item.Libro, ancho).Select(t => new LineaTicket(t))
                    .Concat(ancho > sangria * 2
                        ? Partir(importe, ancho - sangria).Select(t => new LineaTicket(new string(' ', sangria) + t))
                        : Partir(importe, ancho).Select(t => new LineaTicket(t))));
                lineas.Add(vacia);
            }

            Bloque(new[] { simple }
                .Concat(Desglose(ticket).SelectMany(t => Partir(t, ancho)).Select(t => new LineaTicket(t)))
                .Concat(Partir($"TOTAL: ${ticket.Total:N2}", ancho).Select(t => new LineaTicket(t, EstiloLinea.Total)))
                .Concat(Pago(ticket).SelectMany(t => Partir(t, ancho)).Select(t => new LineaTicket(t))));
            lineas.AddRange([simple, vacia]);
            Centrado("Gracias por su compra");
            return lineas;
        }

        /// <summary>
        /// Reparte los renglones en páginas sin perder ni reordenar ninguno. Un bloque unido pasa entero a la página
        /// siguiente si no entra; si no entra en una página completa, se parte.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<LineaTicket>> Paginar(IReadOnlyList<LineaTicket> lineas, int lineasPorPagina)
        {
            int maximo = Math.Max(1, lineasPorPagina);
            var paginas = new List<IReadOnlyList<LineaTicket>>();
            var pagina = new List<LineaTicket>();

            void Cerrar()
            {
                if (pagina.Count == 0) return;
                paginas.Add(pagina);
                pagina = new List<LineaTicket>();
            }

            for (int i = 0; i < lineas.Count;)
            {
                int fin = i;
                while (fin < lineas.Count - 1 && lineas[fin].UnirConSiguiente) fin++;
                int largo = fin - i + 1;
                if (largo <= maximo && pagina.Count + largo > maximo) Cerrar();

                for (; i <= fin; i++)
                {
                    if (pagina.Count == maximo) Cerrar();
                    pagina.Add(lineas[i]);
                }
            }
            Cerrar();
            return paginas;
        }

        /// <summary>Corta por palabras; una palabra más larga que el renglón se parte.</summary>
        private static IEnumerable<string> Partir(string? texto, int ancho)
        {
            var renglon = "";
            foreach (var palabra in (texto ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                var resto = palabra;
                if (renglon.Length > 0)
                {
                    if (renglon.Length + 1 + resto.Length <= ancho)
                    {
                        renglon += " " + resto;
                        continue;
                    }
                    yield return renglon;
                }
                for (; resto.Length > ancho; resto = resto[ancho..])
                    yield return resto[..ancho];
                renglon = resto;
            }
            yield return renglon;
        }

        /// <summary>Subtotal, descuento, recargo del medio de pago e IVA; sólo las líneas que aplican.</summary>
        private static IEnumerable<string> Desglose(TicketVentaDTO t)
        {
            if (t.Descuento != 0 || t.AjusteMedioPago != 0)
                yield return $"Subtotal: ${t.Subtotal:N2}";
            if (t.Descuento != 0)
                yield return $"Descuento: -${t.Descuento:N2}";
            if (t.AjusteMedioPago > 0)
                yield return $"Recargo medio de pago: +${t.AjusteMedioPago:N2}";
            else if (t.AjusteMedioPago < 0)
                yield return $"Descuento medio de pago: -${-t.AjusteMedioPago:N2}";
            if (t.IVA > 0)
                yield return $"IVA incluido: ${t.IVA:N2}";
        }

        /// <summary>Monto recibido y vuelto (sólo cuando el cliente entregó más que el total).</summary>
        private static IEnumerable<string> Pago(TicketVentaDTO t)
        {
            if (t.Vuelto <= 0) yield break;
            yield return $"Recibido: ${t.Recibido:N2}";
            yield return $"Vuelto: ${t.Vuelto:N2}";
        }
    }
}
