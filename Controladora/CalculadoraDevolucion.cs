namespace Controladora
{
    /// <summary>Importes de la venta que se reparten entre lo que se devuelve.</summary>
    public sealed record VentaCobrada(decimal Subtotal, decimal Total, decimal IVA);

    /// <summary>Lo que ya se devolvió de la venta, sin contar las devoluciones anuladas.</summary>
    public sealed record DevueltoPrevio(decimal ValorLista, decimal Total, decimal IVA)
    {
        public static DevueltoPrevio Nada { get; } = new(0m, 0m, 0m);
    }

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

        private static decimal Proporcion(decimal importe, decimal valor, decimal subtotal) =>
            subtotal == 0 ? 0m : Math.Round(importe * valor / subtotal, 2, MidpointRounding.AwayFromZero);
    }
}
