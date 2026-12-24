namespace Modelo
{
    /// <summary>Parte de Inventario que abre cada aviso del inicio, ya filtrada.</summary>
    public enum DestinoInventario
    {
        FaltaPedir,
        OrdenesAtrasadas,
        Borradores,
        DevolucionesPendientes,
    }

    public sealed record AvisoInicio(DestinoInventario Destino, string Texto);

    /// <summary>Lo que la reposición tiene pendiente. En cero no hay nada que avisar.</summary>
    public sealed record PendientesReposicion
    {
        /// <summary>Libros en el punto de reposición o por debajo, con unidades que todavía no se pidieron.</summary>
        public int ParaPedir { get; init; }
        /// <summary>De los libros para pedir, los que no tienen stock.</summary>
        public int SinStock { get; init; }
        public int Atrasadas { get; init; }
        /// <summary>Días de atraso de la orden más vieja.</summary>
        public int DiasDeAtraso { get; init; }
        public int Borradores { get; init; }
        /// <summary>Devoluciones que el proveedor todavía no respondió.</summary>
        public int Devoluciones { get; init; }

        /// <summary>Un aviso por cada cosa pendiente, siempre en el mismo orden.</summary>
        public IReadOnlyList<AvisoInicio> Avisos()
        {
            var avisos = new List<AvisoInicio>();
            if (ParaPedir > 0)
                avisos.Add(new(DestinoInventario.FaltaPedir, (ParaPedir == 1 ? "1 libro" : $"{ParaPedir} libros") + " para pedir" +
                    (SinStock == 0 ? "" : SinStock < ParaPedir ? $", {SinStock} sin stock" : ParaPedir == 1 ? ", sin stock" : ", todos sin stock")));
            if (Atrasadas > 0)
                avisos.Add(new(DestinoInventario.OrdenesAtrasadas,
                    (Atrasadas == 1 ? "1 orden atrasada, desde hace " : $"{Atrasadas} órdenes atrasadas, la más vieja desde hace ") +
                    (DiasDeAtraso == 1 ? "1 día" : $"{DiasDeAtraso} días")));
            if (Borradores > 0)
                avisos.Add(new(DestinoInventario.Borradores, (Borradores == 1 ? "1 borrador" : $"{Borradores} borradores") + " de orden sin enviar"));
            if (Devoluciones > 0)
                avisos.Add(new(DestinoInventario.DevolucionesPendientes,
                    (Devoluciones == 1 ? "1 devolución" : $"{Devoluciones} devoluciones") + " sin respuesta del proveedor"));
            return avisos;
        }
    }
}
