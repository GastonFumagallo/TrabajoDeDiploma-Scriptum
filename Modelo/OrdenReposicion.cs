using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Linq.Expressions;
using System.Text;
using Modelo.EstadosOrden;

namespace Modelo
{
    /// <summary>Estados de una orden de reposición. Se guardan como texto para que la base sea legible.</summary>
    public static class EstadoOrden
    {
        /// <summary>Borrador: editable, todavía no se pidió al proveedor.</summary>
        public const string Pendiente = "PENDIENTE";
        /// <summary>Pedida al proveedor (por email u otro medio). Ya no se editan los ítems.</summary>
        public const string Solicitada = "SOLICITADA";
        /// <summary>Llegó una parte y se espera el resto.</summary>
        public const string RecibidaParcial = "RECIBIDA_PARCIAL";
        /// <summary>Terminada: llegó todo, o se cerró con faltante.</summary>
        public const string Recibida = "RECIBIDA";
        public const string Cancelada = "CANCELADA";

        /// <summary>Estados en los que todavía se espera mercadería. Lo usan los filtros SQL de todo el sistema.</summary>
        public static IReadOnlyList<string> Activos { get; } =
            EstadosOrdenFactory.Todos.Where(e => e.EsActiva).Select(e => e.Codigo).ToArray();

        /// <summary>Ya se pidieron y falta que llegue algo: a estas les corre la fecha prometida.</summary>
        public static IReadOnlyList<string> EnEspera { get; } =
            EstadosOrdenFactory.Todos.Where(e => e.PuedeCambiarFecha).Select(e => e.Codigo).ToArray();

        public static bool EsActiva(string estado) => EstadosOrdenFactory.Obtener(estado).EsActiva;

        public static string Descripcion(string estado) => EstadosOrdenFactory.Obtener(estado).Descripcion;
    }

    /// <summary>Cabecera de la orden de compra/reposición a un proveedor.</summary>
    public class OrdenReposicion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int OR_ID { get; set; }

        public int OR_PROV_ID { get; set; }
        public Proveedor OR_Proveedor { get; set; }

        /// <summary>Fecha de emisión (creación de la orden).</summary>
        public DateTime OR_Fecha { get; set; } = DateTime.Now;

        [StringLength(20)]
        public string OR_Estado { get; set; } = EstadoOrden.Pendiente;

        [StringLength(100)]
        public string? OR_Usuario { get; set; }

        [StringLength(500)]
        public string? OR_Observaciones { get; set; }

        public DateTime? OR_FechaSolicitud { get; set; }

        /// <summary>Cuándo debería llegar todo, según lo último que prometió el proveedor (null = no se sabe).</summary>
        [Column(TypeName = "date")]
        public DateTime? OR_FechaPrometida { get; set; }

        /// <summary>La primera fecha prometida. No cambia al reprogramar: con ella se mide si el proveedor cumplió.</summary>
        [Column(TypeName = "date")]
        public DateTime? OR_FechaPrometidaOriginal { get; set; }

        /// <summary>Por qué se reprogramó la última vez.</summary>
        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? OR_MotivoCambioFecha { get; set; }

        [StringLength(100)]
        public string? OR_UsuarioCambioFecha { get; set; }

        /// <summary>Última entrega vigente, o cierre con faltante.</summary>
        public DateTime? OR_FechaRecepcion { get; set; }

        [StringLength(100)]
        public string? OR_UsuarioRecepcion { get; set; }

        public DateTime? OR_FechaCancelacion { get; set; }

        [StringLength(100)]
        public string? OR_UsuarioCancelacion { get; set; }

        [StringLength(250)]
        public string? OR_MotivoCancelacion { get; set; }

        /// <summary>Por qué se cerró sin que llegara todo (null = llegó todo, o sigue abierta).</summary>
        [StringLength(250)]
        public string? OR_MotivoCierre { get; set; }

        /// <summary>Aumenta con cada cambio: detecta que dos personas trabajaron sobre la misma orden.</summary>
        [ConcurrencyCheck]
        public int OR_Version { get; set; }

        public ICollection<DetalleOrdenReposicion> OR_Detalles { get; set; } = new List<DetalleOrdenReposicion>();

        /// <summary>Entregas del proveedor.</summary>
        public ICollection<RecepcionOrden> OR_Recepciones { get; set; } = new List<RecepcionOrden>();

        /// <summary>Correos que salieron hacia el proveedor.</summary>
        public ICollection<EnvioOrden> OR_Envios { get; set; } = new List<EnvioOrden>();

        public static string FormatearNumero(int ordenId) => $"OC-{ordenId:D6}";

        /// <summary>Condición de "atrasada" para las consultas. El día prometido todavía no es atraso.</summary>
        public static Expression<Func<OrdenReposicion, bool>> EstaAtrasada(DateTime hoy) =>
            o => EstadoOrden.EnEspera.Contains(o.OR_Estado) && o.OR_FechaPrometida < hoy.Date;

        /// <summary>Días corridos de atraso, o 0 si no está atrasada. Mismo criterio que <see cref="EstaAtrasada"/>.</summary>
        public static int DiasDeAtraso(string estado, DateTime? prometida, DateTime hoy) =>
            prometida is DateTime fecha && EstadoOrden.EnEspera.Contains(estado) ? Math.Max(0, (hoy.Date - fecha.Date).Days) : 0;

        #region Estado (patrón State: la orden delega en su estado actual)

        [NotMapped]
        public EstadoOrdenBase Estado => EstadosOrdenFactory.Obtener(OR_Estado);

        public string? Editar() => Estado.Editar(this);
        public string? Emitir(DateTime ahora, DateTime? fechaPrometida) => Estado.Emitir(this, ahora, fechaPrometida);
        public string? RevertirEmision() => Estado.RevertirEmision(this);
        public string? Recibir(DateTime ahora, string usuario, bool quedaPendiente) => Estado.Recibir(this, ahora, usuario, quedaPendiente);
        public string? Cancelar(DateTime ahora, string usuario, string motivo) => Estado.Cancelar(this, ahora, usuario, motivo);
        public string? CerrarConFaltante(DateTime ahora, string usuario, string motivo) => Estado.CerrarConFaltante(this, ahora, usuario, motivo);
        public string? AnularEntrega(RecepcionOrden? ultimaVigente, bool quedaPendiente) => Estado.AnularEntrega(this, ultimaVigente, quedaPendiente);
        public string? CambiarFechaPrometida(DateTime fecha, DateTime ahora, string usuario, string? motivo) =>
            Estado.CambiarFechaPrometida(this, fecha, ahora, usuario, motivo);

        #endregion
    }

    /// <summary>Ítem de la orden: qué libro, cuánto se pidió y a qué costo. Lo que llegó está en sus recepciones.</summary>
    public class DetalleOrdenReposicion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int DOR_ID { get; set; }

        public int OR_ID { get; set; }
        public OrdenReposicion DOR_Orden { get; set; }

        public int LIB_ID { get; set; }
        public Libro DOR_Libro { get; set; }

        public int DOR_CantidadPedida { get; set; }

        /// <summary>Costo unitario pactado al emitir la orden.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal DOR_CostoUnitario { get; set; }

        public ICollection<DetalleRecepcion> DOR_Recepciones { get; set; } = new List<DetalleRecepcion>();

        /// <summary>Unidades que faltan llegar. Si llegó de más, no falta nada (nunca es negativo).</summary>
        public static int Pendiente(int pedida, int recibida) => Math.Max(0, pedida - recibida);
    }
}
