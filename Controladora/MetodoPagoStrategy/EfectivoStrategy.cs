namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Efectivo: el único medio que admite monto recibido y vuelto.</summary>
    public class EfectivoStrategy(decimal porcentaje) : AjustePorcentualStrategy(porcentaje)
    {
        public override bool AdmiteVuelto => true;
    }
}
