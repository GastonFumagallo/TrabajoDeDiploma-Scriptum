using Modelo;
using Servicios;
using Xunit;

namespace Pruebas
{
    /// <summary>Lo que lee el proveedor en el correo. No se envía nada.</summary>
    public class CorreoReposicionTests
    {
        private static SolicitudReposicionEmail Correo(string tipo = TipoEnvioOrden.Pedido, bool reenvio = false, string? nota = null,
            int recibido = 0, DateTime? prometida = null, int atraso = 0) => new()
        {
            NumeroOrden = "OC-000001", EmailProveedor = "x@x.local", NombreProveedor = "Distribuidora Sur", Tipo = tipo, EsReenvio = reenvio,
            Nota = nota, FechaPrometida = prometida, DiasAtraso = atraso, Items = [("Rayuela", "9789500401234", 10, recibido)],
        };

        [Theory(DisplayName = "El asunto distingue el pedido, el reenvío y el reclamo")]
        [InlineData(TipoEnvioOrden.Pedido, false, "Solicitud de reposición OC-000001 - Librería SCRIPTUM")]
        [InlineData(TipoEnvioOrden.Pedido, true, "Reenvío: solicitud de reposición OC-000001 - Librería SCRIPTUM")]
        [InlineData(TipoEnvioOrden.Reclamo, true, "Reclamo de entrega OC-000001 - Librería SCRIPTUM")]
        public void Asunto(string tipo, bool reenvio, string esperado) =>
            Assert.Equal(esperado, ServiciosOrdenReposicion.Asunto(Correo(tipo, reenvio)));

        [Fact(DisplayName = "Recibido y Falta aparecen sólo si ya llegó algo")]
        public void ColumnasDeLoRecibido()
        {
            string sinRecibir = ServiciosOrdenReposicion.ArmarCuerpo(Correo());
            Assert.DoesNotContain("Recibido", sinRecibir);
            Assert.DoesNotContain("Falta", sinRecibir);
            string conParte = ServiciosOrdenReposicion.ArmarCuerpo(Correo(recibido: 6));
            foreach (string esperado in new[] { ">Recibido<", ">Falta<", ">10<", ">6<", ">4<" })
                Assert.Contains(esperado, conParte);
        }

        [Fact(DisplayName = "Sólo dice que reenvía si ya se había mandado, aunque haya llegado una parte")]
        public void DiceReenviarSoloSiCorresponde()
        {
            Assert.DoesNotContain("reenviamos", ServiciosOrdenReposicion.ArmarCuerpo(Correo(recibido: 6)));
            Assert.Contains("reenviamos", ServiciosOrdenReposicion.ArmarCuerpo(Correo(reenvio: true, recibido: 6)));
        }

        [Fact(DisplayName = "El reclamo muestra sólo lo que falta, la fecha prometida y el atraso")]
        public void Reclamo()
        {
            string t = ServiciosOrdenReposicion.ArmarCuerpo(Correo(TipoEnvioOrden.Reclamo, recibido: 6, prometida: new DateTime(2026, 12, 20), atraso: 3));
            foreach (string esperado in new[] { "Rayuela", ">Falta<", ">4<", "20/12/2026", "3 días de atraso" })
                Assert.Contains(esperado, t);
            foreach (string ajeno in new[] { ">10<", ">6<", "Necesitamos reponer" })
                Assert.DoesNotContain(ajeno, t);
            Assert.Contains("1 día de atraso", ServiciosOrdenReposicion.ArmarCuerpo(Correo(TipoEnvioOrden.Reclamo, prometida: new DateTime(2026, 12, 20), atraso: 1)));
        }

        [Fact(DisplayName = "El pedido dice la fecha prometida sólo si la hay")]
        public void FechaPrometida()
        {
            Assert.Contains("20/12/2026", ServiciosOrdenReposicion.ArmarCuerpo(Correo(prometida: new DateTime(2026, 12, 20))));
            Assert.DoesNotContain("prometida", ServiciosOrdenReposicion.ArmarCuerpo(Correo()));
        }

        [Fact(DisplayName = "La nota se ve tal cual: los símbolos no rompen el correo y se conservan los renglones")]
        public void Nota() =>
            Assert.Contains("&lt;b&gt;Hola &amp; chau<br>Gracias", ServiciosOrdenReposicion.ArmarCuerpo(Correo(nota: "<b>Hola & chau\r\nGracias")));
    }
}
