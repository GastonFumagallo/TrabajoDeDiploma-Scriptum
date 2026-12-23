using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text;

namespace Modelo
{
    public class ProveedorLibro
    {
        public int PROV_ID { get; set; }
        public int LIB_ID { get; set; }
        
        [Column(TypeName = "decimal(10,2)")]
        public decimal PL_PrecioCompra { get; set; }
        /// <summary>
        /// Elegido para pedirle el libro (a lo sumo uno por libro). El proveedor habitual es el marcado, si está activo; si no hay,
        /// el activo más barato. Las consultas lo ordenan así: PL_Habitual, PL_PrecioCompra, PROV_ID.
        /// </summary>
        public bool PL_Habitual { get; set; }
        public Proveedor PL_Proveedor { get; set; }
        public Libro PL_Libro { get; set; }
    }



}

