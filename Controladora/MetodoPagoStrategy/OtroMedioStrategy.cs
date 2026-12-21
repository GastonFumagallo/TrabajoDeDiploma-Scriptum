namespace Controladora.MetodoPagoStrategy
{
    /// <summary>Billeteras virtuales y otros medios: se cobra el total exacto.</summary>
    public class OtroMedioStrategy(decimal porcentaje) : AjustePorcentualStrategy(porcentaje);
}
