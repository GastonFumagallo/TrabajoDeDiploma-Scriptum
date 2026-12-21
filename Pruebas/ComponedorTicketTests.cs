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
            NumeroVenta = 7, Fecha = new DateTime(2026, 12, 21, 10, 30, 0), Cliente = "Ana Pérez", MetodoPago = "Efectivo",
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

        [Fact(DisplayName = "Incluye quién atendió")]
        public void IncluyeAtendio() => Assert.Contains(Componer(TicketDe(1)), l => l.Texto == "Atendió: cajero");
    }
}
