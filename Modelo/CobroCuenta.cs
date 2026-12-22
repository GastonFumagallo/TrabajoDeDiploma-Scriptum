using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>
    /// Pago de un cliente para bajar su cuenta corriente. No es una venta: la compra ya se contó cuando se fió. No se edita
    /// ni se borra: se anula con motivo mientras su caja siga abierta.
    /// </summary>
    public class CobroCuenta
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int COB_ID { get; set; }

        public int CLI_ID { get; set; }
        public Cliente COB_Cliente { get; set; } = null!;

        /// <summary>Caja abierta al cobrar.</summary>
        public int CAJ_ID { get; set; }
        public Caja COB_Caja { get; set; } = null!;

        public int MP_ID { get; set; }
        public MetodoPago COB_MetodoPago { get; set; } = null!;

        /// <summary>Lo que paga el cliente y lo que baja su deuda: los cobros no llevan recargo ni descuento.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal COB_Importe { get; set; }

        /// <summary>Lo que quedó debiendo al cobrarle, para el recibo. El saldo de hoy se calcula siempre.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal COB_SaldoPosterior { get; set; }

        public DateTime COB_Fecha { get; set; }

        [StringLength(60)]
        public string COB_Usuario { get; set; } = "";

        [StringLength(LargoObservacion)]
        public string? COB_Observacion { get; set; }

        public bool COB_Anulado { get; set; }
        public DateTime? COB_FechaAnulacion { get; set; }

        [StringLength(250)]
        public string? COB_MotivoAnulacion { get; set; }

        [StringLength(60)]
        public string? COB_UsuarioAnulacion { get; set; }

        public const int LargoObservacion = 200;

        /// <summary>Número de recibo visible (RC-000123).</summary>
        public static string FormatearComprobante(int cobroId) => $"RC-{cobroId:D6}";
    }
}
