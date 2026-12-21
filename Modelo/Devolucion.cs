using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>
    /// Devolución de parte (o todo) de una venta. Tiene su propia fecha, caja y comprobante: la venta original no se
    /// modifica. No se borra; si hubo un error se anula mientras su caja siga abierta, y deja de contar.
    /// </summary>
    public class Devolucion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int DEV_ID { get; set; }

        public int VEN_ID { get; set; }
        public Venta DEV_Venta { get; set; } = null!;

        /// <summary>Caja abierta al registrarla: de ahí sale el efectivo.</summary>
        public int CAJ_ID { get; set; }
        public Caja DEV_Caja { get; set; } = null!;

        public DateTime DEV_Fecha { get; set; }

        [StringLength(100)]
        public string DEV_Usuario { get; set; } = "";

        [StringLength(250)]
        public string DEV_Motivo { get; set; } = "";

        /// <summary>Valor de lista de lo devuelto, antes de los descuentos y recargos de la venta.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal DEV_Subtotal { get; set; }

        /// <summary>Lo que se reintegra.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal DEV_Total { get; set; }

        /// <summary>IVA contenido en <see cref="DEV_Total"/>.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal DEV_IVA { get; set; }

        public bool DEV_Anulada { get; set; }
        public DateTime? DEV_FechaAnulacion { get; set; }

        [StringLength(250)]
        public string? DEV_MotivoAnulacion { get; set; }

        [StringLength(100)]
        public string? DEV_UsuarioAnulacion { get; set; }

        public ICollection<DetalleDevolucion> DEV_Detalles { get; set; } = new List<DetalleDevolucion>();
        public ICollection<ReintegroDevolucion> DEV_Reintegros { get; set; } = new List<ReintegroDevolucion>();

        /// <summary>Número de comprobante visible (DV-000007).</summary>
        public static string FormatearComprobante(int devolucionId) => $"DV-{devolucionId:D6}";
    }

    /// <summary>Unidades devueltas de un detalle de la venta.</summary>
    public class DetalleDevolucion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int DDV_ID { get; set; }

        public int DEV_ID { get; set; }
        public Devolucion DDV_Devolucion { get; set; } = null!;

        public int DV_ID { get; set; }
        public DetalleVenta DDV_DetalleVenta { get; set; } = null!;

        /// <summary>Total de unidades devueltas, incluidas las dañadas.</summary>
        public int DDV_Cantidad { get; set; }

        /// <summary>De las devueltas, las que no vuelven al stock.</summary>
        public int DDV_Danados { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DDV_Importe { get; set; }
    }

    /// <summary>
    /// Dinero reintegrado contra un pago de la venta: el medio es el de ese pago. Hoy hay uno por devolución, pero la
    /// relación 1:N deja preparados los pagos combinados.
    /// </summary>
    public class ReintegroDevolucion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int RDV_ID { get; set; }

        public int DEV_ID { get; set; }
        public Devolucion RDV_Devolucion { get; set; } = null!;

        public int PAG_ID { get; set; }
        public PagoVenta RDV_Pago { get; set; } = null!;

        [Column(TypeName = "decimal(18,2)")]
        public decimal RDV_Monto { get; set; }
    }
}
