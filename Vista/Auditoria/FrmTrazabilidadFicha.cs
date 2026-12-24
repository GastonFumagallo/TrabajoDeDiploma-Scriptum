using Modelo;

namespace Vista.Auditoria
{
    /// <summary>Historial de la ficha de un cliente o de un proveedor.</summary>
    public sealed class FrmTrazabilidadFicha : FrmTrazabilidad<FichaAuditableDTO>
    {
        public FrmTrazabilidadFicha(FichaAuditableDTO? inicial)
            : base("Historial de la ficha", "la ficha", "Ficha", "Nombre, razón social o documento", inicial) { }

        protected override Task<List<FichaAuditableDTO>> BuscarAsync(string texto, CancellationToken ct) => Servicio.BuscarFichasAsync(texto, ct);

        protected override bool EsElMismo(FichaAuditableDTO a, FichaAuditableDTO b) => (a.Tipo, a.Id) == (b.Tipo, b.Id);

        protected override async Task<Datos?> CargarAsync(FichaAuditableDTO item, CancellationToken ct)
        {
            var t = await Servicio.ObtenerTrazabilidadFichaAsync(item.Tipo, item.Id, ct);
            return t == null ? null : new($"{t.Tipo}: {t.Nombre}{(t.Documento.Length > 0 ? " — " + t.Documento : "")}", t.AltaRegistrada, t.Estado, t.Historial);
        }
    }
}
