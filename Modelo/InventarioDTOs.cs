using System;
using System.Collections.Generic;
using System.Text;

namespace Modelo
{
    #region Inventario

    public enum EstadoStock
    {
        Normal,
        /// <summary>Stock ≤ punto de reposición: hay que pedir.</summary>
        AReponer,
        /// <summary>Stock ≤ stock mínimo.</summary>
        Critico,
        /// <summary>Stock = 0.</summary>
        Agotado,
    }

    public enum FiltroEstadoStock
    {
        Todos,
        /// <summary>Agotados + críticos + a reponer.</summary>
        RequierenReposicion,
        /// <summary>Agotados + críticos.</summary>
        BajoMinimo,
        Agotados,
        /// <summary>Requieren reposición y todavía no se pidió todo lo que hace falta.</summary>
        FaltaPedir,
    }

    public sealed class FiltroInventario
    {
        /// <summary>Busca en ISBN, título, autor y editorial.</summary>
        public string? Texto { get; set; }
        public int? GeneroId { get; set; }
        public int? ProveedorId { get; set; }
        public FiltroEstadoStock Estado { get; set; } = FiltroEstadoStock.Todos;
    }

    /// <summary>Fila de la grilla de inventario. Se arma con una única proyección (sin N+1).</summary>
    public sealed class ProductoInventarioDTO
    {
        public int LibroId { get; set; }
        public string? Codigo { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public string Autor { get; set; } = string.Empty;
        public string Categoria { get; set; } = string.Empty;
        public int? ProveedorHabitualId { get; set; }
        public string? ProveedorHabitual { get; set; }
        public int Stock { get; set; }
        public int StockMinimo { get; set; }
        public int PuntoReposicion { get; set; }
        public int StockOptimo { get; set; }
        public decimal PrecioCosto { get; set; }
        public decimal PrecioVenta { get; set; }
        /// <summary>Unidades ya pedidas en órdenes activas que todavía no llegaron.</summary>
        public int EnPedido { get; set; }

        public EstadoStock Estado => Calcular(Stock, StockMinimo, PuntoReposicion);

        public string EstadoTexto => Estado switch
        {
            EstadoStock.Agotado => "Sin stock",
            EstadoStock.Critico => "Crítico",
            EstadoStock.AReponer => "A reponer",
            _ => "Normal",
        };

        /// <summary>Cantidad para llegar al stock óptimo, descontando lo que ya está pedido.</summary>
        public int CantidadSugerida => Math.Max(0, StockOptimo - Stock - EnPedido);

        public decimal ValorCosto => Stock * PrecioCosto;

        public static EstadoStock Calcular(int stock, int minimo, int puntoReposicion) =>
            stock <= 0 ? EstadoStock.Agotado
            : stock <= minimo ? EstadoStock.Critico
            : stock <= puntoReposicion ? EstadoStock.AReponer
            : EstadoStock.Normal;
    }

    /// <summary>Indicadores de la cabecera del inventario (sobre todo el catálogo, no sólo lo filtrado).</summary>
    public sealed class ResumenInventarioDTO
    {
        public int Total { get; set; }
        public int Normales { get; set; }
        public int AReponer { get; set; }
        public int Criticos { get; set; }
        public int Agotados { get; set; }
        public decimal ValorCosto { get; set; }
    }

    public enum TipoAjusteStock
    {
        /// <summary>Entra mercadería fuera de una orden (devolución, hallazgo...).</summary>
        Ingreso,
        /// <summary>Sale mercadería que no es venta (rotura, deterioro, pérdida...).</summary>
        Egreso,
        /// <summary>Se fija el stock al valor contado físicamente.</summary>
        ConteoFisico,
    }

    public sealed class AjusteStockSolicitud
    {
        public int LibroId { get; init; }
        public TipoAjusteStock Tipo { get; init; }
        /// <summary>Unidades a ingresar/egresar, o stock contado si es conteo físico.</summary>
        public int Cantidad { get; init; }
        public string Motivo { get; init; } = string.Empty;
        public string? Observacion { get; init; }
        public string Usuario { get; init; } = string.Empty;
    }

    public sealed class ParametrosStockSolicitud
    {
        public int LibroId { get; init; }
        public int StockMinimo { get; init; }
        public int PuntoReposicion { get; init; }
        public int StockOptimo { get; init; }
    }

    /// <summary>Mínimo, punto de reposición y óptimo de un libro.</summary>
    public sealed record ParametrosStock(int Minimo, int Punto, int Optimo)
    {
        public bool EsValido => 0 <= Minimo && Minimo <= Punto && Punto <= Optimo && Optimo > 0;
    }

    /// <summary>Los tres números con los que se sugieren los parámetros de stock. No se guardan.</summary>
    /// <param name="PeriodoDias">Últimos días completos de ventas que se miran.</param>
    /// <param name="MargenDias">Días de venta que se guardan por si el proveedor se demora.</param>
    /// <param name="CoberturaDias">Para cuántos días de venta se compra.</param>
    public sealed record CriterioReposicion(int PeriodoDias = 90, int MargenDias = 7, int CoberturaDias = 30)
    {
        public const int PeriodoMinimo = 30, PeriodoMaximo = 365, MargenMaximo = 60, CoberturaMinima = 7, CoberturaMaxima = 180;

        /// <summary>Qué número está fuera de sus límites, o null si están bien.</summary>
        public string? Error =>
            PeriodoDias is < PeriodoMinimo or > PeriodoMaximo ? $"El período de ventas debe estar entre {PeriodoMinimo} y {PeriodoMaximo} días."
            : MargenDias is < 0 or > MargenMaximo ? $"El margen debe estar entre 0 y {MargenMaximo} días."
            : CoberturaDias is < CoberturaMinima or > CoberturaMaxima ? $"La cobertura debe estar entre {CoberturaMinima} y {CoberturaMaxima} días."
            : null;
    }

    /// <summary>Lo que se vende de un libro y los parámetros que convendrían, para comparar con los actuales.</summary>
    public sealed class SugerenciaParametrosDTO
    {
        public int LibroId { get; init; }
        public string Titulo { get; init; } = string.Empty;
        public string? Proveedor { get; init; }
        /// <summary>El que tiene cargado el proveedor en su ficha.</summary>
        public int? PlazoEntregaDias { get; init; }
        /// <summary>Lo que tarda según sus entregas; null si son pocas para saberlo.</summary>
        public PlazoReal? PlazoReal { get; init; }
        /// <summary>El plazo con el que se calcula: el cargado o, si falta, el real.</summary>
        public int? PlazoUsado => PlazoEntregaDias ?? PlazoReal?.Dias;
        public string? AvisoPlazo => (PlazoEntregaDias, PlazoReal) switch
        {
            (null, { } real) => $"Sin plazo cargado: tarda {PlazoReal.EnDias(real.Dias)}.",
            (int cargado, { } real) when cargado < real.Dias => $"Plazo cargado: {PlazoReal.EnDias(cargado)}; tarda {real.Dias}.",
            _ => null,
        };
        /// <summary>Unidades vendidas en el período menos las devueltas de esas ventas.</summary>
        public int Vendidas { get; init; }
        public ParametrosStock Actual { get; init; } = new(0, 0, 0);
        /// <summary>null si no hay datos suficientes: <see cref="Aviso"/> dice por qué.</summary>
        public ParametrosStock? Sugerido { get; init; }
        public string? Aviso { get; set; }

        public bool HayCambios => Sugerido != null && Sugerido != Actual;
        public string Minimo => Comparar(Actual.Minimo, Sugerido?.Minimo);
        public string Punto => Comparar(Actual.Punto, Sugerido?.Punto);
        public string Optimo => Comparar(Actual.Optimo, Sugerido?.Optimo);

        private static string Comparar(int actual, int? sugerido) => sugerido is int s && s != actual ? $"{actual} → {s}" : actual.ToString();
    }

    /// <summary>Cambio elegido en la lista. <see cref="Actual"/> es lo que se vio: si ya no coincide, ese libro no se toca.</summary>
    public sealed record CambioParametros(int LibroId, string Titulo, ParametrosStock Actual, ParametrosStock Nuevo);

    public sealed class MovimientoStockDTO
    {
        public DateTime Fecha { get; set; }
        public string Tipo { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public int StockAnterior { get; set; }
        public int StockResultante { get; set; }
        public string? Motivo { get; set; }
        public string? Observacion { get; set; }
        public string? Referencia { get; set; }
        public string? Usuario { get; set; }
    }

    /// <summary>Proveedor asociado a un libro, con su contacto y el precio pactado.</summary>
    public sealed class ProveedorDeLibroDTO
    {
        public string Empresa { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public decimal PrecioCompra { get; set; }
        /// <summary>"Elegido", "Por precio", "Inactivo" o vacío.</summary>
        public string Habitual { get; set; } = string.Empty;
    }

    /// <summary>Otro proveedor vende el libro bastante más barato que el habitual.</summary>
    public sealed record MejorPrecioDTO(string Titulo, string Proveedor, decimal Precio, decimal PrecioHabitual);

    /// <summary>Opción simple para combos (géneros, proveedores).</summary>
    public sealed record OpcionDTO(int Id, string Nombre)
    {
        public override string ToString() => Nombre;
    }

    #endregion

    #region Órdenes de reposición

    public sealed class FiltroOrdenes
    {
        /// <summary>null = todas; "ACTIVAS" = las que todavía esperan mercadería; "ATRASADAS" = ya pasó su fecha prometida; o un estado puntual.</summary>
        public string? Estado { get; set; } = "ACTIVAS";
        public int? ProveedorId { get; set; }
    }

    /// <summary>Fila del listado de órdenes.</summary>
    public sealed class OrdenReposicionDTO
    {
        public int OrdenId { get; set; }
        public int Version { get; set; }
        public string Numero => OrdenReposicion.FormatearNumero(OrdenId);
        public DateTime Fecha { get; set; }
        public string Proveedor { get; set; } = string.Empty;
        public string EstadoCodigo { get; set; } = string.Empty;
        public string Estado => EstadoOrden.Descripcion(EstadoCodigo);
        public int Items { get; set; }
        public int Unidades { get; set; }
        public int UnidadesRecibidas { get; set; }
        public decimal TotalEstimado { get; set; }
        public string? Usuario { get; set; }
        public DateTime? FechaRecepcion { get; set; }
        public DateTime? FechaPrometida { get; set; }
        public int DiasAtraso => OrdenReposicion.DiasDeAtraso(EstadoCodigo, FechaPrometida, DateTime.Today);
    }

    public sealed class ProveedorContactoDTO
    {
        public int ProveedorId { get; set; }
        public string Empresa { get; set; } = string.Empty;
        public string Contacto { get; set; } = string.Empty;
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public bool Activo { get; set; } = true;
        public int? PlazoEntregaDias { get; set; }
        public PlazoReal? PlazoReal { get; set; }

        public override string ToString() =>
            (string.IsNullOrWhiteSpace(Empresa) ? Contacto : $"{Empresa} ({Contacto})") + (Activo ? "" : " — INACTIVO");
    }

    /// <summary>Línea de la orden tal como la edita el formulario.</summary>
    public sealed class ItemOrdenDTO
    {
        public int? DetalleId { get; set; }
        public int LibroId { get; set; }
        public string? Codigo { get; set; }
        public string Titulo { get; set; } = string.Empty;
        public int StockActual { get; set; }
        public int StockOptimo { get; set; }
        public int CantidadPedida { get; set; }
        public decimal CostoUnitario { get; set; }
        public decimal Subtotal => CantidadPedida * CostoUnitario;

        /// <summary>Lo que ya entró en entregas anteriores.</summary>
        public int YaRecibida { get; set; }
        public int Pendiente => DetalleOrdenReposicion.Pendiente(CantidadPedida, YaRecibida);

        /// <summary>Costo de la última entrega vigente de este libro en la orden, o null si no hay ninguna.</summary>
        public decimal? UltimoCosto { get; set; }
        /// <summary>Costo que se propone al recibir: si una entrega anterior vino a otro precio, vale ese y no el pactado.</summary>
        public decimal CostoEsperado => UltimoCosto ?? CostoUnitario;

        // Entrega que se está cargando (null si no se está recibiendo).
        public int? CantidadARecibir { get; set; }
        public decimal? CostoARecibir { get; set; }
    }

    /// <summary>Un correo que salió hacia el proveedor.</summary>
    public sealed class EnvioOrdenDTO
    {
        public DateTime Fecha { get; set; }
        public string Tipo { get; set; } = TipoEnvioOrden.Pedido;
        public string TipoTexto => TipoEnvioOrden.Describir(Tipo);
        public string? Usuario { get; set; }
        public string? Email { get; set; }
        public string? Nota { get; set; }
    }

    /// <summary>Orden completa (cabecera + ítems) para abrirla en el formulario.</summary>
    public sealed class OrdenReposicionDetalleDTO
    {
        public int OrdenId { get; set; }
        public int Version { get; set; }
        public string Numero => OrdenReposicion.FormatearNumero(OrdenId);
        public DateTime Fecha { get; set; }
        public int ProveedorId { get; set; }
        public string EstadoCodigo { get; set; } = EstadoOrden.Pendiente;
        public string? Usuario { get; set; }
        public string? Observaciones { get; set; }
        public DateTime? FechaRecepcion { get; set; }
        public string? UsuarioRecepcion { get; set; }
        public string? MotivoCancelacion { get; set; }
        /// <summary>Por qué se cerró sin que llegara todo.</summary>
        public string? MotivoCierre { get; set; }
        /// <summary>Suma de las entregas vigentes, cada una a su costo.</summary>
        public decimal MontoRecibido { get; set; }
        /// <summary>null si nunca se le mandó un correo por esta orden.</summary>
        public EnvioOrdenDTO? UltimoEnvio { get; set; }
        /// <summary>El pedido ya salió por correo (un reclamo no cuenta).</summary>
        public bool PedidoEnviado { get; set; }
        /// <summary>Cuándo se emitió; si todavía no se emitió, cuándo se creó.</summary>
        public DateTime FechaPedido { get; set; }
        public DateTime? FechaPrometida { get; set; }
        /// <summary>La primera que prometió; difiere de <see cref="FechaPrometida"/> si se reprogramó.</summary>
        public DateTime? FechaPrometidaOriginal { get; set; }
        public string? MotivoCambioFecha { get; set; }
        public string? UsuarioCambioFecha { get; set; }
        public int DiasAtraso => OrdenReposicion.DiasDeAtraso(EstadoCodigo, FechaPrometida, DateTime.Today);
        /// <summary>true si hubo alguna entrega, aunque estén todas anuladas.</summary>
        public bool TieneRecepciones { get; set; }
        public List<ItemOrdenDTO> Items { get; set; } = new();
    }

    /// <summary>Datos para crear o actualizar una orden en estado Pendiente.</summary>
    public sealed class GuardarOrdenSolicitud
    {
        /// <summary>null = orden nueva.</summary>
        public int? OrdenId { get; init; }
        /// <summary>Versión que vio el usuario al abrirla (no cuenta si es nueva).</summary>
        public int Version { get; init; }
        public int ProveedorId { get; init; }
        public string? Observaciones { get; init; }
        public IReadOnlyList<(int LibroId, int Cantidad, decimal CostoUnitario)> Items { get; init; } = Array.Empty<(int, int, decimal)>();
    }

    public sealed class RecepcionOrdenSolicitud
    {
        public int OrdenId { get; init; }
        public int Version { get; init; }
        /// <summary>Número de remito (opcional).</summary>
        public string? Remito { get; init; }
        /// <summary>Si es true, actualiza el último costo del libro y el precio del proveedor cuando varió.</summary>
        public bool ActualizarCostos { get; init; } = true;
        public IReadOnlyList<(int DetalleId, int CantidadRecibida, decimal CostoRecibido)> Lineas { get; init; } = Array.Empty<(int, int, decimal)>();
    }

    /// <summary>Una entrega ya registrada, con su detalle.</summary>
    public sealed class RecepcionDTO
    {
        public int RecepcionId { get; set; }
        public DateTime Fecha { get; set; }
        public string? Usuario { get; set; }
        public string? Remito { get; set; }
        public bool Anulada { get; set; }
        public DateTime? FechaAnulacion { get; set; }
        public string? UsuarioAnulacion { get; set; }
        public string? MotivoAnulacion { get; set; }
        public string Situacion => Anulada ? "Anulada" : string.Empty;
        /// <summary>Le cambió el costo a algún libro: se pueden revisar sus precios de venta.</summary>
        public bool CambioCostos { get; set; }
        public List<LineaRecepcionDTO> Lineas { get; set; } = new();
        public int Unidades => Lineas.Sum(l => l.Cantidad);
        public decimal Monto => Lineas.Sum(l => l.Subtotal);
    }

    public sealed class LineaRecepcionDTO
    {
        public string Titulo { get; set; } = string.Empty;
        public int Cantidad { get; set; }
        public decimal Costo { get; set; }
        public int StockActual { get; set; }
        public decimal Subtotal => Cantidad * Costo;
    }

    /// <summary>Borradores creados (todos o ninguno). Si <see cref="Error"/> no es null, no se creó ninguno.</summary>
    public sealed record ResultadoBorradores(IReadOnlyList<int> Ordenes, IReadOnlyList<string> SinProveedor, string? Error);

    /// <summary>Resultado de una operación de inventario/órdenes. Si falla, <see cref="Mensaje"/> es apto para el usuario.</summary>
    public sealed class ResultadoOperacion
    {
        public bool Exito { get; private init; }
        public string Mensaje { get; private init; } = string.Empty;
        public int Id { get; private init; }
        public bool Desactualizada { get; private init; }
        /// <summary>Entrega recién registrada que cambió algún costo: hay precios de venta para revisar.</summary>
        public int? PreciosARevisar { get; private init; }

        public static ResultadoOperacion Ok(int id = 0, string mensaje = "", int? preciosARevisar = null) =>
            new() { Exito = true, Id = id, Mensaje = mensaje, PreciosARevisar = preciosARevisar };
        public static ResultadoOperacion Error(string mensaje) => new() { Exito = false, Mensaje = mensaje };
        /// <summary>No se hizo porque otro usuario cambió los datos: hay que recargarlos.</summary>
        public static ResultadoOperacion Conflicto(string mensaje) => new() { Exito = false, Desactualizada = true, Mensaje = mensaje };
    }

    #endregion
}
