namespace Modelo
{
    /// <summary>Filtros comunes de los reportes de auditoría. Las fechas son inclusivas (día completo).</summary>
    public sealed class FiltroAuditoria
    {
        public DateTime Desde { get; init; }
        public DateTime Hasta { get; init; }
        public string? Usuario { get; init; }
        /// <summary>Evento de seguridad, operación sobre libros o texto del libro, según el reporte.</summary>
        public string? Texto { get; init; }
        public string? Operacion { get; init; }
        /// <summary>Uno de <see cref="TipoFicha"/> o de <see cref="TipoAcceso"/>, según el reporte, o null para los dos.</summary>
        public string? Tipo { get; init; }
        public int Maximo { get; init; } = 2000;
    }

    public sealed class SesionAuditoriaDTO
    {
        public int Id { get; set; }
        public string Usuario { get; set; } = string.Empty;
        public DateTime Inicio { get; set; }
        public DateTime? Fin { get; set; }
        public string Duracion { get; set; } = string.Empty;
        public string Cierre { get; set; } = string.Empty;
        public bool Activa { get; set; }
    }

    public sealed class EventoSeguridadDTO
    {
        public DateTime Fecha { get; set; }
        public string Evento { get; set; } = string.Empty;
        public string Usuario { get; set; } = string.Empty;
        public string Equipo { get; set; } = string.Empty;
        public string Detalle { get; set; } = string.Empty;
        /// <summary>"Cargado después" si no se pudo guardar en su momento; vacío en los demás.</summary>
        public string Carga { get; set; } = string.Empty;
    }

    /// <summary>Un campo que cambió en una operación, con su valor anterior y el nuevo.</summary>
    public abstract class CambioAuditoriaDTO
    {
        public DateTime Fecha { get; set; }
        public string Usuario { get; set; } = string.Empty;
        public string Operacion { get; set; } = string.Empty;
        public string Campo { get; set; } = string.Empty;
        public string? ValorAnterior { get; set; }
        public string? ValorNuevo { get; set; }
    }

    public sealed class CambioLibroDTO : CambioAuditoriaDTO
    {
        public int LibroId { get; set; }
        public string ISBN { get; set; } = string.Empty;
        public string Titulo { get; set; } = string.Empty;
        public string? Referencia { get; set; }
    }

    /// <summary>Cambio en la ficha de un cliente o de un proveedor, o en un usuario o un grupo.</summary>
    public sealed class CambioFichaDTO : CambioAuditoriaDTO
    {
        /// <summary>Uno de <see cref="TipoFicha"/> o de <see cref="TipoAcceso"/>.</summary>
        public string Tipo { get; set; } = string.Empty;
        public int FichaId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Documento { get; set; } = string.Empty;
    }

    /// <summary>Estado original y actual de cada campo auditado.</summary>
    public sealed class EstadoCampoDTO
    {
        public string Campo { get; set; } = string.Empty;
        public string? Original { get; set; }
        public string? Actual { get; set; }
        public int Cambios { get; set; }
        public bool Modificado => Cambios > 0;
    }

    public sealed class TrazabilidadLibroDTO
    {
        public int LibroId { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string ISBN { get; set; } = string.Empty;
        /// <summary>true si el alta quedó registrada; si no, el estado original se reconstruye desde los cambios.</summary>
        public bool AltaRegistrada { get; set; }
        public List<EstadoCampoDTO> Estado { get; set; } = new();
        /// <summary>Cambios de datos y movimientos de stock, del más reciente al más antiguo.</summary>
        public List<CambioLibroDTO> Historial { get; set; } = new();
    }

    public sealed class TrazabilidadFichaDTO
    {
        public string Tipo { get; set; } = string.Empty;
        public int FichaId { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string Documento { get; set; } = string.Empty;
        /// <summary>true si el alta quedó registrada; si no, el estado original se reconstruye desde los cambios.</summary>
        public bool AltaRegistrada { get; set; }
        public List<EstadoCampoDTO> Estado { get; set; } = new();
        /// <summary>Cambios de la ficha, del más reciente al más antiguo.</summary>
        public List<CambioFichaDTO> Historial { get; set; } = new();
    }

    /// <summary>Cliente, proveedor, usuario o grupo que se puede elegir para ver su historial.</summary>
    public sealed class FichaAuditableDTO
    {
        public string Tipo { get; set; } = string.Empty;
        public int Id { get; set; }
        public string Texto { get; set; } = string.Empty;
        public override string ToString() => Texto;
    }

    public sealed class LibroAuditableDTO
    {
        public int Id { get; set; }
        public string Texto { get; set; } = string.Empty;
        public override string ToString() => Texto;
    }

    #region Integridad

    public sealed class ProblemaIntegridadDTO
    {
        public string Registro { get; set; } = string.Empty;
        public int? Numero { get; set; }
        public string Problema { get; set; } = string.Empty;
        public string Detalle { get; set; } = string.Empty;
    }

    public sealed class IntegridadAuditoriaDTO
    {
        public int Revisados { get; set; }
        public List<ProblemaIntegridadDTO> Problemas { get; set; } = new();
        /// <summary>Cuándo se selló por primera vez: de lo anterior no se puede saber si se alteró antes.</summary>
        public DateTime? ProtegidoDesde { get; set; }
        /// <summary>Última restauración hecha desde el programa, si hubo: explica que falten registros posteriores al resguardo.</summary>
        public string? Restauracion { get; set; }
    }

    #endregion

    #region Resguardo

    public sealed class ResguardoDTO
    {
        public DateTime Fecha { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public string Archivo { get; set; } = string.Empty;
        public decimal TamanioMB { get; set; }
        public string Usuario { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public bool ArchivoDisponible { get; set; }
    }

    public sealed class VerificacionResguardoDTO
    {
        public bool Valido { get; set; }
        public string Mensaje { get; set; } = string.Empty;
        public string? BaseDeDatos { get; set; }
        public DateTime? FechaResguardo { get; set; }
    }

    #endregion
}
