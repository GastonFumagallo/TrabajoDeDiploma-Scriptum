namespace Controladora.MetodoPagoStrategy
{
    /// <summary>
    /// Patrón Strategy — interfaz común de las estrategias de cobro por medio de pago.
    /// Estrategias concretas: <see cref="EfectivoStrategy"/>, <see cref="DebitoStrategy"/>,
    /// <see cref="CreditoStrategy"/>, <see cref="TransferenciaStrategy"/> y <see cref="OtroMedioStrategy"/>.
    /// Contexto: <see cref="Controladora.CalculadoraVenta"/>, que la usa sin saber cuál es la concreta;
    /// la elige <see cref="MetodoPagoStrategyFactory.Obtener"/> según el tipo del medio de pago.
    /// </summary>
    public interface IMetodoPagoStrategy
    {
        /// <summary>Total a cobrar con el ajuste del medio de pago aplicado sobre el subtotal recibido.</summary>
        decimal CalcularTotal(decimal subtotal);

        /// <summary>Inversa de <see cref="CalcularTotal"/>: qué parte de la compra se cancela cobrando ese importe.</summary>
        decimal CalcularBase(decimal importe);

        /// <summary>true si el cliente puede entregar más que el total y recibir vuelto.</summary>
        bool AdmiteVuelto { get; }
    }
}
