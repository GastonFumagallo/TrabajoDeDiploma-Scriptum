using Controladora.MetodoPagoStrategy;
using Modelo;
using System;
using System.Collections.Generic;
using System.Text;

namespace Controladora
{
    /// <summary>Parámetros de venta configurables en appsettings.json (sección "Ventas").</summary>
    public static class ConfiguracionVentas
    {
        /// <summary>
        /// Tasa de IVA contenida en los precios (0.21 = 21 %). Por defecto 0: en Argentina la venta de libros
        /// está exenta de IVA. Si se configura, el IVA se informa como "contenido" (los precios son finales).
        /// </summary>
        public static decimal TasaIVA => ConfigurationHelper.GetDecimal("Ventas:TasaIVA", 0m);

        /// <summary>Tope del descuento manual que puede aplicar un vendedor, en porcentaje.</summary>
        public static decimal DescuentoMaximoPorcentaje => ConfigurationHelper.GetDecimal("Ventas:DescuentoMaximoPorcentaje", 30m);

        /// <summary>Días de calendario, desde la venta, en los que se aceptan devoluciones. 0 = sólo el mismo día.</summary>
        public static int DiasDevolucion => Math.Max(0, (int)ConfigurationHelper.GetDecimal("Ventas:DiasDevolucion", 30m));
    }

    /// <summary>
    /// Única fórmula de importes de una venta. La usa la pantalla (vista previa en tiempo real) y el servicio
    /// (registro definitivo con precios de la base), así lo que ve el cajero es exactamente lo que se guarda.
    ///
    ///   Subtotal  = Σ precio × cantidad
    ///   Descuento = Subtotal × % descuento manual
    ///   Base      = Subtotal − Descuento
    ///   Total     = Σ importes de los pagos                             (uno, o dos si el pago se divide)
    ///   Ajuste    = Total − Base
    ///   IVA       = Total − Total / (1 + tasa)                          (contenido, informativo)
    ///   Vuelto    = Recibido − Importe                                  (sólo la parte en efectivo)
    ///
    /// Cada pago lleva el recargo o descuento de su medio, y sólo sobre la parte de la base que cubre. El último cubre
    /// siempre lo que falta; en los anteriores el cajero carga el importe a cobrar y se deduce cuánto cubre:
    ///
    ///   Cubre     = Importe / (1 + % ajuste del medio)
    /// </summary>
    public static class CalculadoraVenta
    {
        /// <summary>Venta con un único medio de pago (o ninguno elegido todavía).</summary>
        public static CalculoVenta Calcular(decimal subtotal, decimal porcentajeDescuento, MetodoPago? metodoPago,
            decimal? montoRecibido, decimal tasaIva) =>
            Calcular(subtotal, porcentajeDescuento, metodoPago == null ? [] : [new PagoPropuesto(metodoPago)], montoRecibido, tasaIva);

        public static CalculoVenta Calcular(decimal subtotal, decimal porcentajeDescuento, IReadOnlyList<PagoPropuesto> pagos,
            decimal? montoRecibido, decimal tasaIva)
        {
            subtotal = Redondear(subtotal);
            porcentajeDescuento = Math.Clamp(porcentajeDescuento, 0m, 100m);

            decimal descuento = Redondear(subtotal * porcentajeDescuento / 100m);
            decimal baseImponible = subtotal - descuento;

            var (calculados, error) = CalcularPagos(baseImponible, pagos, Redondear(montoRecibido ?? 0m));
            decimal total = pagos.Count == 0 ? baseImponible : calculados.Sum(p => p.Importe);
            decimal iva = tasaIva > 0 ? Redondear(total - total / (1 + tasaIva)) : 0m;

            return new CalculoVenta(subtotal, porcentajeDescuento, descuento, total - baseImponible, total, iva,
                pagos.Count == 0 ? total : calculados.Sum(p => p.Recibido), calculados.Sum(p => p.Vuelto))
            {
                Pagos = calculados,
                ErrorPagos = error,
            };
        }

        private static (List<PagoCalculado> Pagos, string? Error) CalcularPagos(decimal baseImponible,
            IReadOnlyList<PagoPropuesto> pagos, decimal recibido)
        {
            var calculados = new List<PagoCalculado>();
            string? error = null;
            decimal falta = baseImponible;
            int ultimoEfectivo = pagos.ToList().FindLastIndex(p => MetodoPagoStrategyFactory.Obtener(p.Metodo).AdmiteVuelto);

            for (int i = 0; i < pagos.Count; i++)
            {
                var estrategia = MetodoPagoStrategyFactory.Obtener(pagos[i].Metodo);
                decimal cubre, importe;
                if (i == pagos.Count - 1)
                {
                    cubre = Math.Max(0m, falta);
                    importe = Redondear(estrategia.CalcularTotal(cubre));
                }
                else
                {
                    importe = Redondear(pagos[i].Importe ?? 0m);
                    cubre = Redondear(estrategia.CalcularBase(importe));
                    if (cubre <= 0 || cubre >= falta)
                        error ??= $"El importe con {pagos[i].Metodo.MP_Nombre} tiene que ser mayor a $0 y menor a " +
                                  $"${Redondear(estrategia.CalcularTotal(falta)):N2}.";
                }
                falta -= cubre;

                // Sólo en efectivo el cliente entrega un monto distinto del importe; en el resto se cobra exacto. Si hubiera
                // dos medios en efectivo, lo que sobre o falte queda en el último.
                decimal entregado = importe;
                if (estrategia.AdmiteVuelto)
                {
                    entregado = i == ultimoEfectivo ? recibido : Math.Min(recibido, importe);
                    recibido -= entregado;
                }
                calculados.Add(new PagoCalculado(pagos[i].Metodo, cubre, importe, entregado, Math.Max(0m, entregado - importe)));
            }
            return (calculados, error);
        }

        private static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
    }
}
