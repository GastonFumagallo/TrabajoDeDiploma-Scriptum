using Modelo;

namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Elige la estrategia por el tipo del medio de pago (nunca por el nombre) y le pasa su porcentaje.</summary>
    public static class MetodoPagoStrategyFactory
    {
        /// <summary>true si el medio de pago es efectivo (el único que admite monto recibido y vuelto).</summary>
        public static bool EsEfectivo(MetodoPago metodoPago) => metodoPago.MP_Tipo == TipoMedioPago.Efectivo;

        public static IMetodoPagoStrategy Obtener(MetodoPago metodoPago) => metodoPago.MP_Tipo switch
        {
            TipoMedioPago.Efectivo => new EfectivoStrategy(metodoPago.MP_PorcentajeAjuste),
            TipoMedioPago.Debito => new DebitoStrategy(metodoPago.MP_PorcentajeAjuste),
            TipoMedioPago.Credito => new CreditoStrategy(metodoPago.MP_PorcentajeAjuste),
            TipoMedioPago.Transferencia => new TransferenciaStrategy(metodoPago.MP_PorcentajeAjuste),
            TipoMedioPago.CuentaCorriente => new CuentaCorrienteStrategy(metodoPago.MP_PorcentajeAjuste),
            _ => new OtroMedioStrategy(metodoPago.MP_PorcentajeAjuste),
        };
    }
}
