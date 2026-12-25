using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>
    /// Sello de un registro de auditoría. Su código incluye el del sello anterior: si alguien cambia o borra un registro, o un sello,
    /// directamente en la base, la cadena deja de coincidir.
    /// </summary>
    public class SelloAuditoria
    {
        /// <summary>Número de orden, de corrido desde 1. No es identity: un salto significa que falta un sello.</summary>
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int SEL_ID { get; set; }

        /// <summary>Tabla y número del registro sellado.</summary>
        [StringLength(40)]
        public string SEL_Tabla { get; set; } = string.Empty;
        public int SEL_RegistroId { get; set; }

        public DateTime SEL_Fecha { get; set; }

        /// <summary>SHA-256 del contenido del registro.</summary>
        [MaxLength(32)]
        public byte[] SEL_Huella { get; set; } = [];

        /// <summary>SHA-256 del código anterior y de este sello.</summary>
        [MaxLength(32)]
        public byte[] SEL_Codigo { get; set; } = [];
    }
}
