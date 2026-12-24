using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Modelo.EstadosOrden;

namespace Modelo
{
    /// <summary>Con qué se le pagó a un proveedor. Sólo Efectivo sale de la caja.</summary>
    public enum MedioPagoProveedor
    {
        Efectivo = 1,
        Transferencia = 2,
        Cheque = 3,
        Otro = 4,
    }

    /// <summary>
    /// Pago a un proveedor: dinero, notas de crédito o las dos cosas, repartido entre sus facturas. No se edita: se anula y
    /// se vuelve a cargar.
    /// </summary>
    public class PagoProveedor
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int PAP_ID { get; set; }

        public int PROV_ID { get; set; }
        public Proveedor PAP_Proveedor { get; set; }

        [Column(TypeName = "date")]
        public DateTime PAP_Fecha { get; set; }

        /// <summary>null si se cubrió sólo con notas de crédito.</summary>
        public MedioPagoProveedor? PAP_Medio { get; set; }

        /// <summary>Dinero entregado, sin contar las notas de crédito usadas.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal PAP_Importe { get; set; }

        /// <summary>Número de transferencia, de cheque o de recibo.</summary>
        [StringLength(MaximoReferencia)]
        public string? PAP_Referencia { get; set; }

        /// <summary>Egreso de caja que creó, si fue en efectivo. Se anulan juntos.</summary>
        public int? MCJ_ID { get; set; }
        public MovimientoCaja? PAP_MovimientoCaja { get; set; }

        public DateTime PAP_FechaRegistro { get; set; }

        [StringLength(100)]
        public string PAP_Usuario { get; set; } = string.Empty;

        public bool PAP_Anulado { get; set; }
        public DateTime? PAP_FechaAnulacion { get; set; }

        [StringLength(100)]
        public string? PAP_UsuarioAnulacion { get; set; }

        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? PAP_MotivoAnulacion { get; set; }

        public ICollection<PagoFactura> PAP_Facturas { get; set; } = new List<PagoFactura>();
        public ICollection<CreditoPago> PAP_Creditos { get; set; } = new List<CreditoPago>();

        public const int MaximoReferencia = 60;

        public static string FormatearNumero(int id) => $"PP-{id:D6}";

        /// <summary>Reparte un importe en el orden dado: completa cada factura antes de pasar a la siguiente.</summary>
        public static decimal[] Repartir(decimal total, IReadOnlyList<decimal> pendientes)
        {
            var partes = new decimal[pendientes.Count];
            for (int i = 0; i < partes.Length && total > 0; i++)
            {
                partes[i] = Math.Min(total, pendientes[i]);
                total -= partes[i];
            }
            return partes;
        }

        /// <summary>Devuelve null si se anuló, o el motivo del rechazo sin cambiar nada.</summary>
        public string? Anular(DateTime ahora, string usuario, string? motivo)
        {
            if (PAP_Anulado) return "El pago ya estaba anulado.";
            if (!EstadoOrdenBase.MotivoValido(ref motivo))
                return $"Indique el motivo de la anulación (al menos {EstadoOrdenBase.MinimoMotivo} caracteres).";
            (PAP_Anulado, PAP_FechaAnulacion, PAP_UsuarioAnulacion, PAP_MotivoAnulacion) = (true, ahora, usuario, motivo);
            return null;
        }
    }

    /// <summary>Parte de una factura que cubre un pago. Se conserva aunque el pago se anule.</summary>
    public class PagoFactura
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int PFA_ID { get; set; }

        public int PAP_ID { get; set; }
        public PagoProveedor PFA_Pago { get; set; }

        public int FAP_ID { get; set; }
        public FacturaProveedor PFA_Factura { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal PFA_Importe { get; set; }
    }

    /// <summary>Lo que el proveedor reconoció a favor de la librería, por una devolución o por otro motivo. Se usa al pagar.</summary>
    public class NotaCreditoProveedor
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int NCP_ID { get; set; }

        public int PROV_ID { get; set; }
        public Proveedor NCP_Proveedor { get; set; }

        /// <summary>Devolución que acreditó, o null si se cargó aparte.</summary>
        public int? DPR_ID { get; set; }
        public DevolucionProveedor? NCP_Devolucion { get; set; }

        [StringLength(DevolucionProveedor.MaximoNotaCredito)]
        public string NCP_Numero { get; set; } = string.Empty;

        [Column(TypeName = "date")]
        public DateTime NCP_Fecha { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal NCP_Importe { get; set; }

        /// <summary>Por qué la hizo el proveedor. Obligatorio si no es de una devolución.</summary>
        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? NCP_Motivo { get; set; }

        public DateTime NCP_FechaRegistro { get; set; }

        [StringLength(100)]
        public string NCP_Usuario { get; set; } = string.Empty;

        public bool NCP_Anulada { get; set; }
        public DateTime? NCP_FechaAnulacion { get; set; }

        [StringLength(100)]
        public string? NCP_UsuarioAnulacion { get; set; }

        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? NCP_MotivoAnulacion { get; set; }

        public ICollection<CreditoPago> NCP_Usos { get; set; } = new List<CreditoPago>();

        /// <summary>El motivo sin espacios de más, o null si falta o es muy corto.</summary>
        public static string? NormalizarMotivo(string? motivo) => EstadoOrdenBase.MotivoValido(ref motivo) ? motivo : null;

        /// <summary>Devuelve null si se anuló, o el motivo del rechazo sin cambiar nada.</summary>
        public string? Anular(DateTime ahora, string usuario, string? motivo)
        {
            if (NCP_Anulada) return "La nota de crédito ya estaba anulada.";
            if (!EstadoOrdenBase.MotivoValido(ref motivo))
                return $"Indique el motivo de la anulación (al menos {EstadoOrdenBase.MinimoMotivo} caracteres).";
            (NCP_Anulada, NCP_FechaAnulacion, NCP_UsuarioAnulacion, NCP_MotivoAnulacion) = (true, ahora, usuario, motivo);
            return null;
        }
    }

    /// <summary>Parte de una nota de crédito que se usó en un pago. Se conserva aunque el pago se anule.</summary>
    public class CreditoPago
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int CRP_ID { get; set; }

        public int PAP_ID { get; set; }
        public PagoProveedor CRP_Pago { get; set; }

        public int NCP_ID { get; set; }
        public NotaCreditoProveedor CRP_Nota { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CRP_Importe { get; set; }
    }
}
