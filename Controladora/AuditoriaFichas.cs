using Modelo;
using Modelo.Contexto;
using System.Globalization;

namespace Controladora
{
    /// <summary>
    /// Captura la trazabilidad de clientes y proveedores, con el mismo criterio que <see cref="AuditoriaLibros"/>:
    /// una fila por campo modificado, guardada en la misma transacción que el cambio.
    /// </summary>
    public static class AuditoriaFichas
    {
        /// <summary>Campos auditados de un cliente, en el orden en que se muestran.</summary>
        public static readonly IReadOnlyList<string> CamposCliente = new[]
        {
            "Tipo de documento", "Documento", "Nombre", "Teléfono", "Email", "Dirección", "Localidad", "Límite de crédito", "Estado",
        };

        /// <summary>Campos auditados de un proveedor, en el orden en que se muestran.</summary>
        public static readonly IReadOnlyList<string> CamposProveedor = new[]
        {
            "CUIT", "Razón social", "Contacto", "Teléfono", "Email", "Dirección", "Condición fiscal", "Observaciones", "Plazo de entrega", "Estado",
        };

        /// <summary>Valores del cliente como texto legible. Necesita la persona cargada.</summary>
        public static Dictionary<string, string?> Instantanea(Cliente c) => new()
        {
            ["Tipo de documento"] = c.CLI_TipoDocumento,
            ["Documento"] = Documento(c.CLI_TipoDocumento, c.CLI_Documento),
            ["Nombre"] = AuditoriaLibros.Vacio(c.CLI_Persona.PER_Nombre),
            ["Teléfono"] = AuditoriaLibros.Vacio(c.CLI_Persona.PER_Telefono),
            ["Email"] = AuditoriaLibros.Vacio(c.CLI_Persona.PER_Mail),
            ["Dirección"] = AuditoriaLibros.Vacio(c.CLI_Direccion),
            ["Localidad"] = AuditoriaLibros.Vacio(c.CLI_Localidad),
            ["Límite de crédito"] = AuditoriaLibros.Moneda(c.CLI_LimiteCredito),
            ["Estado"] = AuditoriaLibros.Estado(c.CLI_Activo),
        };

        /// <summary>Valores del proveedor como texto legible. Necesita la persona de contacto cargada.</summary>
        public static Dictionary<string, string?> Instantanea(Proveedor p) => new()
        {
            ["CUIT"] = Proveedor.FormatearCuit(p.PROV_CUIT),
            ["Razón social"] = AuditoriaLibros.Vacio(p.PROV_Empresa),
            ["Contacto"] = AuditoriaLibros.Vacio(p.PER_Proveedor.PER_Nombre),
            ["Teléfono"] = AuditoriaLibros.Vacio(p.PER_Proveedor.PER_Telefono),
            ["Email"] = AuditoriaLibros.Vacio(p.PER_Proveedor.PER_Mail),
            ["Dirección"] = AuditoriaLibros.Vacio(p.PROV_Direccion),
            ["Condición fiscal"] = AuditoriaLibros.Vacio(p.PROV_CondicionFiscal),
            ["Observaciones"] = AuditoriaLibros.Vacio(p.PROV_Observaciones),
            ["Plazo de entrega"] = p.PROV_PlazoEntregaDias is int d ? d.ToString(CultureInfo.InvariantCulture) + (d == 1 ? " día" : " días") : null,
            ["Estado"] = AuditoriaLibros.Estado(p.PROV_Activo),
        };

        public static string? Documento(string tipo, string? documento) =>
            tipo == TipoDocumento.CUIT ? Proveedor.FormatearCuit(documento) : AuditoriaLibros.Vacio(documento);

        /// <summary>Agrega al contexto los cambios del cliente (<paramref name="antes"/> null = alta, todavía sin ID).</summary>
        public static void Registrar(Libreria db, Cliente cliente, IReadOnlyDictionary<string, string?>? antes)
        {
            foreach (var f in Comparar(antes, Instantanea(cliente), CamposCliente))
            {
                f.AUF_Cliente = cliente;
                db.AuditoriaFichas.Add(f);
            }
        }

        /// <summary>Agrega al contexto los cambios del proveedor (<paramref name="antes"/> null = alta, todavía sin ID).</summary>
        public static void Registrar(Libreria db, Proveedor proveedor, IReadOnlyDictionary<string, string?>? antes)
        {
            foreach (var f in Comparar(antes, Instantanea(proveedor), CamposProveedor))
            {
                f.AUF_Proveedor = proveedor;
                db.AuditoriaFichas.Add(f);
            }
        }

        /// <summary>Fila de una baja o reactivación. Quien llama ya comprobó que el estado cambió.</summary>
        public static AuditoriaFicha CambioDeEstado(bool activo)
        {
            var fila = Fila(activo ? OperacionAuditoriaLibro.Reactivacion : OperacionAuditoriaLibro.Baja, DateTime.Now, Guid.NewGuid());
            (fila.AUF_Campo, fila.AUF_ValorAnterior, fila.AUF_ValorNuevo) = ("Estado", AuditoriaLibros.Estado(!activo), AuditoriaLibros.Estado(activo));
            return fila;
        }

        private static IEnumerable<AuditoriaFicha> Comparar(IReadOnlyDictionary<string, string?>? antes,
            IReadOnlyDictionary<string, string?> despues, IEnumerable<string> campos)
        {
            var (fecha, lote) = (DateTime.Now, Guid.NewGuid());
            foreach (var (campo, anterior, nuevo) in AuditoriaLibros.Diferencias(antes, despues, campos))
            {
                var fila = Fila(antes == null ? OperacionAuditoriaLibro.Alta : OperacionAuditoriaLibro.Modificacion, fecha, lote);
                (fila.AUF_Campo, fila.AUF_ValorAnterior, fila.AUF_ValorNuevo) = (campo, AuditoriaLibros.Recortar(anterior), AuditoriaLibros.Recortar(nuevo));
                yield return fila;
            }
        }

        private static AuditoriaFicha Fila(string operacion, DateTime fecha, Guid lote) => new()
        {
            AUF_Fecha = fecha, AUF_Lote = lote, AUF_Operacion = operacion,
            AUF_Usuario = AuditoriaLibros.Recortar(AuditoriaLibros.UsuarioActual, 100)!,
        };
    }
}
