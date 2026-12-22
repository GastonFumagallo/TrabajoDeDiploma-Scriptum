using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace Modelo
{
    /// <summary>
    /// Cobro asociado a una venta (movimiento de caja). Cada venta tiene uno, o dos si se pagó con dos medios
    /// (ej. parte efectivo, parte tarjeta). El orden en que se cargaron es el de <see cref="PAG_ID"/>.
    /// </summary>
    public class PagoVenta
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int PAG_ID { get; set; }

        public int VEN_ID { get; set; }
        public Venta PAG_Venta { get; set; }

        public int MP_ID { get; set; }
        public MetodoPago PAG_MetodoPago { get; set; }

        /// <summary>Importe imputado a la venta.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal PAG_Monto { get; set; }

        /// <summary>Recargo (positivo) o descuento (negativo) de este medio, ya incluido en <see cref="PAG_Monto"/>.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal PAG_Ajuste { get; set; }

        /// <summary>Importe entregado por el cliente (en efectivo puede superar al monto).</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal PAG_Recibido { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal PAG_Vuelto { get; set; }

        public DateTime PAG_Fecha { get; set; } = DateTime.Now;
    }
}
