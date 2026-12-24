using System;
using System.Collections.Generic;
using System.Linq;

namespace Modelo
{
    /// <summary>Una entrega entera, vista desde la facturación.</summary>
    public sealed class EntregaDeProveedorDTO
    {
        public int RecepcionId { get; set; }
        public int OrdenId { get; set; }
        public string Orden => OrdenReposicion.FormatearNumero(OrdenId);
        public DateTime Fecha { get; set; }
        public string? Remito { get; set; }
        public int Unidades { get; set; }
        /// <summary>Lo recibido, al costo real de esa entrega.</summary>
        public decimal Importe { get; set; }
    }

    public sealed class FacturaProveedorSolicitud
    {
        public int ProveedorId { get; init; }
        public string? Numero { get; init; }
        public DateTime Fecha { get; init; }
        public DateTime? Vencimiento { get; init; }
        public decimal Total { get; init; }
        public decimal OtrosImportes { get; init; }
        public string? Observaciones { get; init; }
        public IReadOnlyList<int> Recepciones { get; init; } = Array.Empty<int>();
        /// <summary>La diferencia con lo recibido que se confirmó. Si no es la real, se rechaza.</summary>
        public decimal DiferenciaAceptada { get; init; }
    }

    public enum FiltroFacturas { Vigentes, ConDiferencia, Anuladas, Todas }

    public sealed class FacturaProveedorDTO
    {
        public int FacturaId { get; set; }
        public string Numero { get; set; } = string.Empty;
        public string Proveedor { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public DateTime? Vencimiento { get; set; }
        public decimal Total { get; set; }
        public decimal OtrosImportes { get; set; }
        public string? Observaciones { get; set; }
        public DateTime FechaRegistro { get; set; }
        public string Usuario { get; set; } = string.Empty;
        public bool Anulada { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? UsuarioAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }
        public List<EntregaDeProveedorDTO> Entregas { get; set; } = new();
        /// <summary>Lo cubierto por pagos sin anular, con dinero o con notas de crédito.</summary>
        public decimal Pagado { get; set; }

        public decimal Recibido => Entregas.Sum(e => e.Importe);
        public decimal Diferencia => FacturaProveedor.Diferencia(Total, OtrosImportes, Recibido);
        public decimal FaltaPagar => Anulada ? 0 : Total - Pagado;
        public string Estado => Anulada ? "Anulada" : Diferencia == 0 ? "Coincide" : "Con diferencia";
    }
}
