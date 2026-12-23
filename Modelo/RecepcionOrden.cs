using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>Una entrega del proveedor. Una orden puede tener varias; lo recibido siempre se calcula desde acá.</summary>
    public class RecepcionOrden
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int REC_ID { get; set; }

        public int OR_ID { get; set; }
        public OrdenReposicion REC_Orden { get; set; }

        public DateTime REC_Fecha { get; set; }

        [StringLength(100)]
        public string? REC_Usuario { get; set; }

        /// <summary>Número de remito del proveedor, si lo trajo.</summary>
        [StringLength(MaximoRemito)]
        public string? REC_Remito { get; set; }

        public ICollection<DetalleRecepcion> REC_Detalles { get; set; } = new List<DetalleRecepcion>();

        public const int MaximoRemito = 30;
    }

    /// <summary>Cuánto llegó de un ítem de la orden en una entrega, y a qué costo se facturó.</summary>
    public class DetalleRecepcion
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int DRE_ID { get; set; }

        public int REC_ID { get; set; }
        public RecepcionOrden DRE_Recepcion { get; set; }

        public int DOR_ID { get; set; }
        public DetalleOrdenReposicion DRE_Item { get; set; }

        public int DRE_Cantidad { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DRE_Costo { get; set; }
    }
}
