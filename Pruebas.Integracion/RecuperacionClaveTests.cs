using Servicios;
using Controladora;
using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using Modelo.Seguridad;
using Xunit;

namespace Pruebas.Integracion
{
    /// <summary>Los pedidos seguidos de recuperación no llenan de correos la casilla de un usuario.</summary>
    [Collection("Base")]
    public sealed class RecuperacionClaveTests : IAsyncLifetime
    {
        private readonly string nombre = "rec" + Guid.NewGuid().ToString("N")[..12];
        private string Mail => nombre + "@pruebas.local";
        private readonly List<string> enviadas = new();
        private static readonly DateTime Ahora = new(2026, 12, 22, 10, 0, 0);

        public async Task InitializeAsync()
        {
            await using var db = new Libreria();
            db.Usuarios.Add(new Usuario
            {
                USU_Nombre = nombre,
                USU_Clave = "sin-clave",
                USU_Mail = Mail,
                USU_Persona = new Persona { PER_Nombre = "Recuperación", PER_Mail = "", PER_Telefono = "" },
            });
            await db.SaveChangesAsync();
        }

        public async Task DisposeAsync()
        {
            await using var db = new Libreria();
            var usuario = await db.Usuarios.Include(u => u.USU_Persona).SingleAsync(u => u.USU_Nombre == nombre);
            db.Remove(usuario);
            await db.SaveChangesAsync();
        }

        private bool Enviar(Usuario _, string clave) { enviadas.Add(clave); return true; }

        private void Pedir(DateTime cuando) =>
            ControladoraUsuarios.Instancia.SolicitarRecuperacion(nombre, Mail, Enviar, cuando);

        private Usuario Leer()
        {
            using var db = new Libreria();
            return db.Usuarios.AsNoTracking().Single(u => u.USU_Nombre == nombre);
        }

        [Fact]
        public void PrimerPedido_EnviaUnaClaveQueVenceEnMediaHora()
        {
            Pedir(Ahora);

            Assert.True(HasherClaves.Verificar(Assert.Single(enviadas), Leer().USU_ClaveTemporal, out _));
            Assert.Equal(Ahora.AddMinutes(30), Leer().USU_ClaveTemporalVence);
        }

        [Fact]
        public void PedidoAntesDeCincoMinutos_NoEnviaYLaClaveAnteriorSigueSirviendo()
        {
            Pedir(Ahora);
            Pedir(Ahora.AddMinutes(4).AddSeconds(59));

            Assert.True(HasherClaves.Verificar(Assert.Single(enviadas), Leer().USU_ClaveTemporal, out _));
            Assert.Equal(Ahora.AddMinutes(30), Leer().USU_ClaveTemporalVence);
            using var db = new Libreria();
            Assert.Equal("Pedido repetido: no se envió otro correo",
                db.AuditoriaSeguridad.Where(a => a.AUD_Usuario == nombre).OrderByDescending(a => a.AUD_ID).First().AUD_Detalle);
        }

        [Fact]
        public void PedidoALosCincoMinutos_EnviaOtraClave()
        {
            Pedir(Ahora);
            Pedir(Ahora.AddMinutes(5));

            Assert.Equal(2, enviadas.Count);
            Assert.True(HasherClaves.Verificar(enviadas[1], Leer().USU_ClaveTemporal, out _));
        }

        [Fact]
        public void SiElCorreoNoSale_SePuedeVolverAPedirEnseguida()
        {
            ControladoraUsuarios.Instancia.SolicitarRecuperacion(nombre, Mail, (_, _) => false, Ahora);
            Assert.Null(Leer().USU_ClaveTemporalVence);

            Pedir(Ahora.AddSeconds(10));

            Assert.Single(enviadas);
        }
    }
}
