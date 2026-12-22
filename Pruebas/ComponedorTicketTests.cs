using Controladora;
using Modelo;
using Xunit;

namespace Pruebas
{
    public class ComponedorTicketTests
    {
        private const int Ancho = 40;

        private static TicketVentaDTO Ticket(params string[] titulos) => new()
        {
            NumeroVenta = 7, Fecha = new DateTime(2026, 12, 21, 10, 30, 0), Cliente = "Ana Pérez", Pagos = [new("Efectivo", 900m)],
            Usuario = "cajero", Subtotal = 1_000m, Descuento = 100m, Total = 900m, Recibido = 1_000m, Vuelto = 100m,
            Detalles = titulos.Select(t => new DetalleTicketDTO { Libro = t, Cantidad = 1, PrecioUnitario = 10m, Subtotal = 10m }).ToList(),
        };

        private static TicketVentaDTO TicketDe(int libros) =>
            Ticket(Enumerable.Range(1, libros).Select(i => $"Libro número {i:000}").ToArray());

        private static IReadOnlyList<LineaTicket> Componer(TicketVentaDTO t) => ComponedorTicket.Componer(t, Ancho);

        [Fact(DisplayName = "Sesenta libros: la unión de las páginas es el ticket completo, en orden")]
        public void SesentaLibros_NoPierdeNinguno()
        {
            var lineas = Componer(TicketDe(60));
            Assert.Equal(60, lineas.Count(l => l.Texto.StartsWith("Libro número")));
            var paginas = ComponedorTicket.Paginar(lineas, 40);
            Assert.True(paginas.Count > 1);
            Assert.Equal(lineas, paginas.SelectMany(p => p));
        }

        [Theory(DisplayName = "Ninguna página supera el máximo ni queda vacía")]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(13)]
        [InlineData(40)]
        public void NingunaPaginaSuperaElMaximo(int maximo)
        {
            var lineas = Componer(Ticket([new string('x', 200), .. Enumerable.Repeat("Rayuela", 30)]));
            var paginas = ComponedorTicket.Paginar(lineas, maximo);
            Assert.All(paginas, p => Assert.InRange(p.Count, 1, maximo));
            Assert.Equal(lineas, paginas.SelectMany(p => p));
        }

        [Fact(DisplayName = "El total no se separa del pago")]
        public void ElTotalNoSeSeparaDelPago()
        {
            for (int libros = 1; libros <= 12; libros++)
                for (int maximo = 10; maximo <= 40; maximo++)
                {
                    var paginas = ComponedorTicket.Paginar(Componer(TicketDe(libros)), maximo);
                    var delTotal = paginas.Single(p => p.Any(l => l.Texto.StartsWith("TOTAL")));
                    Assert.Contains(delTotal, l => l.Texto.StartsWith("Recibido"));
                    Assert.Contains(delTotal, l => l.Texto.StartsWith("Vuelto"));
                }
        }

        [Fact(DisplayName = "Un libro no queda con el título en una página y el precio en otra")]
        public void ElLibroNoSeSeparaDeSuPrecio()
        {
            for (int maximo = 10; maximo <= 40; maximo++)
                Assert.All(ComponedorTicket.Paginar(Componer(TicketDe(30)), maximo),
                    p => Assert.False(p[^1].Texto.StartsWith("Libro número")));
        }

        [Fact(DisplayName = "Un título largo baja de renglón sin perder texto")]
        public void TituloLargo_BajaDeRenglon()
        {
            var titulo = string.Join(' ', Enumerable.Repeat("palabra12", 10));   // 99 caracteres
            var lineas = Componer(Ticket(titulo));
            Assert.All(lineas, l => Assert.True(l.Texto.Length <= Ancho, l.Texto));
            Assert.Contains(titulo, string.Join(' ', lineas.Select(l => l.Texto)));
        }

        [Fact(DisplayName = "Una palabra larguísima sin espacios se parte")]
        public void PalabraLarguisimaSinEspacios_SeParte() =>
            Assert.Equal(5, Componer(Ticket(new string('x', 200))).Count(l => l.Texto == new string('x', Ancho)));

        [Fact(DisplayName = "Un ticket corto entra en una página")]
        public void TicketCorto_UnaPagina() => Assert.Single(ComponedorTicket.Paginar(Componer(TicketDe(1)), 40));

        [Fact(DisplayName = "Anulado: muestra el aviso y el motivo completo")]
        public void Anulado_MuestraMotivo()
        {
            var t = TicketDe(1);
            t.Anulada = true;
            t.FechaAnulacion = t.Fecha;
            t.MotivoAnulacion = "El cliente devolvió el libro porque ya lo tenía en su casa";
            var lineas = Componer(t);
            Assert.Contains(lineas, l => l is { Texto: "COMPROBANTE ANULADO", Estilo: EstiloLinea.Anulado });
            Assert.Contains("Motivo: " + t.MotivoAnulacion, string.Join(' ', lineas.Select(l => l.Texto)));
        }

        private static TicketDevolucionDTO Devolucion() => new()
        {
            Comprobante = "DV-000007", ComprobanteVenta = "TK-000123", Fecha = new DateTime(2026, 12, 21, 10, 30, 0),
            Cliente = "Ana Pérez", MedioPago = "Efectivo", Usuario = "cajero", Motivo = "Ya lo tenía",
            Subtotal = 18_000m, Ajuste = -1_800m, Total = 16_200m,
            Detalles = [new DetalleTicketDTO { Libro = "Rayuela", Cantidad = 1, PrecioUnitario = 18_000m, Subtotal = 18_000m }],
        };

        [Fact(DisplayName = "El ticket de venta muestra sus devoluciones al pie")]
        public void ElTicketDeVentaMuestraLasDevolucionesAlPie()
        {
            var t = TicketDe(1);
            t.Devoluciones.Add(new("DV-000007", new DateTime(2026, 12, 21), 10_000m));
            string texto = string.Join(' ', ComponedorTicket.Componer(t, 60).Select(l => l.Texto));
            Assert.Contains($"Devolución DV-000007 21/12/2026: -${10_000m:N2}", texto);
            Assert.True(texto.IndexOf("Devolución") > texto.IndexOf("TOTAL"));
        }

        [Fact(DisplayName = "Con dos medios, el ticket de venta detalla cuánto se pagó con cada uno")]
        public void ElTicketDeVentaDetallaLosMedios()
        {
            var t = TicketDe(1);
            Assert.Contains(Componer(t), l => l.Texto == "Método de Pago: Efectivo");
            t.Pagos = [new("Efectivo", 200m), new("Tarjeta de crédito", 700m)];
            var textos = ComponedorTicket.Componer(t, 60).Select(l => l.Texto).ToList();
            Assert.Contains($"Pago con Efectivo: ${200m:N2}", textos);
            Assert.Contains($"Pago con Tarjeta de crédito: ${700m:N2}", textos);
            Assert.DoesNotContain(textos, l => l.StartsWith("Método de Pago"));
            Assert.Contains($"Recibido en efectivo: ${1_000m:N2}", textos);
        }

        [Fact(DisplayName = "La devolución dice cuánto se devuelve por cada medio; con uno solo, sin importe")]
        public void LaDevolucionDetallaLosMedios()
        {
            var t = Devolucion();
            Assert.Contains(Componedor(), l => l == "Se devuelve por: Efectivo");
            t.Reintegros = [new("Efectivo", 6_200m), new("Tarjeta de crédito", 10_000m)];
            Assert.Contains(Componedor(), l => l == $"Se devuelve por Efectivo: ${6_200m:N2}");
            Assert.Contains(Componedor(), l => l == $"Se devuelve por Tarjeta de crédito: ${10_000m:N2}");
            t.Reintegros = [new("Tarjeta de crédito", 0.01m)];   // por el redondeo pudo tocarle todo a un medio
            Assert.Contains(Componedor(), l => l == "Se devuelve por: Tarjeta de crédito");

            IEnumerable<string> Componedor() => ComponedorTicket.Componer(t, 60).Select(l => l.Texto);
        }

        [Fact(DisplayName = "Sin devoluciones, el ticket de venta no las menciona")]
        public void SinDevoluciones_ElTicketNoCambia() =>
            Assert.DoesNotContain(Componer(TicketDe(1)), l => l.Texto.Contains("Devoluci"));

        [Fact(DisplayName = "El ticket de devolución menciona la venta y el total devuelto")]
        public void ElTicketDeDevolucionMencionaLaVenta()
        {
            var textos = ComponedorTicket.Componer(Devolucion(), Ancho).Select(l => l.Texto).ToList();
            foreach (var esperado in new[] { "DEVOLUCIÓN", "Venta: TK-000123", "Motivo: Ya lo tenía", "Rayuela",
                         $"Subtotal: ${18_000m:N2}", $"TOTAL DEVUELTO: ${16_200m:N2}" })
                Assert.Contains(esperado, textos);
            Assert.Contains(textos, l => l.Contains("DV-000007"));
            Assert.Contains(textos, l => l.EndsWith($"-${1_800m:N2}"));
            Assert.DoesNotContain(textos, l => l.Contains("ANULAD"));
            Assert.All(textos, l => Assert.True(l.Length <= Ancho, l));
        }

        [Fact(DisplayName = "El ticket de una devolución anulada lo indica")]
        public void ElTicketDeDevolucionAnuladaLoIndica()
        {
            var d = Devolucion();
            d.Anulada = true;
            d.FechaAnulacion = d.Fecha;
            d.MotivoAnulacion = "Error de carga";
            var lineas = ComponedorTicket.Componer(d, Ancho);
            Assert.Contains(lineas, l => l is { Texto: "COMPROBANTE ANULADO", Estilo: EstiloLinea.Anulado });
            Assert.Contains(lineas, l => l.Texto == "Motivo: Error de carga");
        }

        [Fact(DisplayName = "Incluye quién atendió")]
        public void IncluyeAtendio() => Assert.Contains(Componer(TicketDe(1)), l => l.Texto == "Atendió: cajero");

        [Theory(DisplayName = "Recibo de cobro: importe, medio y lo que queda; anulado, con su motivo")]
        [InlineData(false)]
        [InlineData(true)]
        public void ReciboDeCobro(bool anulado)
        {
            var texto = ComponedorTicket.Componer(new ReciboCobroDTO
            {
                Comprobante = "RC-000007", Fecha = new DateTime(2027, 1, 15, 10, 0, 0), Cliente = "Ana Pérez", MedioPago = "Efectivo",
                Importe = 25_000m, SaldoPosterior = 25_000.5m, Usuario = "cajero", Observacion = "Pagó la hermana",
                Anulado = anulado, FechaAnulacion = new DateTime(2027, 1, 15, 11, 0, 0), MotivoAnulacion = "Error de carga",
            }, 40).Select(l => l.Texto).ToList();

            Assert.Contains("RECIBO", texto);
            Assert.Contains("Recibo: RC-000007", texto);
            Assert.Contains("Cliente: Ana Pérez", texto);
            Assert.Contains("Pagó con: Efectivo", texto);
            Assert.Contains("Observación: Pagó la hermana", texto);
            Assert.Contains($"TOTAL PAGADO: ${25_000m:N2}", texto);
            Assert.Contains($"Queda debiendo: ${25_000.5m:N2}", texto);
            Assert.Equal(anulado, texto.Contains("COMPROBANTE ANULADO"));
            Assert.Equal(anulado, texto.Contains("Motivo: Error de carga"));
        }
    }
}
