using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora.MetodoPagoStrategy
{
    /// <summary>
    /// Patrón Strategy — interfaz común de las estrategias de ajuste por medio de pago.
    /// Estrategias concretas: <see cref="EfectivoStrategy"/>, <see cref="DebitoStrategy"/>,
    /// <see cref="CreditoStrategy"/> y <see cref="TransferenciaStrategy"/>.
    /// Contexto: <see cref="Controladora.CalculadoraVenta"/>, que la usa sin saber cuál es la concreta;
    /// la elige <see cref="MetodoPagoStrategyFactory.Obtener"/> según el medio de pago.
    /// </summary>
    public interface IMetodoPagoStrategy
    {
        /// <summary>Total a cobrar con el ajuste del medio de pago aplicado sobre el subtotal recibido.</summary>
        decimal CalcularTotal(decimal subtotal);
    }
}
