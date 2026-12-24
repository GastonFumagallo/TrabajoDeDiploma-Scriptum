using System;
using System.Collections.Generic;

namespace Modelo
{
    /// <summary>Lo que se le debe a un proveedor.</summary>
    public sealed class CuentaProveedorDTO
    {
        public int ProveedorId { get; set; }
        public string Proveedor { get; set; } = string.Empty;
        /// <summary>Lo que falta pagar de sus facturas menos las notas de crédito sin usar. Negativo: a favor de la librería.</summary>
        public decimal Saldo { get; set; }
        /// <summary>Lo que falta pagar de las facturas ya vencidas.</summary>
        public decimal Vencido { get; set; }
        /// <summary>La fecha más cercana, desde hoy, de lo que falta pagar.</summary>
        public DateTime? ProximoVencimiento { get; set; }
    }

    public enum TipoMovimientoCuentaProveedor { Factura, NotaCredito, Pago }

    /// <summary>Un renglón de la cuenta. Lo anulado se muestra sin importes: no cambia el saldo.</summary>
    public sealed class MovimientoCuentaProveedorDTO
    {
        public TipoMovimientoCuentaProveedor Tipo { get; set; }
        /// <summary>Id de la factura, la nota o el pago, según el tipo.</summary>
        public int Id { get; set; }
        public DateTime Fecha { get; set; }
        public string Descripcion { get; set; } = string.Empty;
        /// <summary>Lo que aumenta la deuda.</summary>
        public decimal? Debe { get; set; }
        /// <summary>Lo que la baja.</summary>
        public decimal? Haber { get; set; }
        public decimal Saldo { get; set; }
        public bool Anulado { get; set; }
        public string Detalle { get; set; } = string.Empty;
    }

    public sealed class FacturaPorPagarDTO
    {
        public int FacturaId { get; set; }
        public string Numero { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public DateTime? Vencimiento { get; set; }
        public decimal Total { get; set; }
        public decimal Pendiente { get; set; }
    }

    public sealed class NotaDisponibleDTO
    {
        public int NotaId { get; set; }
        public string Numero { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public decimal Importe { get; set; }
        public decimal Disponible { get; set; }
    }

    /// <summary>Lo que hace falta para cargar un pago. Las facturas vienen en el orden en que se propone pagarlas.</summary>
    public sealed class DatosPagoProveedorDTO
    {
        public List<FacturaPorPagarDTO> Facturas { get; set; } = new();
        public List<NotaDisponibleDTO> Notas { get; set; } = new();
        /// <summary>null si no hay caja abierta: no se puede pagar en efectivo.</summary>
        public int? CajaId { get; set; }
        public decimal EfectivoDisponible { get; set; }
    }

    public sealed class PagoProveedorSolicitud
    {
        public int ProveedorId { get; init; }
        public DateTime Fecha { get; init; }
        /// <summary>null sólo si no hay dinero.</summary>
        public MedioPagoProveedor? Medio { get; init; }
        public decimal Importe { get; init; }
        public string? Referencia { get; init; }
        public IReadOnlyList<(int FacturaId, decimal Importe)> Facturas { get; init; } = [];
        public IReadOnlyList<(int NotaId, decimal Importe)> Notas { get; init; } = [];
    }

    public sealed class NotaCreditoSolicitud
    {
        public int ProveedorId { get; init; }
        public string? Numero { get; init; }
        public DateTime Fecha { get; init; }
        public decimal Importe { get; init; }
        public string? Motivo { get; init; }
    }
}
