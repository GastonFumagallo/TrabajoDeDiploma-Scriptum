using System;

namespace Modelo.EstadosOrden
{
    /// <summary>Pedida al proveedor: los ítems ya no se editan y se espera la mercadería.</summary>
    public sealed class EstadoSolicitada : EstadoOrdenBase
    {
        public override string Codigo => EstadoOrden.Solicitada;
        public override string Descripcion => "Solicitada";
        public override bool EsActiva => true;
        public override bool PuedeRecibir => true;
        public override bool PuedeCancelar => true;
        public override bool PuedeCambiarFecha => true;

        public override string? RevertirEmision(OrdenReposicion orden)
        {
            orden.OR_Estado = EstadoOrden.Pendiente;
            orden.OR_FechaSolicitud = orden.OR_FechaPrometida = orden.OR_FechaPrometidaOriginal = null;
            return null;
        }

        public override string? Recibir(OrdenReposicion orden, DateTime ahora, string usuario, bool quedaPendiente) =>
            RegistrarEntrega(orden, ahora, usuario, quedaPendiente);

        public override string? Cancelar(OrdenReposicion orden, DateTime ahora, string usuario, string motivo) =>
            PasarACancelada(orden, ahora, usuario, motivo);

        public override string? CambiarFechaPrometida(OrdenReposicion orden, DateTime fecha, DateTime ahora, string usuario, string? motivo) =>
            DefinirFechaPrometida(orden, fecha, ahora, usuario, motivo);
    }
}
