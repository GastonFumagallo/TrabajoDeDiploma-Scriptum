namespace Modelo.EstadosOrden
{
    /// <summary>Terminada: la mercadería ya entró al stock. Sólo admite anular una entrega, y eso puede reabrirla.</summary>
    public sealed class EstadoRecibida : EstadoOrdenBase
    {
        public override string Codigo => EstadoOrden.Recibida;
        public override string Descripcion => "Recibida";
        public override bool PuedeAnularEntrega => true;

        public override string? AnularEntrega(OrdenReposicion orden, RecepcionOrden? ultimaVigente, bool quedaPendiente) =>
            RecalcularEntregas(orden, ultimaVigente, quedaPendiente);
    }
}
