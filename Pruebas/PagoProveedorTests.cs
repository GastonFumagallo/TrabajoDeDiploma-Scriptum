using Modelo;
using Xunit;

namespace Pruebas
{
    public class PagoProveedorTests
    {
        private static decimal[] Repartir(decimal total, params decimal[] pendientes) => PagoProveedor.Repartir(total, pendientes);

        [Fact(DisplayName = "El importe se reparte en orden: completa la primera antes de pasar a la siguiente")]
        public void EnOrden()
        {
            Assert.Equal([100m, 50.25m, 0m], Repartir(150.25m, 100m, 80m, 30m));
            Assert.Equal([100m, 80m, 30m], Repartir(210m, 100m, 80m, 30m));
        }

        [Fact(DisplayName = "Lo que sobra no se reparte, y sin importe no se cubre nada")]
        public void Bordes()
        {
            Assert.Equal([100m, 80m], Repartir(500m, 100m, 80m));
            Assert.Equal([0m, 0m], Repartir(0m, 100m, 80m));
            Assert.Empty(Repartir(10m));
        }

        [Fact(DisplayName = "Anular exige motivo, guarda quién y no se repite")]
        public void Anular()
        {
            var (ahora, pago) = (new DateTime(2026, 12, 24, 10, 0, 0), new PagoProveedor());
            Assert.Equal("Indique el motivo de la anulación (al menos 5 caracteres).", pago.Anular(ahora, "ana", " no "));
            Assert.False(pago.PAP_Anulado);
            Assert.Null(pago.Anular(ahora, "ana", " Mal cargado "));
            Assert.Equal((true, ahora, "ana", "Mal cargado"), (pago.PAP_Anulado, pago.PAP_FechaAnulacion, pago.PAP_UsuarioAnulacion, pago.PAP_MotivoAnulacion));
            Assert.Equal("El pago ya estaba anulado.", pago.Anular(ahora, "beto", "Otra vez"));
        }
    }
}
