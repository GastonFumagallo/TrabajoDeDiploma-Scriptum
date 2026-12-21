using Microsoft.EntityFrameworkCore;
using Modelo;
using Modelo.Contexto;
using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora
{
    public sealed class ControladoraDetallesVenta
    {
        private static readonly Lazy<ControladoraDetallesVenta> instancia = new(() => new ControladoraDetallesVenta());

        /// <summary>
        /// Singleton: única instancia de la clase. Se crea la primera vez que se pide (inicialización perezosa);
        /// <see cref="Lazy{T}"/> garantiza que sea una sola aunque se pida desde varios hilos a la vez.
        /// </summary>
        public static ControladoraDetallesVenta Instancia => instancia.Value;

        private ControladoraDetallesVenta() { }

        public List<DetalleVentaDTO> BuscarDetalles(int ventaID)
        {
            using var db = new Libreria();
            return db.DetallesVenta.AsNoTracking().Where(d => d.VEN_ID == ventaID)
                .Select(d => new DetalleVentaDTO
                {
                    DVDTO_ID = d.DV_ID,
                    Libro = d.DV_Libro.LIB_Titulo,   
                    Cantidad = d.DV_Cantidad,
                    PrecioUnitario = d.DV_PrecioUnitario,
                    Subtotal = d.DV_Subtotal,
                    Devueltos = db.DetallesDevolucion
                        .Where(x => x.DV_ID == d.DV_ID && !x.DDV_Devolucion.DEV_Anulada)
                        .Sum(x => (int?)x.DDV_Cantidad) ?? 0,
                }).ToList();
        }

    }
}
