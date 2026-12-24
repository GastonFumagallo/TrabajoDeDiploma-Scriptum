using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    public enum TipoMovimientoCaja
    {
        Ingreso = 1,
        Egreso = 2,
    }

    public enum ConceptoMovimientoCaja
    {
        Cambio = 1,
        Aporte = 2,
        OtroIngreso = 3,
        Retiro = 11,
        Gasto = 12,
        PagoProveedor = 13,
        OtroEgreso = 14,
    }

    /// <summary>
    /// Efectivo que entra o sale de la caja por un motivo ajeno a las ventas. No se edita ni se borra: si hubo un
    /// error se anula, y sigue visible con quién lo anuló y por qué.
    /// </summary>
    public class MovimientoCaja
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int MCJ_ID { get; set; }

        public int CAJ_ID { get; set; }
        public Caja MCJ_Caja { get; set; } = null!;

        public DateTime MCJ_Fecha { get; set; }
        public TipoMovimientoCaja MCJ_Tipo { get; set; }
        public ConceptoMovimientoCaja MCJ_Concepto { get; set; }

        /// <summary>Siempre positivo: el signo lo da el tipo.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal MCJ_Importe { get; set; }

        [StringLength(200)]
        public string? MCJ_Detalle { get; set; }

        /// <summary>Nombre de quien lo registró, al momento de registrarlo.</summary>
        [StringLength(60)]
        public string MCJ_Usuario { get; set; } = "";

        public bool MCJ_Anulado { get; set; }
        public DateTime? MCJ_FechaAnulacion { get; set; }

        [StringLength(250)]
        public string? MCJ_MotivoAnulacion { get; set; }

        [StringLength(60)]
        public string? MCJ_UsuarioAnulacion { get; set; }
    }

    /// <summary>Reglas y textos de los conceptos de movimientos de caja.</summary>
    public static class ConceptosCaja
    {
        public static TipoMovimientoCaja Tipo(ConceptoMovimientoCaja concepto) => concepto switch
        {
            ConceptoMovimientoCaja.Cambio or ConceptoMovimientoCaja.Aporte or ConceptoMovimientoCaja.OtroIngreso
                => TipoMovimientoCaja.Ingreso,
            ConceptoMovimientoCaja.Retiro or ConceptoMovimientoCaja.Gasto or ConceptoMovimientoCaja.PagoProveedor
                or ConceptoMovimientoCaja.OtroEgreso => TipoMovimientoCaja.Egreso,
            _ => throw new ArgumentOutOfRangeException(nameof(concepto), concepto, "Concepto desconocido."),
        };

        public static string Describir(ConceptoMovimientoCaja concepto) => concepto switch
        {
            ConceptoMovimientoCaja.Cambio => "Cambio",
            ConceptoMovimientoCaja.Aporte => "Aporte",
            ConceptoMovimientoCaja.OtroIngreso => "Otro ingreso",
            ConceptoMovimientoCaja.Retiro => "Retiro",
            ConceptoMovimientoCaja.Gasto => "Gasto",
            ConceptoMovimientoCaja.PagoProveedor => "Pago a proveedor",
            ConceptoMovimientoCaja.OtroEgreso => "Otro egreso",
            _ => throw new ArgumentOutOfRangeException(nameof(concepto), concepto, "Concepto desconocido."),
        };

        /// <summary>Cambio y retiro se entienden solos; el resto tiene que decir de qué se trata.</summary>
        public static bool ExigeDetalle(ConceptoMovimientoCaja concepto) =>
            concepto is not (ConceptoMovimientoCaja.Cambio or ConceptoMovimientoCaja.Retiro);

        /// <summary>El pago a un proveedor no se carga a mano: lo crea su pago, y se anula desde ahí.</summary>
        public static bool EsManual(ConceptoMovimientoCaja concepto) => concepto != ConceptoMovimientoCaja.PagoProveedor;

        /// <summary>Conceptos que se ofrecen para un tipo, en el orden en que se muestran.</summary>
        public static IReadOnlyList<ConceptoMovimientoCaja> De(TipoMovimientoCaja tipo) =>
            Enum.GetValues<ConceptoMovimientoCaja>().Where(c => Tipo(c) == tipo && EsManual(c)).ToList();
    }
}
