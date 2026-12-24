using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Modelo.EstadosOrden;

namespace Modelo
{
    /// <summary>Cómo está una devolución a proveedor. De Pendiente se pasa una sola vez a cualquiera de los otros.</summary>
    public static class EstadoDevolucionProveedor
    {
        /// <summary>Los libros salieron y falta la respuesta del proveedor.</summary>
        public const string Pendiente = "PENDIENTE";
        public const string Repuesta = "REPUESTA";
        public const string Acreditada = "ACREDITADA";
        public const string Rechazada = "RECHAZADA";
        /// <summary>Se cargó mal: no cuenta en ningún total.</summary>
        public const string Anulada = "ANULADA";

        public static string Descripcion(string estado) => estado switch
        {
            Pendiente => "Pendiente",
            Repuesta => "Repuesta",
            Acreditada => "Acreditada",
            Rechazada => "Rechazada",
            Anulada => "Anulada",
            _ => estado,
        };
    }

    public static class MotivoDevolucionProveedor
    {
        public const string Fallado = "FALLADO";
        public const string Equivocado = "EQUIVOCADO";
        public const string SinVender = "SIN_VENDER";

        public static IReadOnlyList<string> Todos { get; } = [Fallado, Equivocado, SinVender];

        public static string Descripcion(string motivo) => motivo switch
        {
            Fallado => "Fallado",
            Equivocado => "Equivocado",
            SinVender => "Sin vender",
            _ => motivo,
        };
    }

    /// <summary>
    /// Mercadería que se le devuelve a un proveedor, tomada de sus entregas. Los cambios de estado devuelven null si se
    /// hicieron, o el motivo del rechazo sin cambiar nada; mover el stock es tarea de la capa de negocio.
    /// </summary>
    public class DevolucionProveedor
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int DPR_ID { get; set; }

        public int PROV_ID { get; set; }
        public Proveedor DPR_Proveedor { get; set; }

        public DateTime DPR_Fecha { get; set; }

        [StringLength(100)]
        public string DPR_Usuario { get; set; } = string.Empty;

        [StringLength(20)]
        public string DPR_Motivo { get; set; } = MotivoDevolucionProveedor.Fallado;

        [StringLength(MaximoObservaciones)]
        public string? DPR_Observaciones { get; set; }

        [StringLength(20)]
        public string DPR_Estado { get; set; } = EstadoDevolucionProveedor.Pendiente;

        /// <summary>Cuándo se cargó la respuesta del proveedor, o se anuló.</summary>
        public DateTime? DPR_FechaCierre { get; set; }

        [StringLength(100)]
        public string? DPR_UsuarioCierre { get; set; }

        /// <summary>Por qué la rechazó el proveedor o por qué se anuló.</summary>
        [StringLength(EstadoOrdenBase.MaximoMotivo)]
        public string? DPR_MotivoCierre { get; set; }

        [StringLength(MaximoNotaCredito)]
        public string? DPR_NotaCredito { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DPR_ImporteAcreditado { get; set; }

        /// <summary>true si los libros volvieron al stock: lo que volvió se puede devolver otra vez.</summary>
        public bool DPR_Reingreso { get; set; }

        public ICollection<DetalleDevolucionProveedor> DPR_Detalles { get; set; } = new List<DetalleDevolucionProveedor>();

        public const int MaximoObservaciones = 250, MaximoNotaCredito = 30;

        public static string FormatearNumero(int id) => $"DP-{id:D6}";

        public string? Reponer(DateTime ahora, string usuario) =>
            Cerrar(EstadoDevolucionProveedor.Repuesta, ahora, usuario, reingreso: true);

        public string? Acreditar(DateTime ahora, string usuario, string? notaCredito, decimal importe)
        {
            notaCredito = notaCredito?.Trim();
            if (string.IsNullOrEmpty(notaCredito)) return "Indique el número de la nota de crédito.";
            if (notaCredito.Length > MaximoNotaCredito) return $"El número de la nota de crédito no puede superar los {MaximoNotaCredito} caracteres.";
            importe = Math.Round(importe, 2);
            if (importe <= 0) return "El importe acreditado debe ser mayor a cero.";
            if (Cerrar(EstadoDevolucionProveedor.Acreditada, ahora, usuario, reingreso: false) is string impedimento) return impedimento;
            (DPR_NotaCredito, DPR_ImporteAcreditado) = (notaCredito, importe);
            return null;
        }

        /// <param name="vuelvenAlStock">false si los libros no se pueden vender o quedaron en poder del proveedor.</param>
        public string? Rechazar(DateTime ahora, string usuario, string? motivo, bool vuelvenAlStock) =>
            CerrarConMotivo(EstadoDevolucionProveedor.Rechazada, ahora, usuario, motivo, vuelvenAlStock, "del rechazo");

        public string? Anular(DateTime ahora, string usuario, string? motivo) =>
            CerrarConMotivo(EstadoDevolucionProveedor.Anulada, ahora, usuario, motivo, reingreso: true, "de la anulación");

        private string? CerrarConMotivo(string estado, DateTime ahora, string usuario, string? motivo, bool reingreso, string deQue)
        {
            if (!EstadoOrdenBase.MotivoValido(ref motivo))
                return $"Indique el motivo {deQue} (al menos {EstadoOrdenBase.MinimoMotivo} caracteres).";
            if (Cerrar(estado, ahora, usuario, reingreso) is string impedimento) return impedimento;
            DPR_MotivoCierre = motivo;
            return null;
        }

        private string? Cerrar(string estado, DateTime ahora, string usuario, bool reingreso)
        {
            if (DPR_Estado != EstadoDevolucionProveedor.Pendiente)
                return $"La devolución ya está {EstadoDevolucionProveedor.Descripcion(DPR_Estado).ToLower()}.";
            (DPR_Estado, DPR_FechaCierre, DPR_UsuarioCierre, DPR_Reingreso) = (estado, ahora, usuario, reingreso);
            return null;
        }
    }

    /// <summary>Cuánto se devuelve de un renglón de una entrega. El libro y el costo son los de ese renglón.</summary>
    public class DetalleDevolucionProveedor
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int DDP_ID { get; set; }

        public int DPR_ID { get; set; }
        public DevolucionProveedor DDP_Devolucion { get; set; }

        public int DRE_ID { get; set; }
        public DetalleRecepcion DDP_Recibido { get; set; }

        public int DDP_Cantidad { get; set; }
    }
}
