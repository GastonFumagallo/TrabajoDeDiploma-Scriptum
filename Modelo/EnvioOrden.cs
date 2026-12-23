using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>Un correo que salió hacia el proveedor por una orden. Los que fallan no se guardan.</summary>
    public class EnvioOrden
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int ENV_ID { get; set; }

        public int OR_ID { get; set; }
        public OrdenReposicion ENV_Orden { get; set; }

        public DateTime ENV_Fecha { get; set; }

        [StringLength(10)]
        public string ENV_Tipo { get; set; } = TipoEnvioOrden.Pedido;

        /// <summary>null en los envíos anteriores al historial: no se registraba quién ni a qué dirección.</summary>
        [StringLength(100)]
        public string? ENV_Usuario { get; set; }

        [StringLength(MaximoEmail)]
        public string? ENV_Email { get; set; }

        [StringLength(MaximoNota)]
        public string? ENV_Nota { get; set; }

        public const int MaximoEmail = 320, MaximoNota = 500;
    }

    public static class TipoEnvioOrden
    {
        public const string Pedido = "PEDIDO";
        /// <summary>Se reclama lo que falta de una orden atrasada.</summary>
        public const string Reclamo = "RECLAMO";

        public static string Describir(string tipo) => tipo == Reclamo ? "Reclamo" : "Pedido";
    }
}
