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
}
