using System;
using System.Collections.Generic;
using System.Text;

namespace Modelo
{
    public class TicketVentaDTO
    {
        public int NumeroVenta { get; set; }
        public DateTime Fecha { get; set; }

        public string Cliente { get; set; }
        /// <summary>Lo cobrado con cada medio, en el orden en que se cargaron.</summary>
        public List<ImporteMedioDTO> Pagos { get; set; } = new();
        public string MetodoPago => string.Join(" + ", Pagos.Select(p => p.Medio));

        public decimal Subtotal { get; set; }
        public decimal Descuento { get; set; }
        public decimal AjusteMedioPago { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
        public decimal Recibido { get; set; }
        public decimal Vuelto { get; set; }
        public string? Usuario { get; set; }
        public bool Anulada { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }

        public List<DetalleTicketDTO> Detalles { get; set; } = new();
        /// <summary>Devoluciones vigentes de la venta.</summary>
        public List<DevolucionTicketDTO> Devoluciones { get; set; } = new();
    }

    /// <summary>Lo cobrado o devuelto con un medio de pago.</summary>
    public sealed record ImporteMedioDTO(string Medio, decimal Importe);

    /// <summary>Una devolución al pie del ticket de la venta.</summary>
    public sealed record DevolucionTicketDTO(string Comprobante, DateTime Fecha, decimal Total);

    /// <summary>Comprobante de una devolución.</summary>
    public class TicketDevolucionDTO
    {
        public string Comprobante { get; set; } = "";
        public string ComprobanteVenta { get; set; } = "";
        public DateTime Fecha { get; set; }
        public string Cliente { get; set; } = "";
        /// <summary>Medio o medios con los que se pagó la venta.</summary>
        public string MedioPago { get; set; } = "";
        /// <summary>Cuánto se devolvió por cada medio. Vacía si no hubo dinero para devolver.</summary>
        public List<ImporteMedioDTO> Reintegros { get; set; } = new();
        public string Usuario { get; set; } = "";
        public string Motivo { get; set; } = "";
        public bool Anulada { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }
        public List<DetalleTicketDTO> Detalles { get; set; } = new();
        /// <summary>Lo devuelto a precio de lista.</summary>
        public decimal Subtotal { get; set; }
        /// <summary>Parte de los descuentos y recargos de la venta que corresponde a lo devuelto.</summary>
        public decimal Ajuste { get; set; }
        public decimal IVA { get; set; }
        public decimal Total { get; set; }
    }

    public class DetalleTicketDTO
    {
        public string Libro { get; set; }
        public int Cantidad { get; set; }

        public decimal PrecioUnitario { get; set; }
        public decimal Subtotal { get; set; }
    }



}
