using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>A quién se le cambian los accesos en <see cref="AuditoriaPermiso"/>.</summary>
    public static class TipoAcceso
    {
        public const string Usuario = "Usuario";
        public const string Grupo = "Grupo";
        public static readonly string[] Todos = { Usuario, Grupo };
    }

    /// <summary>Operaciones propias de usuarios y grupos; el resto son las de <see cref="OperacionAuditoriaLibro"/>.</summary>
    public static class OperacionAuditoriaPermiso
    {
        public const string PermisoAgregado = "Permiso agregado";
        public const string PermisoQuitado = "Permiso quitado";
        public const string GrupoAgregado = "Grupo agregado";
        public const string GrupoQuitado = "Grupo quitado";
        public const string Eliminacion = "Eliminación";
    }

    /// <summary>
    /// Trazabilidad de usuarios y grupos: una fila por cada dato que cambió y por cada permiso o grupo agregado o quitado.
    /// Sin claves foráneas a propósito: los grupos se borran de verdad y su historial tiene que quedar. Nunca guarda claves.
    /// </summary>
    public class AuditoriaPermiso
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int AUP_ID { get; set; }

        /// <summary>Uno de <see cref="TipoAcceso"/>.</summary>
        [StringLength(20)]
        public string AUP_Tipo { get; set; } = string.Empty;

        /// <summary>USU_ID o GRU_ID, según el tipo.</summary>
        public int AUP_RegistroId { get; set; }

        /// <summary>Nombre del usuario o del grupo en ese momento.</summary>
        [StringLength(60)]
        public string AUP_Nombre { get; set; } = string.Empty;

        public DateTime AUP_Fecha { get; set; } = DateTime.Now;

        /// <summary>Quién hizo el cambio.</summary>
        [StringLength(100)]
        public string AUP_Usuario { get; set; } = string.Empty;

        [StringLength(60)]
        public string AUP_Operacion { get; set; } = string.Empty;

        [StringLength(60)]
        public string AUP_Campo { get; set; } = string.Empty;

        /// <summary>ACC_ID o GRU_ID del permiso o grupo asignado; null si cambió un dato.</summary>
        public int? AUP_ElementoId { get; set; }

        [StringLength(500)]
        public string? AUP_ValorAnterior { get; set; }

        [StringLength(500)]
        public string? AUP_ValorNuevo { get; set; }

        /// <summary>Agrupa las filas de una misma operación.</summary>
        public Guid AUP_Lote { get; set; }
    }
}
