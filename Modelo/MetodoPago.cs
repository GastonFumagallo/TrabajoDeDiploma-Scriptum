using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Modelo
{
    /// <summary>Clase de medio de pago. Define cómo se cobra; el nombre es sólo una etiqueta.</summary>
    public enum TipoMedioPago
    {
        /// <summary>Billeteras virtuales y cualquier medio que no sea de los otros tipos.</summary>
        Otro = 0,
        /// <summary>El único que admite monto recibido y vuelto, y el que cuenta en el efectivo del arqueo.</summary>
        Efectivo = 1,
        Debito = 2,
        Credito = 3,
        Transferencia = 4,
        /// <summary>Venta fiada: no entra dinero, sube la deuda del cliente. Hay un único medio de este tipo.</summary>
        CuentaCorriente = 5,
    }

    public class MetodoPago
    {
        /// <summary>Largo máximo del nombre: es el que guarda la foto del arqueo (<see cref="CajaTotalMedio"/>).</summary>
        public const int LargoNombre = 60;
        public const decimal AjusteMinimo = -50m;
        public const decimal AjusteMaximo = 50m;

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int MP_ID { get; set; }
        public string MP_Nombre { get; set; }
        public bool MP_Estado { get; set; }

        public TipoMedioPago MP_Tipo { get; set; }

        /// <summary>Recargo (positivo) o descuento (negativo) sobre el total de la venta, en porcentaje.</summary>
        [Column(TypeName = "decimal(5,2)")]
        public decimal MP_PorcentajeAjuste { get; set; }
    }

    /// <summary>Un medio de pago en la pantalla de gestión.</summary>
    public sealed class MetodoPagoListadoDTO
    {
        public int Id { get; init; }
        public string Nombre { get; init; } = "";
        public TipoMedioPago Tipo { get; init; }
        public string TipoDescripcion => Describir(Tipo);
        public decimal PorcentajeAjuste { get; init; }
        public bool Activo { get; init; }
        public string Estado => Activo ? "Activo" : "Inactivo";
        /// <summary>Ya se usó para cobrar: el tipo no se puede cambiar.</summary>
        public bool TieneVentas { get; init; }

        public static string Describir(TipoMedioPago tipo) => tipo switch
        {
            TipoMedioPago.Efectivo => "Efectivo",
            TipoMedioPago.Debito => "Débito",
            TipoMedioPago.Credito => "Crédito",
            TipoMedioPago.Transferencia => "Transferencia",
            TipoMedioPago.CuentaCorriente => "Cuenta corriente",
            _ => "Otro",
        };
    }

    /// <summary>Alta (<see cref="Id"/> null) o edición de un medio de pago.</summary>
    public sealed class MetodoPagoEdicionDTO
    {
        public int? Id { get; init; }
        public string Nombre { get; init; } = "";
        public TipoMedioPago Tipo { get; init; }
        public decimal PorcentajeAjuste { get; init; }
    }
}
