using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.RegularExpressions;
using Modelo.EstadosOrden;

namespace Modelo
{
    /// <summary>Factura de un proveedor por una o varias entregas completas. No mueve stock ni costos. No se edita: se anula y se vuelve a cargar.</summary>
    public partial class FacturaProveedor
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int FAP_ID { get; set; }

        public int PROV_ID { get; set; }
        public Proveedor FAP_Proveedor { get; set; }

        /// <summary>Como lo devuelve <see cref="NormalizarNumero"/>. No se repite en el proveedor entre las que no están anuladas.</summary>
        [StringLength(20)]
        public string FAP_Numero { get; set; } = string.Empty;

        /// <summary>Fecha impresa en la factura.</summary>
        [Column(TypeName = "date")]
        public DateTime FAP_Fecha { get; set; }

        [Column(TypeName = "date")]
        public DateTime? FAP_Vencimiento { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal FAP_Total { get; set; }

        /// <summary>Parte del total que no son libros: flete, percepciones o, en negativo, un descuento.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal FAP_OtrosImportes { get; set; }

        [StringLength(MaximoObservaciones)]
        public string? FAP_Observaciones { get; set; }

        public DateTime FAP_FechaRegistro { get; set; }

        [StringLength(100)]
        public string FAP_Usuario { get; set; } = string.Empty;

        /// <summary>Se cargó mal: sus entregas vuelven a quedar sin facturar.</summary>
        public bool FAP_Anulada { get; set; }
        public DateTime? FAP_FechaAnulacion { get; set; }

        [StringLength(100)]
        public string? FAP_UsuarioAnulacion { get; set; }

        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? FAP_MotivoAnulacion { get; set; }

        public ICollection<EntregaFacturada> FAP_Entregas { get; set; } = new List<EntregaFacturada>();
        public ICollection<PagoFactura> FAP_Pagos { get; set; } = new List<PagoFactura>();

        public const int MaximoObservaciones = 250;

        [GeneratedRegex(@"^\s*([ABCEM])[\s-]*([0-9]{1,5})\s*-\s*([0-9]{1,8})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex FormatoNumero();

        /// <summary>"a 3-1245" → "A 0003-00001245", o null si no tiene letra, punto de venta y número.</summary>
        public static string? NormalizarNumero(string? texto)
        {
            var m = FormatoNumero().Match(texto ?? string.Empty);
            if (!m.Success) return null;
            int puntoDeVenta = int.Parse(m.Groups[2].Value), numero = int.Parse(m.Groups[3].Value);
            return puntoDeVenta == 0 || numero == 0 ? null : $"{m.Groups[1].Value.ToUpperInvariant()} {puntoDeVenta:D4}-{numero:D8}";
        }

        /// <summary>Positiva si el proveedor facturó de más; negativa si facturó de menos.</summary>
        public static decimal Diferencia(decimal total, decimal otrosImportes, decimal recibido) => total - otrosImportes - recibido;

        /// <summary>Devuelve null si se anuló, o el motivo del rechazo sin cambiar nada.</summary>
        public string? Anular(DateTime ahora, string usuario, string? motivo)
        {
            if (FAP_Anulada) return "La factura ya estaba anulada.";
            if (!EstadoOrdenBase.MotivoValido(ref motivo))
                return $"Indique el motivo de la anulación (al menos {EstadoOrdenBase.MinimoMotivo} caracteres).";
            (FAP_Anulada, FAP_FechaAnulacion, FAP_UsuarioAnulacion, FAP_MotivoAnulacion) = (true, ahora, usuario, motivo);
            return null;
        }
    }

    /// <summary>Entrega que cubre una factura. Se conserva aunque la factura se anule.</summary>
    public class EntregaFacturada
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int EFA_ID { get; set; }

        public int FAP_ID { get; set; }
        public FacturaProveedor EFA_Factura { get; set; }

        public int REC_ID { get; set; }
        public RecepcionOrden EFA_Recepcion { get; set; }
    }
}
