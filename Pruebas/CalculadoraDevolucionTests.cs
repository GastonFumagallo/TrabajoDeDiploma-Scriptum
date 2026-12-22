using Controladora;
using Xunit;

namespace Pruebas
{
    /// <summary>Cuánto se reintegra al devolver parte de una venta (<see cref="CalculadoraDevolucion"/>).</summary>
    public class CalculadoraDevolucionTests
    {
        private static CalculoDevolucion Calcular(VentaCobrada venta, DevueltoPrevio previo, params LineaADevolver[] lineas) =>
            CalculadoraDevolucion.Calcular(venta, previo, lineas);

        [Fact(DisplayName = "El descuento de la venta se reparte: por un libro de $ 18.000 se devuelven $ 16.200")]
        public void DescuentoProporcional()
        {
            var c = Calcular(new(48_000m, 43_200m, 0m), DevueltoPrevio.Nada, new LineaADevolver(1, 18_000m, 1));
            Assert.Equal((18_000m, 16_200m, -1_800m), (c.Subtotal, c.Total, c.Ajuste));
        }

        [Fact(DisplayName = "El recargo del medio de pago también se devuelve")]
        public void RecargoProporcional()
        {
            var c = Calcular(new(10_000m, 11_000m, 0m), DevueltoPrevio.Nada, new LineaADevolver(1, 5_000m, 1));
            Assert.Equal((5_500m, 500m), (c.Total, c.Ajuste));
        }

        [Fact(DisplayName = "Tres libros devueltos de a uno suman exactamente lo cobrado")]
        public void TresDeAUno_SumanElTotal()
        {
            var venta = new VentaCobrada(12_000m, 10_000m, 0m);
            var previo = DevueltoPrevio.Nada;
            var importes = new List<decimal>();
            for (int i = 0; i < 3; i++)
            {
                var c = Calcular(venta, previo, new LineaADevolver(1, 4_000m, 1));
                importes.Add(c.Total);
                previo = new(previo.ValorLista + c.Subtotal, previo.Total + c.Total, 0m);
            }
            Assert.Equal(new[] { 3_333.33m, 3_333.34m, 3_333.33m }, importes);
        }

        [Fact(DisplayName = "Devolver todo junto da el total y el IVA exactos")]
        public void DevolverTodoJunto_DaElTotalYElIva()
        {
            var c = Calcular(new(12_000m, 10_000m, 1_735.54m), DevueltoPrevio.Nada, new LineaADevolver(1, 4_000m, 3));
            Assert.Equal((10_000m, 1_735.54m), (c.Total, c.IVA));
        }

        [Fact(DisplayName = "Los importes de cada línea suman el total")]
        public void LosImportesPorLineaSumanElTotal()
        {
            var c = Calcular(new(7_777m, 6_543.21m, 0m), DevueltoPrevio.Nada,
                new LineaADevolver(3, 3_333m, 1), new LineaADevolver(1, 1_111m, 1), new LineaADevolver(2, 1_111m, 1));
            Assert.Equal(new[] { 1, 2, 3 }, c.Importes.Keys.Order());
            Assert.Equal(c.Total, c.Importes.Values.Sum());
            Assert.Equal(4_673.72m, c.Total);   // 6.543,21 × 5.555 / 7.777
        }

        [Fact(DisplayName = "Una venta de valor cero no reintegra nada")]
        public void SubtotalCero_DaCero()
        {
            var c = Calcular(new(0m, 0m, 0m), DevueltoPrevio.Nada, new LineaADevolver(1, 0m, 1));
            Assert.Equal((0m, 0m), (c.Total, c.Importes[1]));
        }

        [Fact(DisplayName = "Después de anular devoluciones, el tope se conserva")]
        public void ConservaElTope_TrasAnularUna()
        {
            var c = Calcular(new(12_000m, 10_000m, 0m), new(4_000m, 3_333.34m, 0m), new LineaADevolver(1, 4_000m, 2));
            Assert.Equal(6_666.66m, c.Total);
        }

        [Fact(DisplayName = "El reintegro nunca es negativo")]
        public void NuncaDaNegativo()
        {
            var c = Calcular(new(5m, 0.01m, 0m), new(1m, 0.01m, 0m), new LineaADevolver(1, 1m, 1));
            Assert.Equal(0m, c.Total);
        }

        [Fact(DisplayName = "Devolviendo y anulando al azar nunca se supera lo cobrado, y devolver todo lo iguala")]
        public void SecuenciasAlAzar_NuncaSuperanElTotal()
        {
            var azar = new Random(1);
            for (int n = 0; n < 1_000; n++)
            {
                decimal precio = azar.Next(1, 500_000) / 100m;
                int vendidos = azar.Next(1, 8), pendientes = vendidos;
                decimal subtotal = precio * vendidos;
                var venta = new VentaCobrada(subtotal, Math.Round(subtotal * azar.Next(50, 151) / 100m, 2), 0m);
                var vigentes = new List<(int Cantidad, CalculoDevolucion Calculo)>();

                void Devolver(int cantidad)
                {
                    var previo = new DevueltoPrevio(vigentes.Sum(v => v.Calculo.Subtotal), vigentes.Sum(v => v.Calculo.Total), 0m);
                    vigentes.Add((cantidad, Calcular(venta, previo, new LineaADevolver(1, precio, cantidad))));
                    pendientes -= cantidad;
                    Assert.True(vigentes[^1].Calculo.Total >= 0);
                    Assert.True(vigentes.Sum(v => v.Calculo.Total) <= venta.Total);
                }

                for (int paso = 0; paso < 10; paso++)
                {
                    if (pendientes > 0 && azar.Next(3) > 0)
                        Devolver(azar.Next(1, pendientes + 1));
                    else if (vigentes.Count > 0)
                    {
                        int i = azar.Next(vigentes.Count);
                        pendientes += vigentes[i].Cantidad;
                        vigentes.RemoveAt(i);
                    }
                }
                if (pendientes > 0) Devolver(pendientes);
                Assert.Equal(venta.Total, vigentes.Sum(v => v.Calculo.Total));
            }
        }

        private static PagoCobrado P(int id, decimal monto, decimal reintegrado) => new(id, monto, reintegrado);

        private static (decimal, decimal) Reparto(PagoCobrado uno, PagoCobrado dos, decimal total)
        {
            var reparto = CalculadoraDevolucion.Repartir([uno, dos], total);
            return (reparto[uno.PagoId], reparto[dos.PagoId]);
        }

        [Fact(DisplayName = "Lo que se devuelve se reparte en proporción a lo cobrado con cada medio")]
        public void Repartir_EnProporcion()
        {
            Assert.Equal((10_000m, 22_000m), Reparto(P(1, 20_000m, 0m), P(2, 44_000m, 0m), 32_000m));
            Assert.Equal((10_000m, 22_000m), Reparto(P(1, 20_000m, 10_000m), P(2, 44_000m, 22_000m), 32_000m));
            Assert.Equal((0m, 0.01m), Reparto(P(1, 0.01m, 0.01m), P(2, 0.02m, 0m), 0.01m));
            Assert.Equal((0m, 0m), Reparto(P(1, 20_000m, 0m), P(2, 44_000m, 0m), 0m));
        }

        [Fact(DisplayName = "Con un solo pago, todo se devuelve por ese medio")]
        public void Repartir_UnSoloPago() =>
            Assert.Equal(32_000m, CalculadoraDevolucion.Repartir([P(1, 64_000m, 0m)], 32_000m)[1]);

        [Fact(DisplayName = "Repartiendo y anulando al azar, ningún medio devuelve más de lo que cobró")]
        public void Repartir_SecuenciasAlAzar_RespetanLosTopes()
        {
            var azar = new Random(7);
            for (int n = 0; n < 2_000; n++)
            {
                decimal[] montos = { azar.Next(1, 50_001) / 100m, azar.Next(1, 50_001) / 100m };
                var vigentes = new List<(decimal Uno, decimal Dos)>();
                decimal Pendiente() => montos.Sum() - vigentes.Sum(v => v.Uno + v.Dos);

                void Devolver(decimal total)
                {
                    var r = Reparto(P(1, montos[0], vigentes.Sum(v => v.Uno)), P(2, montos[1], vigentes.Sum(v => v.Dos)), total);
                    vigentes.Add(r);
                    Assert.Equal(total, r.Item1 + r.Item2);
                    Assert.True(r.Item1 >= 0 && r.Item2 >= 0);
                    Assert.True(vigentes.Sum(v => v.Uno) <= montos[0] && vigentes.Sum(v => v.Dos) <= montos[1]);
                }

                for (int paso = 0; paso < 6; paso++)
                {
                    if (Pendiente() > 0 && azar.Next(3) > 0)
                        Devolver(azar.Next(1, (int)(Pendiente() * 100) + 1) / 100m);
                    else if (vigentes.Count > 0)
                        vigentes.RemoveAt(azar.Next(vigentes.Count));
                }
                Devolver(Pendiente());
                Assert.Equal((montos[0], montos[1]), (vigentes.Sum(v => v.Uno), vigentes.Sum(v => v.Dos)));
            }
        }
    }
}
