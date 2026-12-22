using System;
using System.Collections.Generic;
using System.Text;

namespace Modelo
{
    /// <summary>Una línea del carrito tal como la envía la UI: sólo qué libro y cuántos. El precio lo pone el servidor.</summary>
    public sealed record ItemVentaSolicitud(int LibroId, int Cantidad);

    /// <summary>Con qué se paga. <paramref name="Importe"/> null = lo que falta cubrir (siempre el último pago).</summary>
    public sealed record PagoSolicitud(int MetodoPagoId, decimal? Importe = null);

    /// <summary>Todo lo que la UI necesita mandar para registrar una venta.</summary>
    public sealed class SolicitudVenta
    {
        /// <summary>CLI_ID del cliente (<see cref="ClienteDTO.CLIDTO_ID"/>). null = Consumidor Final.</summary>
        public int? ClienteId { get; init; }
        /// <summary>Uno, o dos con medios distintos si el pago es combinado, en el orden en que se cargaron.</summary>
        public IReadOnlyList<PagoSolicitud> Pagos { get; init; } = Array.Empty<PagoSolicitud>();
        public decimal PorcentajeDescuento { get; init; }
        /// <summary>Importe entregado por el cliente. Sólo se exige si una parte es en efectivo; en los otros medios se toma el importe exacto.</summary>
        public decimal? MontoRecibido { get; init; }
        public IReadOnlyList<ItemVentaSolicitud> Items { get; init; } = Array.Empty<ItemVentaSolicitud>();
    }

    /// <summary>Un medio con el que se quiere pagar. <paramref name="Importe"/> null = lo que falta cubrir (siempre el último).</summary>
    public sealed record PagoPropuesto(MetodoPago Metodo, decimal? Importe = null);

    /// <summary>
    /// Un pago ya calculado. <paramref name="Cubre"/> es la parte de la compra que cancela; <paramref name="Importe"/>, lo que
    /// se cobra por ella con el recargo o descuento de ese medio.
    /// </summary>
    public sealed record PagoCalculado(MetodoPago Metodo, decimal Cubre, decimal Importe, decimal Recibido, decimal Vuelto)
    {
        public decimal Ajuste => Importe - Cubre;
    }

    /// <summary>
    /// Desglose de importes de una venta. Lo produce <c>CalculadoraVenta</c> tanto para la vista previa
    /// en pantalla como para el registro definitivo, así ambos nunca difieren en la fórmula.
    /// </summary>
    public sealed record CalculoVenta(
        decimal Subtotal,
        decimal PorcentajeDescuento,
        decimal Descuento,
        decimal AjusteMedioPago,
        decimal Total,
        decimal IVA,
        decimal Recibido,
        decimal Vuelto)
    {
        /// <summary>Un elemento por medio, en el orden en que se cargaron. Vacía si todavía no hay medio elegido.</summary>
        public IReadOnlyList<PagoCalculado> Pagos { get; init; } = Array.Empty<PagoCalculado>();

        /// <summary>Por qué no se puede dividir así el pago, o null si está bien.</summary>
        public string? ErrorPagos { get; init; }

        /// <summary>true si el monto recibido no alcanza a cubrir el total.</summary>
        public bool PagoInsuficiente => Recibido < Total;
    }

    /// <summary>
    /// Resultado de una operación de venta/anulación. Si <see cref="Exito"/> es false, <see cref="Mensaje"/>
    /// es apto para mostrar al usuario y no se persistió nada.
    /// </summary>
    public sealed class ResultadoVenta
    {
        public bool Exito { get; private init; }
        public string Mensaje { get; private init; } = string.Empty;
        public int VentaId { get; private init; }
        public string Comprobante => Venta.FormatearComprobante(VentaId);
        public CalculoVenta? Calculo { get; private init; }

        /// <summary>Al anular: efectivo que salió de la caja <see cref="CajaReintegroId"/> (0 y null si no hubo reintegro).</summary>
        public decimal EfectivoReintegrado { get; private init; }
        public int? CajaReintegroId { get; private init; }
        /// <summary>Al anular: lo cobrado sin efectivo, que se devuelve por fuera del sistema, y con qué medios.</summary>
        public decimal PorOtrosMedios { get; private init; }
        public string OtrosMedios { get; private init; } = string.Empty;
        /// <summary>Al anular: lo que se descontó de la cuenta corriente del cliente.</summary>
        public decimal ACuentaCorriente { get; private init; }

        public static ResultadoVenta Ok(int ventaId, CalculoVenta? calculo = null) =>
            new() { Exito = true, VentaId = ventaId, Calculo = calculo };

        public static ResultadoVenta Anulada(int ventaId, VistaPreviaAnulacion aplicada) => new()
        {
            Exito = true, VentaId = ventaId, EfectivoReintegrado = aplicada.EfectivoAReintegrar, CajaReintegroId = aplicada.CajaId,
            PorOtrosMedios = aplicada.PorOtrosMedios, OtrosMedios = aplicada.OtrosMedios,
            ACuentaCorriente = aplicada.ACuentaCorriente,
        };

        public static ResultadoVenta Error(string mensaje) =>
            new() { Exito = false, Mensaje = mensaje };
    }

    /// <summary>
    /// Qué pasaría al anular una venta: cuánto efectivo hay que devolver y de qué caja sale (0 y null si no hay
    /// reintegro), o el motivo por el que no se puede.
    /// </summary>
    public sealed record VistaPreviaAnulacion(decimal EfectivoAReintegrar, int? CajaId, string? Impedimento)
    {
        /// <summary>Lo cobrado sin efectivo, que se devuelve por fuera del sistema (0 si no hubo), y con qué medios.</summary>
        public decimal PorOtrosMedios { get; init; }
        public string OtrosMedios { get; init; } = "";
        /// <summary>Lo fiado: no se devuelve dinero, se descuenta de la cuenta corriente del cliente.</summary>
        public decimal ACuentaCorriente { get; init; }
    }
}
