namespace Modelo.EstadosOrden
{
    /// <summary>Terminada sin recibir nada. Conserva fecha, usuario y motivo. No admite más operaciones.</summary>
    public sealed class EstadoCancelada : EstadoOrdenBase
    {
        public override string Codigo => EstadoOrden.Cancelada;
        public override string Descripcion => "Cancelada";
    }
}
