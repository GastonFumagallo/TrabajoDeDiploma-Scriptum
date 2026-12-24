using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>Fichas que comparten la tabla <see cref="AuditoriaFicha"/>.</summary>
    public static class TipoFicha
    {
        public const string Cliente = "Cliente";
        public const string Proveedor = "Proveedor";
        public static readonly string[] Todos = { Cliente, Proveedor };
    }

    /// <summary>
    /// Trazabilidad de clientes y proveedores: una fila por cada campo que cambió en una operación, con el valor
    /// original y el nuevo, el usuario y la fecha. Cada fila es de un cliente o de un proveedor, nunca de los dos
    /// (lo controla la base). Las operaciones son las de <see cref="OperacionAuditoriaLibro"/>.
    /// </summary>
    public class AuditoriaFicha
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int AUF_ID { get; set; }

        public int? CLI_ID { get; set; }
        public Cliente? AUF_Cliente { get; set; }

        public int? PROV_ID { get; set; }
        public Proveedor? AUF_Proveedor { get; set; }

        public DateTime AUF_Fecha { get; set; } = DateTime.Now;

        [StringLength(100)]
        public string AUF_Usuario { get; set; } = string.Empty;

        [StringLength(60)]
        public string AUF_Operacion { get; set; } = string.Empty;

        [StringLength(60)]
        public string AUF_Campo { get; set; } = string.Empty;

        [StringLength(500)]
        public string? AUF_ValorAnterior { get; set; }

        [StringLength(500)]
        public string? AUF_ValorNuevo { get; set; }

        /// <summary>Agrupa los campos modificados en una misma operación.</summary>
        public Guid AUF_Lote { get; set; }
    }
}
