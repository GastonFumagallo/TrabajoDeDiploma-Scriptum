using Modelo;
using Modelo.EstadosOrden;
using Xunit;

namespace Pruebas
{
    /// <summary>Patrón State de la orden de reposición: qué permite cada estado y a cuál pasa.</summary>
    public class EstadosOrdenTests
    {
        private static readonly DateTime Hoy = new(2026, 12, 22);

        private static OrdenReposicion Orden(string estado) => new() { OR_Estado = estado };

        // editar, emitir, recibir, cancelar, cerrar con faltante
        [Theory(DisplayName = "Cada estado acepta sólo sus operaciones, y lo que anuncia coincide con lo que hace")]
        [InlineData(EstadoOrden.Pendiente, true, true, true, true, false)]
        [InlineData(EstadoOrden.Solicitada, false, false, true, true, false)]
        [InlineData(EstadoOrden.Recibida, false, false, false, false, false)]
        [InlineData(EstadoOrden.Cancelada, false, false, false, false, false)]
        public void TablaDeTransiciones(string estado, bool editar, bool emitir, bool recibir, bool cancelar, bool cerrar)
        {
            var esperado = (editar, emitir, recibir, cancelar, cerrar);
            var e = EstadosOrdenFactory.Obtener(estado);
            Assert.Equal(esperado, (e.PuedeEditar, e.PuedeEmitir, e.PuedeRecibir, e.PuedeCancelar, e.PuedeCerrarConFaltante));
            Assert.Equal(esperado,
                (Orden(estado).Editar() == null, Orden(estado).Emitir(Hoy) == null, Orden(estado).Recibir(Hoy, "ana", false) == null,
                 Orden(estado).Cancelar(Hoy, "ana", "Sin stock") == null, Orden(estado).CerrarConFaltante(Hoy, "ana", "Agotado") == null));
        }

        [Fact(DisplayName = "Emitir pasa a Solicitada con su fecha; revertir la deja como estaba")]
        public void EmitirYRevertir()
        {
            var o = Orden(EstadoOrden.Pendiente);
            Assert.Null(o.Emitir(Hoy));
            Assert.Equal((EstadoOrden.Solicitada, (DateTime?)Hoy), (o.OR_Estado, o.OR_FechaSolicitud));
            Assert.Null(o.RevertirEmision());
            Assert.Equal((EstadoOrden.Pendiente, (DateTime?)null), (o.OR_Estado, o.OR_FechaSolicitud));
        }

        [Theory(DisplayName = "Sólo se revierte la emisión de una orden Solicitada")]
        [InlineData(EstadoOrden.Pendiente)]
        [InlineData(EstadoOrden.Recibida)]
        [InlineData(EstadoOrden.Cancelada)]
        public void RevertirDesdeOtroEstado_SeRechaza(string estado)
        {
            var o = Orden(estado);
            Assert.NotNull(o.RevertirEmision());
            Assert.Equal(estado, o.OR_Estado);
        }

        [Theory(DisplayName = "Recibir todo cierra la orden con fecha y usuario")]
        [InlineData(EstadoOrden.Pendiente)]
        [InlineData(EstadoOrden.Solicitada)]
        public void RecibirTodo(string estado)
        {
            var o = Orden(estado);
            Assert.Null(o.Recibir(Hoy, "ana", quedaPendiente: false));
            Assert.Equal((EstadoOrden.Recibida, (DateTime?)Hoy, "ana"), (o.OR_Estado, o.OR_FechaRecepcion, o.OR_UsuarioRecepcion));
        }

        [Fact(DisplayName = "Cancelar guarda fecha, usuario y motivo recortado a 250")]
        public void CancelarGuardaElMotivo()
        {
            var o = Orden(EstadoOrden.Solicitada);
            Assert.Null(o.Cancelar(Hoy, "ana", "  " + new string('x', 300)));
            Assert.Equal((EstadoOrden.Cancelada, (DateTime?)Hoy, "ana", new string('x', 250)),
                (o.OR_Estado, o.OR_FechaCancelacion, o.OR_UsuarioCancelacion, o.OR_MotivoCancelacion));
        }

        [Theory(DisplayName = "El motivo de la cancelación tiene al menos 5 caracteres")]
        [InlineData("abcd", false)]
        [InlineData("        ", false)]
        [InlineData("abcde", true)]
        public void CancelarExigeMotivo(string motivo, bool acepta)
        {
            var o = Orden(EstadoOrden.Pendiente);
            Assert.Equal(acepta, o.Cancelar(Hoy, "ana", motivo) == null);
            Assert.Equal(acepta ? EstadoOrden.Cancelada : EstadoOrden.Pendiente, o.OR_Estado);
        }

        [Fact(DisplayName = "Un rechazo explica el estado y no cambia la orden")]
        public void RechazoNoCambiaLaOrden()
        {
            var o = Orden(EstadoOrden.Recibida);
            Assert.Equal("La orden está recibida y no se puede cancelar.", o.Cancelar(Hoy, "ana", "Sin stock"));
            Assert.Equal((EstadoOrden.Recibida, (DateTime?)null, (string?)null), (o.OR_Estado, o.OR_FechaCancelacion, o.OR_MotivoCancelacion));
        }

        [Fact(DisplayName = "Un estado desconocido es un error, no un estado por defecto")]
        public void EstadoDesconocidoEsError() =>
            Assert.Throws<InvalidOperationException>(() => EstadosOrdenFactory.Obtener("X"));

        [Fact(DisplayName = "Estados activos")]
        public void Activos() =>
            Assert.Equal(new[] { EstadoOrden.Pendiente, EstadoOrden.Solicitada }, EstadoOrden.Activos);
    }
}
