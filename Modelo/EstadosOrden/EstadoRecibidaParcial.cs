using System;

namespace Modelo.EstadosOrden
{
    /// <summary>
    /// Llegó una parte y se espera el resto. No se cancela, porque ese stock ya entró: si lo que falta no va a llegar,
    /// se cierra con faltante.
    /// </summary>
    public sealed class EstadoRecibidaParcial : EstadoOrdenBase
    {
        public override string Codigo => EstadoOrden.RecibidaParcial;
        public override string Descripcion => "Recibida parcialmente";
        public override bool EsActiva => true;
        public override bool PuedeRecibir => true;
        public override bool PuedeCerrarConFaltante => true;
        public override bool PuedeAnularEntrega => true;
        public override bool PuedeCambiarFecha => true;

        public override string? Recibir(OrdenReposicion orden, DateTime ahora, string usuario, bool quedaPendiente) =>
            RegistrarEntrega(orden, ahora, usuario, quedaPendiente);

        public override string? CerrarConFaltante(OrdenReposicion orden, DateTime ahora, string usuario, string motivo)
        {
            string? texto = motivo;
            if (!MotivoValido(ref texto))
                return $"Indique por qué no va a llegar lo que falta (al menos {MinimoMotivo} caracteres).";
            orden.OR_MotivoCierre = texto;
            return RegistrarEntrega(orden, ahora, usuario, quedaPendiente: false);
        }

        public override string? AnularEntrega(OrdenReposicion orden, RecepcionOrden? ultimaVigente, bool quedaPendiente) =>
            RecalcularEntregas(orden, ultimaVigente, quedaPendiente);

        public override string? CambiarFechaPrometida(OrdenReposicion orden, DateTime fecha, DateTime ahora, string usuario, string? motivo) =>
            DefinirFechaPrometida(orden, fecha, ahora, usuario, motivo);
    }
}
