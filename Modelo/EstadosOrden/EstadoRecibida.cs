namespace Modelo.EstadosOrden
{
    /// <summary>Terminada: la mercadería ya entró al stock. No admite más operaciones.</summary>
    public sealed class EstadoRecibida : EstadoOrdenBase
    {
        public override string Codigo => EstadoOrden.Recibida;
        public override string Descripcion => "Recibida";
    }
}
