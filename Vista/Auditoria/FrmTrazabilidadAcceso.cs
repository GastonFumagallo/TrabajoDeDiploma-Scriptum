using Modelo;

namespace Vista.Auditoria
{
    /// <summary>Historial de un usuario o de un grupo: sus datos, sus grupos y sus permisos.</summary>
    public sealed class FrmTrazabilidadAcceso : FrmTrazabilidad<FichaAuditableDTO>
    {
        public FrmTrazabilidadAcceso(FichaAuditableDTO? inicial)
            : base("Historial de usuarios y permisos", "el registro", "Usuario o grupo", "Usuario, nombre completo o grupo", inicial) { }

        protected override Task<List<FichaAuditableDTO>> BuscarAsync(string texto, CancellationToken ct) => Servicio.BuscarAccesosAsync(texto, ct);

        protected override bool EsElMismo(FichaAuditableDTO a, FichaAuditableDTO b) => (a.Tipo, a.Id) == (b.Tipo, b.Id);

        protected override async Task<Datos?> CargarAsync(FichaAuditableDTO item, CancellationToken ct)
        {
            var t = await Servicio.ObtenerTrazabilidadAccesoAsync(item.Tipo, item.Id, ct);
            return t == null ? null : new($"{t.Tipo}: {t.Nombre}", t.AltaRegistrada, t.Estado, t.Historial);
        }
    }
}
