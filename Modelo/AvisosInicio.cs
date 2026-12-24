namespace Modelo
{
    /// <summary>Parte de Inventario que abre cada aviso del inicio, ya filtrada.</summary>
    public enum DestinoInventario
    {
        FaltaPedir,
        OrdenesAtrasadas,
        Borradores,
        DevolucionesPendientes,
        CuentasProveedor,
    }

    public sealed record AvisoInicio(DestinoInventario Destino, string Texto);

    /// <summary>Lo que la reposición tiene pendiente. En cero no hay nada que avisar.</summary>
    public sealed record PendientesReposicion
    {
        /// <summary>Libros en el punto de reposición o por debajo, con unidades que todavía no se pidieron.</summary>
        public int ParaPedir { get; init; }
        /// <summary>De los libros para pedir, los que no tienen stock.</summary>
        public int SinStock { get; init; }
        public int Atrasadas { get; init; }
        /// <summary>Días de atraso de la orden más vieja.</summary>
        public int DiasDeAtraso { get; init; }
        public int Borradores { get; init; }
        /// <summary>Devoluciones que el proveedor todavía no respondió.</summary>
        public int Devoluciones { get; init; }
        public int FacturasVencidas { get; init; }
        /// <summary>Lo que falta pagar de las facturas vencidas.</summary>
        public decimal MontoVencido { get; init; }
        /// <summary>Facturas sin pagar que vencen desde hoy hasta dentro de <see cref="DiasPorVencer"/> días.</summary>
        public int FacturasPorVencer { get; init; }
        public decimal MontoPorVencer { get; init; }

        public const int DiasPorVencer = 7;

        /// <summary>Un aviso por cada cosa pendiente, siempre en el mismo orden.</summary>
        public IReadOnlyList<AvisoInicio> Avisos()
        {
            var avisos = new List<AvisoInicio>();
            if (ParaPedir > 0)
                avisos.Add(new(DestinoInventario.FaltaPedir, (ParaPedir == 1 ? "1 libro" : $"{ParaPedir} libros") + " para pedir" +
                    (SinStock == 0 ? "" : SinStock < ParaPedir ? $", {SinStock} sin stock" : ParaPedir == 1 ? ", sin stock" : ", todos sin stock")));
            if (Atrasadas > 0)
                avisos.Add(new(DestinoInventario.OrdenesAtrasadas,
                    (Atrasadas == 1 ? "1 orden atrasada, desde hace " : $"{Atrasadas} órdenes atrasadas, la más vieja desde hace ") +
                    (DiasDeAtraso == 1 ? "1 día" : $"{DiasDeAtraso} días")));
            if (Borradores > 0)
                avisos.Add(new(DestinoInventario.Borradores, (Borradores == 1 ? "1 borrador" : $"{Borradores} borradores") + " de orden sin enviar"));
            if (Devoluciones > 0)
                avisos.Add(new(DestinoInventario.DevolucionesPendientes,
                    (Devoluciones == 1 ? "1 devolución" : $"{Devoluciones} devoluciones") + " sin respuesta del proveedor"));
            if (FacturasVencidas > 0)
                avisos.Add(new(DestinoInventario.CuentasProveedor,
                    (FacturasVencidas == 1 ? "1 factura de proveedor vencida" : $"{FacturasVencidas} facturas de proveedores vencidas") +
                    $": faltan pagar {MontoVencido:C2}"));
            if (FacturasPorVencer > 0)
                avisos.Add(new(DestinoInventario.CuentasProveedor,
                    (FacturasPorVencer == 1 ? "1 factura de proveedor vence" : $"{FacturasPorVencer} facturas de proveedores vencen") +
                    $" en los próximos {DiasPorVencer} días: {MontoPorVencer:C2}"));
            return avisos;
        }
    }
}
