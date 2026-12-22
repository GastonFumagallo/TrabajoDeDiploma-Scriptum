namespace Modelo
{
    /// <summary>
    /// Situación de la cuenta corriente de un cliente. Saldo positivo: debe. Negativo: tiene saldo a favor, que se usa solo en
    /// su próxima compra fiada.
    /// </summary>
    public sealed record EstadoCuenta(int ClienteId, string Cliente, decimal Limite, decimal Saldo, bool EsConsumidorFinal = false)
    {
        public const string FaltaCliente = "Para vender con cuenta corriente elegí un cliente.";

        public decimal Disponible => Limite - Saldo;

        /// <summary>Para que el vendedor sepa que debe, pague como pague; null si no debe. No impide venderle.</summary>
        public string? AvisoDeuda => Saldo > 0m ? $"Este cliente debe {Saldo:C2}" : null;

        /// <summary>Por qué no se le puede fiar ese importe, o null si se puede. La usan la pantalla y el registro de la venta.</summary>
        public string? MotivoRechazo(decimal importe)
        {
            if (EsConsumidorFinal) return FaltaCliente;
            if (importe <= Disponible) return null;
            return Limite == 0m && Saldo >= 0m
                ? $"{Cliente} no tiene cuenta corriente."
                : $"{Cliente} tiene disponible {Math.Max(0m, Disponible):C2} y se quieren fiar {importe:C2}.";
        }
    }

    /// <summary>Cobro a registrar. <paramref name="SaldoEsperado"/> es el que vio el cajero: si cambió, no se cobra.</summary>
    public sealed record SolicitudCobro(int ClienteId, int CajaId, int MetodoPagoId, decimal Importe, string? Observacion, decimal SaldoEsperado);

    public sealed record ResultadoCobro(int CobroId, decimal Importe, decimal SaldoPosterior)
    {
        public string Comprobante => CobroCuenta.FormatearComprobante(CobroId);
    }

    public enum TipoRenglon { Compra, Devolucion, Cobro }

    /// <summary>Un movimiento de la cuenta. Un cobro anulado se muestra, pero no cambia el saldo.</summary>
    public sealed record RenglonCuenta(DateTime Fecha, TipoRenglon Tipo, int OrigenId, string Comprobante, string Detalle,
        decimal Debe, decimal Pago, decimal Saldo, bool Anulado = false, string? MotivoAnulacion = null, bool PuedeAnular = false);

    public sealed record ResumenCuenta(EstadoCuenta Estado, IReadOnlyList<RenglonCuenta> Renglones);

    public sealed class ReciboCobroDTO
    {
        public string Comprobante { get; init; } = "";
        public DateTime Fecha { get; init; }
        public string Cliente { get; init; } = "";
        public string MedioPago { get; init; } = "";
        public decimal Importe { get; init; }
        /// <summary>Lo que quedó debiendo al cobrarle, no lo que debe hoy.</summary>
        public decimal SaldoPosterior { get; init; }
        public string Usuario { get; init; } = "";
        public string? Observacion { get; init; }
        public bool Anulado { get; init; }
        public DateTime? FechaAnulacion { get; init; }
        public string? MotivoAnulacion { get; init; }
    }
}
