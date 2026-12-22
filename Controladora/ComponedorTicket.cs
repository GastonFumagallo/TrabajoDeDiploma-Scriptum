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
            var hoja = new Hoja(anchoCaracteres);
            hoja.Encabezado(ticket.Anulada, ticket.FechaAnulacion, ticket.MotivoAnulacion);

            hoja.Texto($"Ticket: TK-{ticket.NumeroVenta:D6}");
            hoja.Texto($"Venta N°: {ticket.NumeroVenta}");
            hoja.Texto($"Fecha: {ticket.Fecha:dd/MM/yyyy HH:mm}");
            hoja.Texto($"Cliente: {ticket.Cliente}");
            if (ticket.Pagos.Count > 1)
                foreach (var p in ticket.Pagos)
                    hoja.Texto($"Pago con {p.Medio}: ${p.Importe:N2}");
            else
                hoja.Texto($"Método de Pago: {ticket.MetodoPago}");
            if (!string.IsNullOrEmpty(ticket.Usuario))
                hoja.Texto($"Atendió: {ticket.Usuario}");
            hoja.Libros(ticket.Detalles);
            hoja.Totales(Desglose(ticket), $"TOTAL: ${ticket.Total:N2}", Pago(ticket));

            if (ticket.Devoluciones.Count > 0)
            {
                foreach (var d in ticket.Devoluciones)
                    hoja.Texto($"Devolución {d.Comprobante} {d.Fecha:dd/MM/yyyy}: -${d.Total:N2}");
                hoja.Renglon();
            }
            hoja.Centrado("Gracias por su compra");
            return hoja.Lineas;
        }

        public static IReadOnlyList<LineaTicket> Componer(TicketDevolucionDTO ticket, int anchoCaracteres)
        {
            var hoja = new Hoja(anchoCaracteres);
            hoja.Encabezado(ticket.Anulada, ticket.FechaAnulacion, ticket.MotivoAnulacion);
            hoja.Centrado("DEVOLUCIÓN", EstiloLinea.Titulo);
            hoja.Renglon();

            hoja.Texto($"Comprobante: {ticket.Comprobante}");
            hoja.Texto($"Venta: {ticket.ComprobanteVenta}");
            hoja.Texto($"Fecha: {ticket.Fecha:dd/MM/yyyy HH:mm}");
            hoja.Texto($"Cliente: {ticket.Cliente}");
            if (ticket.Reintegros.Count > 1)
                foreach (var r in ticket.Reintegros)
                    hoja.Texto($"Se devuelve por {r.Medio}: ${r.Importe:N2}");
            else
                hoja.Texto($"Se devuelve por: {ticket.Reintegros.FirstOrDefault()?.Medio ?? ticket.MedioPago}");
            hoja.Texto($"Atendió: {ticket.Usuario}");
            hoja.Texto($"Motivo: {ticket.Motivo}");
            hoja.Libros(ticket.Detalles);
            hoja.Totales(Desglose(ticket), $"TOTAL DEVUELTO: ${ticket.Total:N2}", []);
            return hoja.Lineas;
        }

        public static IReadOnlyList<LineaTicket> Componer(ReciboCobroDTO recibo, int anchoCaracteres)
        {
            var hoja = new Hoja(anchoCaracteres);
            hoja.Encabezado(recibo.Anulado, recibo.FechaAnulacion, recibo.MotivoAnulacion);
            hoja.Centrado("RECIBO", EstiloLinea.Titulo);
            hoja.Renglon();

            hoja.Texto($"Recibo: {recibo.Comprobante}");
            hoja.Texto($"Fecha: {recibo.Fecha:dd/MM/yyyy HH:mm}");
            hoja.Texto($"Cliente: {recibo.Cliente}");
            hoja.Texto("Concepto: pago de cuenta corriente");
            hoja.Texto($"Pagó con: {recibo.MedioPago}");
            hoja.Texto($"Atendió: {recibo.Usuario}");
            if (recibo.Observacion != null)
                hoja.Texto($"Observación: {recibo.Observacion}");
            hoja.Totales([], $"TOTAL PAGADO: ${recibo.Importe:N2}", [$"Queda debiendo: ${recibo.SaldoPosterior:N2}"]);
            return hoja.Lineas;
        }

        /// <summary>Los renglones de un comprobante a medida que se arma: lo que comparten la venta y la devolución.</summary>
        private sealed class Hoja
        {
            private static readonly LineaTicket vacia = new("");
            private readonly List<LineaTicket> lineas = new();
            private readonly int ancho;
            private readonly LineaTicket doble, simple;

            public Hoja(int anchoCaracteres)
            {
                ancho = Math.Max(1, anchoCaracteres);
                doble = new LineaTicket(new string('=', ancho));
                simple = new LineaTicket(new string('-', ancho));
            }

            public IReadOnlyList<LineaTicket> Lineas => lineas;

            public void Renglon() => lineas.Add(vacia);

            public void Texto(string texto) => lineas.AddRange(Partir(texto, ancho).Select(t => new LineaTicket(t)));

            public void Centrado(string texto, EstiloLinea estilo = EstiloLinea.Normal) =>
                lineas.AddRange(Partir(texto, ancho).Select(t => new LineaTicket(t, estilo, Centrada: true)));

            /// <summary>Renglones que no se separan entre páginas.</summary>
            private void Bloque(IEnumerable<LineaTicket> bloque)
            {
                var b = bloque.ToList();
                lineas.AddRange(b.Select((l, i) => l with { UnirConSiguiente = i < b.Count - 1 }));
            }

            public void Encabezado(bool anulada, DateTime? fechaAnulacion, string? motivoAnulacion)
            {
                lineas.AddRange([doble, vacia]);
                Centrado("LIBRERIA SCRIPTUM", EstiloLinea.Titulo);
                lineas.AddRange([vacia, doble, vacia]);
                if (!anulada) return;

                Centrado("COMPROBANTE ANULADO", EstiloLinea.Anulado);
                Renglon();
                Texto($"Anulada el {fechaAnulacion:dd/MM/yyyy HH:mm}");
                Texto($"Motivo: {motivoAnulacion}");
                Renglon();
            }

            public void Libros(IEnumerable<DetalleTicketDTO> detalles)
            {
                lineas.AddRange([vacia, simple]);
                foreach (var item in detalles)
                {
                    var importe = $"{item.Cantidad} x ${item.PrecioUnitario:N2} = ${item.Subtotal:N2}";
                    const int sangria = 3;
                    Bloque(Partir(item.Libro, ancho).Select(t => new LineaTicket(t))
                        .Concat(ancho > sangria * 2
                            ? Partir(importe, ancho - sangria).Select(t => new LineaTicket(new string(' ', sangria) + t))
                            : Partir(importe, ancho).Select(t => new LineaTicket(t))));
                    Renglon();
                }
            }

            public void Totales(IEnumerable<string> desglose, string total, IEnumerable<string> pago)
            {
                Bloque(new[] { simple }
                    .Concat(desglose.SelectMany(t => Partir(t, ancho)).Select(t => new LineaTicket(t)))
                    .Concat(Partir(total, ancho).Select(t => new LineaTicket(t, EstiloLinea.Total)))
                    .Concat(pago.SelectMany(t => Partir(t, ancho)).Select(t => new LineaTicket(t))));
                lineas.AddRange([simple, vacia]);
            }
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

        /// <summary>Valor de lista y la parte de los descuentos y recargos de la venta, si los hubo.</summary>
        private static IEnumerable<string> Desglose(TicketDevolucionDTO t)
        {
            if (t.Ajuste != 0)
            {
                yield return $"Subtotal: ${t.Subtotal:N2}";
                yield return t.Ajuste < 0
                    ? $"Descuentos de la venta: -${-t.Ajuste:N2}"
                    : $"Recargos de la venta: +${t.Ajuste:N2}";
            }
            if (t.IVA > 0)
                yield return $"IVA incluido: ${t.IVA:N2}";
        }

        /// <summary>Monto recibido y vuelto (sólo cuando el cliente entregó más que el total).</summary>
        private static IEnumerable<string> Pago(TicketVentaDTO t)
        {
            if (t.Vuelto <= 0) yield break;
            yield return $"{(t.Pagos.Count > 1 ? "Recibido en efectivo" : "Recibido")}: ${t.Recibido:N2}";
            yield return $"Vuelto: ${t.Vuelto:N2}";
        }
    }
}
