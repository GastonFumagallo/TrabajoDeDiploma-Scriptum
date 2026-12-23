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

        // editar, emitir, recibir, cancelar, cerrar con faltante, anular entrega
        [Theory(DisplayName = "Cada estado acepta sólo sus operaciones, y lo que anuncia coincide con lo que hace")]
        [InlineData(EstadoOrden.Pendiente, true, true, true, true, false, false)]
        [InlineData(EstadoOrden.Solicitada, false, false, true, true, false, false)]
        [InlineData(EstadoOrden.RecibidaParcial, false, false, true, false, true, true)]
        [InlineData(EstadoOrden.Recibida, false, false, false, false, false, true)]
        [InlineData(EstadoOrden.Cancelada, false, false, false, false, false, false)]
        public void TablaDeTransiciones(string estado, bool editar, bool emitir, bool recibir, bool cancelar, bool cerrar, bool anular)
        {
            var esperado = (editar, emitir, recibir, cancelar, cerrar, anular);
            var e = EstadosOrdenFactory.Obtener(estado);
            Assert.Equal(esperado, (e.PuedeEditar, e.PuedeEmitir, e.PuedeRecibir, e.PuedeCancelar, e.PuedeCerrarConFaltante, e.PuedeAnularEntrega));
            Assert.Equal(esperado,
                (Orden(estado).Editar() == null, Orden(estado).Emitir(Hoy) == null, Orden(estado).Recibir(Hoy, "ana", false) == null,
                 Orden(estado).Cancelar(Hoy, "ana", "Sin stock") == null, Orden(estado).CerrarConFaltante(Hoy, "ana", "Agotado") == null,
                 Orden(estado).AnularEntrega(null, true) == null));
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
        [InlineData(EstadoOrden.RecibidaParcial)]
        public void RecibirTodo(string estado)
        {
            var o = Orden(estado);
            Assert.Null(o.Recibir(Hoy, "ana", quedaPendiente: false));
            Assert.Equal((EstadoOrden.Recibida, (DateTime?)Hoy, "ana"), (o.OR_Estado, o.OR_FechaRecepcion, o.OR_UsuarioRecepcion));
        }

        [Theory(DisplayName = "Si falta algo, la orden queda abierta")]
        [InlineData(EstadoOrden.Pendiente)]
        [InlineData(EstadoOrden.Solicitada)]
        [InlineData(EstadoOrden.RecibidaParcial)]
        public void RecibirUnaParte(string estado)
        {
            var o = Orden(estado);
            Assert.Null(o.Recibir(Hoy, "ana", quedaPendiente: true));
            Assert.Equal((EstadoOrden.RecibidaParcial, (DateTime?)Hoy, "ana"), (o.OR_Estado, o.OR_FechaRecepcion, o.OR_UsuarioRecepcion));
        }

        [Fact(DisplayName = "Cerrar con faltante termina la orden y guarda el motivo, que es obligatorio")]
        public void CerrarConFaltante()
        {
            var o = Orden(EstadoOrden.RecibidaParcial);
            Assert.NotNull(o.CerrarConFaltante(Hoy, "ana", "abc"));
            Assert.Equal(EstadoOrden.RecibidaParcial, o.OR_Estado);
            Assert.Null(o.CerrarConFaltante(Hoy, "ana", " Agotado "));
            Assert.Equal((EstadoOrden.Recibida, "Agotado", "ana"), (o.OR_Estado, o.OR_MotivoCierre, o.OR_UsuarioRecepcion));
        }

        [Theory(DisplayName = "Anular una entrega recalcula el estado con la última vigente y deja sin efecto el cierre")]
        [InlineData(EstadoOrden.RecibidaParcial, false, true, EstadoOrden.Solicitada)]
        [InlineData(EstadoOrden.RecibidaParcial, true, true, EstadoOrden.RecibidaParcial)]
        [InlineData(EstadoOrden.RecibidaParcial, true, false, EstadoOrden.Recibida)]
        [InlineData(EstadoOrden.Recibida, false, true, EstadoOrden.Solicitada)]
        [InlineData(EstadoOrden.Recibida, true, true, EstadoOrden.RecibidaParcial)]
        [InlineData(EstadoOrden.Recibida, true, false, EstadoOrden.Recibida)]
        public void AnularEntrega_RecalculaElEstado(string estado, bool quedaOtra, bool quedaPendiente, string esperado)
        {
            var o = new OrdenReposicion
            {
                OR_Estado = estado, OR_MotivoCierre = "Agotado", OR_FechaRecepcion = Hoy.AddDays(1), OR_UsuarioRecepcion = "ana",
            };
            var ultima = quedaOtra ? new RecepcionOrden { REC_Fecha = Hoy, REC_Usuario = "beto" } : null;
            Assert.Null(o.AnularEntrega(ultima, quedaPendiente));
            Assert.Equal((esperado, quedaOtra ? Hoy : (DateTime?)null, quedaOtra ? "beto" : null, (string?)null),
                (o.OR_Estado, o.OR_FechaRecepcion, o.OR_UsuarioRecepcion, o.OR_MotivoCierre));
        }

        [Fact(DisplayName = "Una entrega se anula con motivo y una sola vez")]
        public void AnularRecepcion_ExigeMotivoYUnaSolaVez()
        {
            var r = new RecepcionOrden();
            Assert.Equal("Indique el motivo de la anulación (al menos 5 caracteres).", r.Anular(Hoy, "ana", "abc"));
            Assert.Equal((false, (DateTime?)null), (r.REC_Anulada, r.REC_FechaAnulacion));
            Assert.Null(r.Anular(Hoy, "ana", " Mal cargada "));
            Assert.Equal("La entrega ya estaba anulada.", r.Anular(Hoy.AddDays(1), "beto", "Otro motivo"));
            Assert.Equal((true, (DateTime?)Hoy, "ana", "Mal cargada"),
                (r.REC_Anulada, r.REC_FechaAnulacion, r.REC_UsuarioAnulacion, r.REC_MotivoAnulacion));
        }

        [Theory(DisplayName = "Pendiente = pedido - recibido, nunca negativo")]
        [InlineData(10, 6, 4)]
        [InlineData(5, 5, 0)]
        [InlineData(5, 7, 0)]
        public void Pendiente(int pedida, int recibida, int esperado) =>
            Assert.Equal(esperado, DetalleOrdenReposicion.Pendiente(pedida, recibida));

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
            Assert.Equal(new[] { EstadoOrden.Pendiente, EstadoOrden.Solicitada, EstadoOrden.RecibidaParcial }, EstadoOrden.Activos);
    }
}
