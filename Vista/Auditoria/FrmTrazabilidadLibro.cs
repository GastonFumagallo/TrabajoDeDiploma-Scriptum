using Modelo;
using Vista.Comun;

namespace Vista.Auditoria
{
    /// <summary>Trazabilidad completa de un libro: cambios de datos y movimientos de stock.</summary>
    public sealed class FrmTrazabilidadLibro : FrmTrazabilidad<LibroAuditableDTO>
    {
        public FrmTrazabilidadLibro(LibroAuditableDTO? inicial)
            : base("Trazabilidad del libro", "el libro", "Libro", "Título, autor o ISBN", inicial) { }

        protected override Task<List<LibroAuditableDTO>> BuscarAsync(string texto, CancellationToken ct) => Servicio.BuscarLibrosAsync(texto, ct);

        protected override bool EsElMismo(LibroAuditableDTO a, LibroAuditableDTO b) => a.Id == b.Id;

        protected override async Task<Datos?> CargarAsync(LibroAuditableDTO item, CancellationToken ct)
        {
            var t = await Servicio.ObtenerTrazabilidadAsync(item.Id, ct);
            return t == null ? null : new(t.Titulo + (t.ISBN.Length > 0 ? " — ISBN " + t.ISBN : ""), t.AltaRegistrada, t.Estado, t.Historial);
        }

        protected override void AgregarColumnas(DataGridView historial) =>
            GrillaHelper.Columna(historial, nameof(CambioLibroDTO.Referencia), "Referencia", 80);
    }
}
