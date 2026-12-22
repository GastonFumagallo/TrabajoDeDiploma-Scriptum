using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace Modelo
{
    public class Venta
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int VEN_ID { get; set; }
        public DateTime VEN_Fecha { get; set; } = DateTime.Now;
        public int CLI_ID { get; set; }
        public Cliente VEN_Cliente { get; set; }

        // Desglose del cierre. Se cumple: Total = Subtotal - Descuento + AjusteMedioPago.
        /// <summary>Suma de precio unitario × cantidad de los detalles.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal VEN_Subtotal { get; set; }

        /// <summary>Descuento manual aplicado por el vendedor, en porcentaje sobre el subtotal.</summary>
        [Column(TypeName = "decimal(5,2)")]
        public decimal VEN_PorcentajeDescuento { get; set; }

        /// <summary>Importe del descuento manual.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal VEN_Descuento { get; set; }

        /// <summary>Suma de los recargos (positivos) y descuentos (negativos) de los medios de pago.</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal VEN_AjusteMedioPago { get; set; }

        /// <summary>IVA contenido en el total (los precios son finales; los libros suelen estar exentos).</summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal VEN_IVA { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal VEN_Total { get; set; }

        /// <summary>Medio de pago si se cobró con uno solo; null si el pago fue combinado. El detalle está siempre en <see cref="VEN_Pagos"/>.</summary>
        public int? MP_ID { get; set; }
        public MetodoPago? VEN_MetodoPago { get; set; }

        /// <summary>Usuario que registró la venta.</summary>
        [StringLength(100)]
        public string? VEN_Usuario { get; set; }

        /// <summary>Caja abierta en la que se registró. Null sólo en ventas anteriores al control de caja.</summary>
        public int? CAJ_ID { get; set; }
        public Caja? VEN_Caja { get; set; }

        /// <summary>
        /// Caja de la que salió el efectivo al anular una venta cuya caja ya estaba cerrada. Null si no hubo
        /// reintegro: la caja original seguía abierta (la venta sale de su arqueo) o no se cobró en efectivo.
        /// </summary>
        public int? CAJ_ReintegroID { get; set; }
        public Caja? VEN_CajaReintegro { get; set; }

        public ICollection<DetalleVenta> VEN_Detalles { get; set; } = new List<DetalleVenta>();
        public ICollection<PagoVenta> VEN_Pagos { get; set; } = new List<PagoVenta>();
        public ICollection<Devolucion> VEN_Devoluciones { get; set; } = new List<Devolucion>();

        /// <summary>Número de comprobante visible (TK-000123).</summary>
        public static string FormatearComprobante(int ventaId) => $"TK-{ventaId:D6}";

        // Anulación lógica: una venta nunca se borra, se marca como anulada y se repone el stock.
        public bool VEN_Anulada { get; set; }
        public DateTime? VEN_FechaAnulacion { get; set; }

        [StringLength(250)]
        public string? VEN_MotivoAnulacion { get; set; }

        [StringLength(100)]
        public string? VEN_UsuarioAnulacion { get; set; }
    }

    public class VentaDTO
    {
        public int VENDTO_ID { get; set; }
        public string Comprobante => Venta.FormatearComprobante(VENDTO_ID);
        public DateTime Fecha { get; set; }
        public string Cliente { get; set; }
        /// <summary>Uno, o dos si el pago fue combinado, en el orden en que se cargaron.</summary>
        public List<string> Medios { get; set; } = new();
        public string MetodoPago => string.Join(" + ", Medios);
        public decimal TotalVenta { get; set; }
        public string Estado => Anulada ? "Anulada"
            : DevueltaCompleta ? "Devuelta"
            : TieneDevoluciones ? "Devolución parcial"
            : "Completada";
        public string? Usuario { get; set; }
        public bool Anulada { get; set; }
        /// <summary>Lo reintegrado en devoluciones vigentes, sin importar cuándo se hicieron.</summary>
        public decimal Devuelto { get; set; }
        public bool TieneDevoluciones { get; set; }
        /// <summary>Se devolvieron todas las unidades vendidas.</summary>
        public bool DevueltaCompleta { get; set; }
        public string? MotivoAnulacion { get; set; }
    }

    /// <summary>"Completadas" incluye todas las no anuladas, también las que tienen devoluciones.</summary>
    public enum EstadoVentaFiltro { Todas, Completadas, Anuladas, ConDevoluciones }

    /// <summary>Criterios de búsqueda del listado de ventas. Todos opcionales y combinables.</summary>
    public class FiltroVentas
    {
        /// <summary>Busca por nombre del cliente o por DNI (coincidencia parcial).</summary>
        public string? Cliente { get; set; }
        /// <summary>Número de comprobante: acepta "TK-000123" o "123".</summary>
        public int? NumeroComprobante { get; set; }
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }
        public int? MetodoPagoId { get; set; }
        public EstadoVentaFiltro Estado { get; set; } = EstadoVentaFiltro.Todas;
    }

    /// <summary>Métricas del período filtrado, calculadas en SQL sobre todas las ventas que cumplen el filtro.</summary>
    public class MetricasVentas
    {
        public int CantidadCompletadas { get; set; }
        public int CantidadAnuladas { get; set; }
        public decimal TotalVendido { get; set; }
        /// <summary>Devoluciones hechas en el período, aunque la venta sea anterior.</summary>
        public decimal TotalDevuelto { get; set; }
        public decimal TotalRecaudado => TotalVendido - TotalDevuelto;
        /// <summary>De lo recaudado, lo que quedó en cuenta corriente: vendido fiado menos lo devuelto por ese medio.</summary>
        public decimal TotalFiado { get; set; }
        public decimal TicketPromedio => CantidadCompletadas == 0 ? 0 : Math.Round(TotalVendido / CantidadCompletadas, 2);
    }

    public class PaginaVentas
    {
        public List<VentaDTO> Ventas { get; set; } = new();
        public int TotalRegistros { get; set; }
        public MetricasVentas Metricas { get; set; } = new();
    }




}
