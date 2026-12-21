namespace Controladora.MetodoPagoStrategy
{
    /// <summary>
    /// Base de las estrategias: aplica el porcentaje configurado en el medio de pago (positivo = recargo,
    /// negativo = descuento). Las concretas definen las particularidades de cada tipo.
    /// </summary>
    public abstract class AjustePorcentualStrategy(decimal porcentaje) : IMetodoPagoStrategy
    {
        public decimal CalcularTotal(decimal subtotal) => subtotal * (1 + porcentaje / 100m);

        public virtual bool AdmiteVuelto => false;
    }
}
