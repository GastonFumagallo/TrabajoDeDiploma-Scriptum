namespace Modelo
{
    /// <summary>Cuánto se devuelve de un detalle de la venta. <paramref name="Cantidad"/> incluye los dañados.</summary>
    public sealed record ItemDevolucion(int DetalleId, int Cantidad, int Danados);

    /// <summary>
    /// Lo que la pantalla manda para registrar. La caja y el importe son los que vio el usuario: si cambiaron, se rechaza.
    /// </summary>
    public sealed record SolicitudDevolucion(int VentaId, int CajaId, IReadOnlyList<ItemDevolucion> Items, string Motivo, decimal TotalEsperado);

    /// <summary>Un libro de la venta en la pantalla de devolución.</summary>
    public sealed record LineaDevolvibleDTO(int DetalleId, string Libro, decimal PrecioUnitario, int Vendidos, int YaDevueltos)
    {
        public int Pendientes => Vendidos - YaDevueltos;
    }

    /// <summary>Un pago de la venta y lo que ya se reintegró de él.</summary>
    public sealed record PagoDevolvibleDTO(int PagoId, string Medio, bool EsEfectivo, decimal Monto, decimal Reintegrado,
        bool EsCuentaCorriente = false);

    /// <summary>
    /// Lo que se devuelve por uno de los medios de la venta. Con cuenta corriente no se entrega dinero: baja la deuda.
    /// </summary>
    public sealed record ReintegroDTO(int PagoId, string Medio, bool EsEfectivo, decimal Monto, bool EsCuentaCorriente = false);

    /// <summary><paramref name="Reintegros"/>: uno por medio, sólo los mayores a cero.</summary>
    public sealed record ResultadoDevolucion(int DevolucionId, decimal Total, IReadOnlyList<ReintegroDTO> Reintegros, int CajaId)
    {
        public string Comprobante => Devolucion.FormatearComprobante(DevolucionId);
    }

    /// <summary>Una devolución en el detalle de la venta.</summary>
    public sealed class DevolucionListadoDTO
    {
        public int Id { get; init; }
        public string Comprobante => Devolucion.FormatearComprobante(Id);
        public DateTime Fecha { get; init; }
        /// <summary>"1 × Rayuela, 2 × Ficciones".</summary>
        public string Libros { get; init; } = "";
        public int Unidades { get; init; }
        /// <summary>De las <see cref="Unidades"/>, las que no volvieron al stock.</summary>
        public int Danados { get; init; }
        public decimal Total { get; init; }
        public string Usuario { get; init; } = "";
        public string Motivo { get; init; } = "";
        public bool Anulada { get; init; }
        public string? MotivoAnulacion { get; init; }
        /// <summary>No está anulada y su caja sigue abierta.</summary>
        public bool PuedeAnularse { get; init; }
    }
}
