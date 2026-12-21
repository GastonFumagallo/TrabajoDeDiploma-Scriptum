namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Tarjeta de débito: se cobra el total exacto.</summary>
    public class DebitoStrategy(decimal porcentaje) : AjustePorcentualStrategy(porcentaje);
}
