namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Tarjeta de crédito: se cobra el total exacto.</summary>
    public class CreditoStrategy(decimal porcentaje) : AjustePorcentualStrategy(porcentaje);
}
