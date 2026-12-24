using System;
using System.Collections.Generic;
using System.Linq;

namespace Modelo
{
    /// <summary>Renglón de una entrega que todavía se puede devolver, en todo o en parte.</summary>
    public sealed class RecibidoParaDevolverDTO
    {
        /// <summary>Renglón de la entrega (DRE_ID).</summary>
        public int RenglonId { get; set; }
        public int RecepcionId { get; set; }
        public int OrdenId { get; set; }
        public int LibroId { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public string? Remito { get; set; }
        public int Recibidas { get; set; }
        /// <summary>Salieron y no volvieron: ni repuestas, ni reingresadas, ni anuladas.</summary>
        public int YaDevueltas { get; set; }
        public int Stock { get; set; }
        public decimal Costo { get; set; }

        /// <summary>Lo que admite el renglón. Si el libro está en varias entregas, el stock se controla además por la suma.</summary>
        public int Maximo => Math.Max(0, Math.Min(Recibidas - YaDevueltas, Stock));
        public string Entrega => $"{OrdenReposicion.FormatearNumero(OrdenId)} · {Fecha:dd/MM/yyyy}" + (Remito == null ? "" : $" · {Remito}");
    }

    public sealed class DevolucionProveedorSolicitud
    {
        public int ProveedorId { get; init; }
        /// <summary>Uno de <see cref="MotivoDevolucionProveedor"/>.</summary>
        public string Motivo { get; init; } = string.Empty;
        public string? Observaciones { get; init; }
        public IReadOnlyList<(int RenglonId, int Cantidad)> Lineas { get; init; } = Array.Empty<(int, int)>();
    }

    public sealed class DevolucionProveedorDTO
    {
        public int DevolucionId { get; set; }
        public string Numero => DevolucionProveedor.FormatearNumero(DevolucionId);
        public DateTime Fecha { get; set; }
        public string Proveedor { get; set; } = string.Empty;
        public string? Cuit { get; set; }
        public string? Usuario { get; set; }
        public string MotivoCodigo { get; set; } = string.Empty;
        public string Motivo => MotivoDevolucionProveedor.Descripcion(MotivoCodigo);
        public string? Observaciones { get; set; }
        public string EstadoCodigo { get; set; } = string.Empty;
        public string Estado => EstadoDevolucionProveedor.Descripcion(EstadoCodigo);
        public DateTime? FechaCierre { get; set; }
        public string? UsuarioCierre { get; set; }
        public string? MotivoCierre { get; set; }
        public string? NotaCredito { get; set; }
        public decimal? ImporteAcreditado { get; set; }
        public bool Reingreso { get; set; }
        public List<LineaDevolucionProveedorDTO> Lineas { get; set; } = new();
        public int Unidades => Lineas.Sum(l => l.Cantidad);
        /// <summary>A lo que costó en cada entrega.</summary>
        public decimal Total => Lineas.Sum(l => l.Subtotal);

        /// <summary>Cómo terminó, en una frase. Vacío mientras está pendiente.</summary>
        public string Resultado => EstadoCodigo switch
        {
            EstadoDevolucionProveedor.Repuesta => $"Repuesta el {FechaCierre:dd/MM/yyyy} · {UsuarioCierre}: los libros volvieron al stock.",
            EstadoDevolucionProveedor.Acreditada => $"Acreditada el {FechaCierre:dd/MM/yyyy} · {UsuarioCierre}: nota de crédito {NotaCredito} por {ImporteAcreditado:C2}.",
            EstadoDevolucionProveedor.Rechazada => $"Rechazada el {FechaCierre:dd/MM/yyyy} · {UsuarioCierre}: {MotivoCierre}. " +
                (Reingreso ? "Los libros volvieron al stock." : "Los libros no volvieron al stock."),
            EstadoDevolucionProveedor.Anulada => $"Anulada el {FechaCierre:dd/MM/yyyy} · {UsuarioCierre}: {MotivoCierre}",
            _ => string.Empty,
        };
    }

    public sealed class LineaDevolucionProveedorDTO
    {
        public string Titulo { get; set; } = string.Empty;
        public string? Codigo { get; set; }
        public int OrdenId { get; set; }
        public DateTime FechaEntrega { get; set; }
        public string? Remito { get; set; }
        public string Entrega => $"{OrdenReposicion.FormatearNumero(OrdenId)} · {FechaEntrega:dd/MM/yyyy}" + (Remito == null ? "" : $" · {Remito}");
        public int Cantidad { get; set; }
        public decimal Costo { get; set; }
        public decimal Subtotal => Cantidad * Costo;
    }
}
