using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora
{
    public sealed class ControladoraGeneros
    {
        private static readonly Lazy<ControladoraGeneros> instancia = new(() => new ControladoraGeneros());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static ControladoraGeneros Instancia => instancia.Value;

        private ControladoraGeneros() { }

        public void AgregarGenero(Genero genero)
        {
            using var db = new Libreria();
            db.Generos.Add(genero);
            db.SaveChanges();
        }


















    }

}
