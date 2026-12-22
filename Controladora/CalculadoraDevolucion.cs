namespace Controladora
{
    /// <summary>Importes de la venta que se reparten entre lo que se devuelve.</summary>
    public sealed record VentaCobrada(decimal Subtotal, decimal Total, decimal IVA);

    /// <summary>Lo que ya se devolvió de la venta, sin contar las devoluciones anuladas.</summary>
    public sealed record DevueltoPrevio(decimal ValorLista, decimal Total, decimal IVA)
    {
        public static DevueltoPrevio Nada { get; } = new(0m, 0m, 0m);
    }

    /// <summary>Un pago de la venta y lo que ya se reintegró de él, sin contar las devoluciones anuladas.</summary>
    public sealed record PagoCobrado(int PagoId, decimal Monto, decimal Reintegrado);

    public sealed record LineaADevolver(int DetalleId, decimal PrecioUnitario, int Cantidad);

    /// <summary>Desglose de una devolución. <paramref name="Importes"/>: lo reintegrado por cada detalle de la venta.</summary>
    public sealed record CalculoDevolucion(decimal Subtotal, decimal Total, decimal IVA, IReadOnlyDictionary<int, decimal> Importes)
    {
        /// <summary>Descuentos (negativo) y recargos (positivo) de la venta que corresponden a lo devuelto.</summary>
        public decimal Ajuste => Total - Subtotal;
    }

    /// <summary>
    /// Única fórmula de lo que se reintegra. La usan la pantalla y el servicio, así lo que se ve es lo que se registra.
    /// <code>
    ///   Objetivo  = redondear(Total de la venta × valor de lista devuelto acumulado / Subtotal de la venta)
    ///   Reintegro = máximo(0, Objetivo − ya reintegrado)
    /// </code>
    /// Al redondear el acumulado y no cada devolución, los centavos nunca se suman de más: varias devoluciones no
    /// superan lo cobrado y devolver todo da el total exacto.
    /// </summary>
    public static class CalculadoraDevolucion
    {
        public static CalculoDevolucion Calcular(VentaCobrada venta, DevueltoPrevio previo, IEnumerable<LineaADevolver> lineas)
        {
            decimal valor = previo.ValorLista, total = previo.Total, iva = previo.IVA;
            var importes = new Dictionary<int, decimal>();

            foreach (var linea in lineas.OrderBy(l => l.DetalleId))
            {
                valor += linea.PrecioUnitario * linea.Cantidad;
                decimal importe = Math.Max(0m, Proporcion(venta.Total, valor, venta.Subtotal) - total);
                total += importe;
                iva += Math.Max(0m, Proporcion(venta.IVA, valor, venta.Subtotal) - iva);
                importes.Add(linea.DetalleId, importe);
            }

            return new CalculoDevolucion(valor - previo.ValorLista, total - previo.Total, iva - previo.IVA, importes);
        }

        /// <summary>
        /// Reparte lo que se devuelve entre los pagos de la venta, en proporción a lo cobrado con cada uno. Igual que en
        /// <see cref="Calcular"/>, se redondea el acumulado. Ningún pago reintegra más de lo que cobró, tampoco después de
        /// anular devoluciones, y al devolver todo cada uno queda en su importe exacto.
        /// </summary>
        public static IReadOnlyDictionary<int, decimal> Repartir(IReadOnlyList<PagoCobrado> pagos, decimal total)
        {
            var reparto = new Dictionary<int, decimal>();
            decimal cobrado = pagos.Sum(p => p.Monto), reintegrado = pagos.Sum(p => p.Reintegrado);
            decimal acumulado = reintegrado + total, pendienteSiguientes = cobrado - reintegrado, resto = total;

            foreach (var p in pagos)
            {
                decimal pendiente = p.Monto - p.Reintegrado;
                pendienteSiguientes -= pendiente;
                decimal objetivo = Proporcion(p.Monto, acumulado, cobrado) - p.Reintegrado;
                // Mínimo: lo que los pagos siguientes ya no pueden absorber. Máximo: lo que a éste le queda.
                decimal monto = Math.Clamp(objetivo, Math.Max(0m, resto - pendienteSiguientes), Math.Min(resto, pendiente));
                reparto.Add(p.PagoId, monto);
                resto -= monto;
            }
            return reparto;
        }

        private static decimal Proporcion(decimal importe, decimal valor, decimal subtotal) =>
            subtotal == 0 ? 0m : Math.Round(importe * valor / subtotal, 2, MidpointRounding.AwayFromZero);
    }
}
