using System;

namespace Modelo.EstadosOrden
{
    /// <summary>
    /// Patrón State — estado abstracto de una <see cref="OrdenReposicion"/> (el contexto, que delega acá sus operaciones).
    /// Por defecto rechaza todo; cada estado concreto redefine sólo lo que permite y decide a qué estado se pasa.
    ///
    /// Las operaciones devuelven null si se hicieron, o el motivo del rechazo (apto para el usuario) sin tocar la orden.
    /// Sólo cambian la orden en memoria: guardar, mover stock y enviar correos es tarea de la capa de negocio.
    /// </summary>
    public abstract class EstadoOrdenBase
    {
        public const int MinimoMotivo = 5;
        public const int MaximoMotivo = 250;

        /// <summary>Texto que se guarda en la base (ver <see cref="EstadoOrden"/>).</summary>
        public abstract string Codigo { get; }
        public abstract string Descripcion { get; }

        /// <summary>true si todavía se espera mercadería de esta orden.</summary>
        public virtual bool EsActiva => false;

        public virtual bool PuedeEditar => false;
        public virtual bool PuedeEmitir => false;
        public virtual bool PuedeRecibir => false;
        public virtual bool PuedeCancelar => false;
        public virtual bool PuedeCerrarConFaltante => false;
        public virtual bool PuedeAnularEntrega => false;

        /// <summary>Permite reemplazar proveedor, ítems y observaciones.</summary>
        public virtual string? Editar(OrdenReposicion orden) => Rechazo("modificar");

        public virtual string? Emitir(OrdenReposicion orden, DateTime ahora) => Rechazo("emitir");

        /// <summary>Deshace la emisión cuando el correo al proveedor no salió.</summary>
        public virtual string? RevertirEmision(OrdenReposicion orden) => Rechazo("volver a borrador");

        /// <param name="quedaPendiente">true si después de esta entrega el proveedor todavía debe libros.</param>
        public virtual string? Recibir(OrdenReposicion orden, DateTime ahora, string usuario, bool quedaPendiente) => Rechazo("recibir");

        public virtual string? Cancelar(OrdenReposicion orden, DateTime ahora, string usuario, string motivo) => Rechazo("cancelar");

        public virtual string? CerrarConFaltante(OrdenReposicion orden, DateTime ahora, string usuario, string motivo) =>
            Rechazo("cerrar con faltante");

        /// <summary>Recalcula la orden después de anular una entrega.</summary>
        /// <param name="ultimaVigente">La última entrega sin anular, o null si no queda ninguna.</param>
        /// <param name="quedaPendiente">true si con las entregas vigentes el proveedor todavía debe libros.</param>
        public virtual string? AnularEntrega(OrdenReposicion orden, RecepcionOrden? ultimaVigente, bool quedaPendiente) =>
            Rechazo("anular una entrega");

        private string Rechazo(string accion) => $"La orden está {Descripcion.ToLower()} y no se puede {accion}.";

        #region Transiciones que comparten varios estados

        protected static string? RegistrarEntrega(OrdenReposicion orden, DateTime ahora, string usuario, bool quedaPendiente)
        {
            orden.OR_Estado = quedaPendiente ? EstadoOrden.RecibidaParcial : EstadoOrden.Recibida;
            orden.OR_FechaRecepcion = ahora;
            orden.OR_UsuarioRecepcion = usuario;
            return null;
        }

        protected static string? RecalcularEntregas(OrdenReposicion orden, RecepcionOrden? ultimaVigente, bool quedaPendiente)
        {
            // Sin entregas vuelve a esperar todo. No a borrador: si había llegado mercadería, ya se había pedido.
            orden.OR_Estado = ultimaVigente == null ? EstadoOrden.Solicitada
                : quedaPendiente ? EstadoOrden.RecibidaParcial : EstadoOrden.Recibida;
            orden.OR_FechaRecepcion = ultimaVigente?.REC_Fecha;
            orden.OR_UsuarioRecepcion = ultimaVigente?.REC_Usuario;
            orden.OR_MotivoCierre = null;
            return null;
        }

        protected static string? PasarACancelada(OrdenReposicion orden, DateTime ahora, string usuario, string? motivo)
        {
            if (!MotivoValido(ref motivo))
                return $"Indique el motivo de la cancelación (al menos {MinimoMotivo} caracteres).";
            orden.OR_Estado = EstadoOrden.Cancelada;
            orden.OR_FechaCancelacion = ahora;
            orden.OR_UsuarioCancelacion = usuario;
            orden.OR_MotivoCancelacion = motivo;
            return null;
        }

        internal static bool MotivoValido(ref string? motivo)
        {
            motivo = motivo?.Trim() ?? string.Empty;
            if (motivo.Length > MaximoMotivo) motivo = motivo[..MaximoMotivo];
            return motivo.Length >= MinimoMotivo;
        }

        #endregion
    }
}
