namespace Modelo
{
    /// <summary>Caja abierta en este momento (para mostrarla en Ventas y en el punto de venta).</summary>
    public sealed record CajaActivaDTO(int Id, DateTime FechaApertura, string UsuarioApertura, decimal MontoInicial)
    {
        public string Descripcion => $"Caja #{Id} abierta el {FechaApertura:dd/MM HH:mm} por {UsuarioApertura}";
    }

    /// <summary>Recaudado por un medio de pago en una caja.</summary>
    public sealed record TotalMedioCajaDTO(int MetodoPagoId, string MedioPago, bool EsEfectivo, int Cantidad, decimal Total);

    /// <summary>
    /// Arqueo de una caja: lo que el sistema dice que debería haber. Se usa como vista previa al cerrar
    /// (<see cref="Contado"/> null) y como resultado del cierre (con lo contado y la diferencia).
    /// </summary>
    public sealed class ArqueoCajaDTO
    {
        public int CajaId { get; init; }
        public DateTime FechaApertura { get; init; }
        public string UsuarioApertura { get; init; } = "";
        public decimal MontoInicial { get; init; }

        public IReadOnlyList<TotalMedioCajaDTO> TotalesPorMedio { get; init; } = Array.Empty<TotalMedioCajaDTO>();
        public int CantidadVentas { get; init; }
        public decimal TotalVentas { get; init; }
        public decimal VentasEfectivo => TotalesPorMedio.Where(t => t.EsEfectivo).Sum(t => t.Total);

        /// <summary>Efectivo devuelto por anular ventas de cajas anteriores.</summary>
        public decimal ReintegrosEfectivo { get; init; }
        public int CantidadReintegros { get; init; }

        /// <summary>Ingresos y egresos manuales no anulados (ver <see cref="MovimientoCaja"/>).</summary>
        public decimal IngresosEfectivo { get; init; }
        public decimal EgresosEfectivo { get; init; }

        /// <summary>Efectivo devuelto por devoluciones no anuladas, y cuántas fueron.</summary>
        public decimal DevolucionesEfectivo { get; init; }
        public int CantidadDevoluciones { get; init; }
        /// <summary>Informativo: se reintegran por fuera del sistema y no cambian el efectivo.</summary>
        public decimal DevolucionesOtrosMedios { get; init; }

        /// <summary>Cobros de cuenta corriente no anulados: los de efectivo suman al cajón; los demás son informativos.</summary>
        public decimal CobrosEfectivo { get; init; }
        public decimal CobrosOtrosMedios { get; init; }
        public int CantidadCobros { get; init; }

        /// <summary>Monto inicial + ventas, ingresos y cobros en efectivo − egresos − reintegros − devoluciones en efectivo.</summary>
        public decimal EfectivoEsperado =>
            MontoInicial + VentasEfectivo + IngresosEfectivo + CobrosEfectivo - EgresosEfectivo - ReintegrosEfectivo - DevolucionesEfectivo;

        // Sólo en el resultado del cierre.
        public DateTime? FechaCierre { get; init; }
        public decimal? Contado { get; init; }
        public decimal? Diferencia => Contado - EfectivoEsperado;

        public static string DescribirDiferencia(decimal diferencia) => diferencia switch
        {
            > 0 => $"Sobrante de {diferencia:C2}",
            < 0 => $"Faltante de {-diferencia:C2}",
            _ => "Sin diferencia",
        };
    }

    // ── Movimientos manuales ──────────────────────────────────────

    /// <summary>Ingreso o egreso manual de una caja.</summary>
    public sealed class MovimientoCajaDTO
    {
        public int Id { get; init; }
        public DateTime Fecha { get; init; }
        public TipoMovimientoCaja Tipo { get; init; }
        public ConceptoMovimientoCaja Concepto { get; init; }
        public decimal Importe { get; init; }
        /// <summary>Con signo, para mostrar: los egresos en negativo.</summary>
        public decimal ImporteConSigno => Tipo == TipoMovimientoCaja.Egreso ? -Importe : Importe;
        public string? Detalle { get; init; }
        public string Descripcion => ConceptosCaja.Describir(Concepto) + (Detalle == null ? "" : $": {Detalle}");
        public string Usuario { get; init; } = "";
        public bool Anulado { get; init; }
        public DateTime? FechaAnulacion { get; init; }
        public string? MotivoAnulacion { get; init; }
        public string? UsuarioAnulacion { get; init; }
    }

    public sealed class MovimientosCajaDTO
    {
        public int CajaId { get; init; }
        public bool Abierta { get; init; }
        /// <summary>Efectivo que tiene que haber ahora; en una caja cerrada, el esperado que se guardó al cerrarla.</summary>
        public decimal EfectivoDisponible { get; init; }
        public IReadOnlyList<MovimientoCajaDTO> Movimientos { get; init; } = Array.Empty<MovimientoCajaDTO>();
    }

    // ── Historial de cajas cerradas ───────────────────────────────

    /// <summary>
    /// Criterios del historial de cajas cerradas. El período se aplica sobre la fecha de apertura (el día del
    /// turno). El usuario coincide si abrió o cerró la caja.
    /// </summary>
    public sealed class FiltroHistorialCajas
    {
        public DateTime? Desde { get; set; }
        public DateTime? Hasta { get; set; }
        public int? UsuarioId { get; set; }
    }

    /// <summary>Una caja cerrada en la grilla del historial. Los importes son la foto guardada al cerrar.</summary>
    public sealed class CajaHistorialDTO
    {
        public int Id { get; init; }
        public string Numero => $"#{Id}";
        public DateTime FechaApertura { get; init; }
        public string UsuarioApertura { get; init; } = "";
        public DateTime FechaCierre { get; init; }
        public string UsuarioCierre { get; init; } = "";
        public decimal MontoInicial { get; init; }
        public int CantidadVentas { get; init; }
        public decimal TotalVentas { get; init; }
        /// <summary>0 en las cajas cerradas antes de que se registraran.</summary>
        public decimal ReintegrosEfectivo { get; init; }
        /// <summary>0 en las cajas cerradas antes de que se registraran.</summary>
        public decimal IngresosEfectivo { get; init; }
        /// <summary>0 en las cajas cerradas antes de que se registraran.</summary>
        public decimal EgresosEfectivo { get; init; }
        /// <summary>0 en las cajas cerradas antes de que se registraran.</summary>
        public decimal DevolucionesEfectivo { get; init; }
        /// <summary>Cobros de cuenta corriente. 0 en las cajas cerradas antes de que se registraran.</summary>
        public decimal CobrosEfectivo { get; init; }
        public decimal CobrosOtrosMedios { get; init; }
        public decimal EfectivoEsperado { get; init; }
        public decimal EfectivoContado { get; init; }
        /// <summary>Contado − esperado: positivo = sobrante, negativo = faltante.</summary>
        public decimal Diferencia { get; init; }
        public string Resultado => ArqueoCajaDTO.DescribirDiferencia(Diferencia);
        public string? Observaciones { get; init; }
    }

    /// <summary>Usuario que abrió o cerró alguna caja (opciones del filtro por cajero).</summary>
    public sealed record UsuarioCajaDTO(int Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    /// <summary>Totales del historial filtrado (todas las páginas), calculados en SQL.</summary>
    public sealed class MetricasHistorialCajas
    {
        public int CantidadCajas { get; init; }
        public decimal TotalRecaudado { get; init; }
        /// <summary>Suma de sobrantes y faltantes: un sobrante puede tapar un faltante, por eso se informan aparte.</summary>
        public decimal DiferenciaNeta { get; init; }
        public decimal TotalFaltantes { get; init; }
        public int CajasConFaltante { get; init; }
    }

    public sealed class PaginaHistorialCajas
    {
        public IReadOnlyList<CajaHistorialDTO> Cajas { get; init; } = Array.Empty<CajaHistorialDTO>();
        public MetricasHistorialCajas Metricas { get; init; } = new();
        public int TotalRegistros => Metricas.CantidadCajas;
    }

    /// <summary>Detalle de una caja cerrada: desglose por medio de pago y observaciones del cierre.</summary>
    public sealed class CajaDetalleDTO
    {
        public CajaHistorialDTO Caja { get; init; } = new();
        public IReadOnlyList<TotalMedioCajaDTO> TotalesPorMedio { get; init; } = Array.Empty<TotalMedioCajaDTO>();
        public string? Observaciones => Caja.Observaciones;
        /// <summary>Devoluciones de la caja por medios distintos del efectivo (informativo).</summary>
        public decimal DevolucionesOtrosMedios { get; init; }
        /// <summary>
        /// Ventas de la caja anuladas después del cierre. El arqueo guardado no las descuenta (es una foto),
        /// pero conviene verlas al auditar.
        /// </summary>
        public int VentasAnuladasLuego { get; init; }
    }
}
