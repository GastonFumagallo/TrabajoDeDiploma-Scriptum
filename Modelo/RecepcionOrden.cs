using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Modelo.EstadosOrden;

namespace Modelo
{
    /// <summary>Una entrega del proveedor. Una orden puede tener varias; lo recibido siempre se calcula desde acá, sin contar las anuladas.</summary>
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

        /// <summary>Se cargó mal y se deshizo: no cuenta en ningún total, pero queda en el historial.</summary>
        public bool REC_Anulada { get; set; }
        public DateTime? REC_FechaAnulacion { get; set; }

        [StringLength(100)]
        public string? REC_UsuarioAnulacion { get; set; }

        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? REC_MotivoAnulacion { get; set; }

        /// <summary>Es anterior a que se cargaran facturas: se puede facturar, pero no se cuenta entre las que faltan.</summary>
        public bool REC_PreviaAFacturas { get; set; }

        public ICollection<EntregaFacturada> REC_Facturas { get; set; } = new List<EntregaFacturada>();
        public ICollection<DetalleRecepcion> REC_Detalles { get; set; } = new List<DetalleRecepcion>();

        public const int MaximoRemito = 30;

        /// <summary>Marca la entrega como anulada. Devuelve null si se hizo, o el motivo del rechazo sin cambiar nada.</summary>
        public string? Anular(DateTime ahora, string usuario, string motivo)
        {
            if (REC_Anulada) return "La entrega ya estaba anulada.";
            string? texto = motivo;
            if (!EstadoOrdenBase.MotivoValido(ref texto))
                return $"Indique el motivo de la anulación (al menos {EstadoOrdenBase.MinimoMotivo} caracteres).";
            REC_Anulada = true;
            REC_FechaAnulacion = ahora;
            REC_UsuarioAnulacion = usuario;
            REC_MotivoAnulacion = texto;
            return null;
        }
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

        /// <summary>Costo y precio de venta que tenía el libro, si esta entrega le cambió el costo. Con ellos se propone el precio nuevo.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? DRE_CostoAnterior { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DRE_PrecioAnterior { get; set; }

        public ICollection<DetalleDevolucionProveedor> DRE_Devoluciones { get; set; } = new List<DetalleDevolucionProveedor>();
    }
}
