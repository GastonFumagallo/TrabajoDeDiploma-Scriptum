using System;

namespace Modelo.EstadosOrden
{
    /// <summary>Borrador: se puede editar y todavía no se pidió al proveedor. También se recibe, si se pidió sin emitirla.</summary>
    public sealed class EstadoPendiente : EstadoOrdenBase
    {
        public override string Codigo => EstadoOrden.Pendiente;
        public override string Descripcion => "Pendiente (borrador)";
        public override bool EsActiva => true;
        public override bool PuedeEditar => true;
        public override bool PuedeEmitir => true;
        public override bool PuedeRecibir => true;
        public override bool PuedeCancelar => true;

        public override string? Editar(OrdenReposicion orden) => null;

        public override string? Emitir(OrdenReposicion orden, DateTime ahora, DateTime? fechaPrometida)
        {
            if (fechaPrometida?.Date < ahora.Date) return FechaPasada;
            orden.OR_Estado = EstadoOrden.Solicitada;
            orden.OR_FechaSolicitud = ahora;
            orden.OR_FechaPrometida = orden.OR_FechaPrometidaOriginal = fechaPrometida?.Date;
            return null;
        }

        public override string? Recibir(OrdenReposicion orden, DateTime ahora, string usuario, bool quedaPendiente) =>
            RegistrarEntrega(orden, ahora, usuario, quedaPendiente);

        public override string? Cancelar(OrdenReposicion orden, DateTime ahora, string usuario, string motivo) =>
            PasarACancelada(orden, ahora, usuario, motivo);
    }
}
