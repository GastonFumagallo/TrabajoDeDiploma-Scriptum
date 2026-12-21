using System;
using System.Collections.Generic;
using System.Text;

namespace Modelo.Seguridad
{
    public sealed class Sesion
    {
        private static readonly Lazy<Sesion> instancia = new(() => new Sesion());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static Sesion Instancia => instancia.Value;

        private Sesion() { }

        Usuario perfil;
        int sesionId;


        public Usuario Usuario
        {
            get { return perfil; }
            set { perfil = value; }
        }

        public int SES_ID
        {
            get { return sesionId; }
            set { sesionId = value; }
        }


        

    }
}
