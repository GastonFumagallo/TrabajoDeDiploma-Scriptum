using Controladora;
using Xunit;

namespace Pruebas
{
    /// <summary>Texto que queda en la auditoría cuando alguien exporta o imprime un listado.</summary>
    public class RegistroSalidasTests
    {
        [Theory(DisplayName = "El detalle dice qué salió, cuántas filas, en qué archivo y con qué filtros")]
        [InlineData("Clientes", 124, @"D:\Mis cosas\Clientes_1.csv", "Solo activos", "Clientes · 124 filas · CSV · Clientes_1.csv · Solo activos")]
        [InlineData("Ventas por período", 1, @"C:\a\r.xlsx", "Enero", "Ventas por período · 1 fila · Excel · r.xlsx · Enero")]
        [InlineData("Existencias", 0, @"C:\a\e.PDF", null, "Existencias · 0 filas · PDF · e.PDF")]
        [InlineData("Libros", 2, @"C:\a\sin extension", " ", "Libros · 2 filas · sin extension")]
        [InlineData("Auditoría — Eventos", 3, null, "Período", "Auditoría — Eventos · 3 filas · Período")]
        public void Detalle(string listado, int filas, string? ruta, string? filtros, string esperado) =>
            Assert.Equal(esperado, RegistroSalidas.Detalle(listado, filas, ruta, filtros));
    }
}
