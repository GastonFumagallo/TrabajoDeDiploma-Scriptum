namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Venta fiada: no entra dinero, sube la deuda del cliente por el importe exacto.</summary>
    public class CuentaCorrienteStrategy(decimal porcentaje) : AjustePorcentualStrategy(porcentaje);
}
