namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Transferencia bancaria: se cobra el total exacto.</summary>
    public class TransferenciaStrategy(decimal porcentaje) : AjustePorcentualStrategy(porcentaje);
}
