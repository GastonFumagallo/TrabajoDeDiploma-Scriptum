using Modelo;
using Modelo.Seguridad;
using System.Globalization;

namespace Controladora
{
    /// <summary>
    /// Captura la trazabilidad de usuarios y grupos: qué datos cambiaron y qué permisos o grupos se agregaron o quitaron.
    /// Quien guarda toma una <see cref="Instantanea(Grupo, string?)"/> antes y otra después, y agrega las filas al mismo
    /// contexto, así se guardan en la misma transacción que el cambio.
    /// </summary>
    public static class AuditoriaPermisos
    {
        public const string CampoPermiso = "Permiso";
        public const string CampoGrupo = "Grupo";

        /// <summary>Datos auditados de un usuario, en el orden en que se muestran. Las claves no están y no deben estar.</summary>
        public static readonly IReadOnlyList<string> CamposUsuario = new[] { "Nombre completo", "DNI", "Email", "Teléfono", "Estado" };

        /// <summary>Datos auditados de un grupo, en el orden en que se muestran.</summary>
        public static readonly IReadOnlyList<string> CamposGrupo = new[] { "Nombre", "Descripción", "Estado" };

        /// <summary>Datos y accesos de un usuario o grupo en un momento. Los grupos y permisos van por ID, con su nombre.</summary>
        public sealed record Foto(string Tipo, string Nombre, IReadOnlyDictionary<string, string?> Datos,
            IReadOnlyDictionary<int, string> Grupos, IReadOnlyDictionary<int, string> Permisos);

        /// <summary>Necesita la persona, los grupos y las acciones cargados.</summary>
        public static Foto Instantanea(Usuario u, bool activo) => new(TipoAcceso.Usuario, u.USU_Nombre, new Dictionary<string, string?>
        {
            ["Nombre completo"] = AuditoriaLibros.Vacio(u.USU_Persona.PER_Nombre),
            ["DNI"] = u.USU_Persona.PER_DNI > 0 ? u.USU_Persona.PER_DNI.ToString(CultureInfo.InvariantCulture) : null,
            ["Email"] = AuditoriaLibros.Vacio(u.USU_Mail),
            ["Teléfono"] = AuditoriaLibros.Vacio(u.USU_Persona.PER_Telefono),
            ["Estado"] = AuditoriaLibros.Estado(activo),
        }, u.Grupos.ToDictionary(g => g.GRU_ID, g => g.GRU_Nombre), Permisos(u.Acciones));

        /// <summary>Necesita las acciones cargadas.</summary>
        public static Foto Instantanea(Grupo g, string? estado) => new(TipoAcceso.Grupo, g.GRU_Nombre, new Dictionary<string, string?>
        {
            ["Nombre"] = AuditoriaLibros.Vacio(g.GRU_Nombre),
            ["Descripción"] = AuditoriaLibros.Vacio(g.GRU_Descripcion),
            ["Estado"] = estado,
        }, new Dictionary<int, string>(), Permisos(g.Acciones));

        /// <summary>La cuenta está activa salvo que su estado diga lo contrario (las muy viejas no lo tienen). Necesita el estado cargado.</summary>
        public static bool EstaActivo(Usuario u) => u.Estado_Usuario?.EST_USU_Nombre != Estado_Usuario.Inactivo;

        private static Dictionary<int, string> Permisos(IEnumerable<Accion> acciones) => acciones.ToDictionary(a => a.ACC_ID, a => a.ACC_Nombre);

        /// <summary>
        /// Una fila por cada diferencia. <paramref name="antes"/> null = alta; <paramref name="despues"/> null = eliminación.
        /// </summary>
        public static List<AuditoriaPermiso> Comparar(int id, Foto? antes, Foto? despues)
        {
            var foto = despues ?? antes ?? throw new ArgumentNullException(nameof(antes));
            var (fecha, lote, usuario) = (DateTime.Now, Guid.NewGuid(), AuditoriaLibros.Recortar(AuditoriaLibros.UsuarioActual, 100)!);
            var filas = new List<AuditoriaPermiso>();

            void Agregar(string operacion, string campo, int? elemento, string? anterior, string? nuevo) => filas.Add(new AuditoriaPermiso
            {
                AUP_Tipo = foto.Tipo, AUP_RegistroId = id, AUP_Nombre = foto.Nombre,
                AUP_Fecha = fecha, AUP_Lote = lote, AUP_Usuario = usuario,
                AUP_Operacion = antes == null ? OperacionAuditoriaLibro.Alta : despues == null ? OperacionAuditoriaPermiso.Eliminacion : operacion,
                AUP_Campo = campo, AUP_ElementoId = elemento,
                AUP_ValorAnterior = AuditoriaLibros.Recortar(anterior), AUP_ValorNuevo = AuditoriaLibros.Recortar(nuevo),
            });

            void Elementos(string campo, IReadOnlyDictionary<int, string>? previos, IReadOnlyDictionary<int, string>? nuevos, string agregado, string quitado)
            {
                foreach (var (elemento, nombre) in Faltan(nuevos, previos)) Agregar(agregado, campo, elemento, null, nombre);
                foreach (var (elemento, nombre) in Faltan(previos, nuevos)) Agregar(quitado, campo, elemento, nombre, null);
            }

            foreach (var (campo, anterior, nuevo) in AuditoriaLibros.Diferencias(antes?.Datos, despues?.Datos ?? new Dictionary<string, string?>(),
                         foto.Tipo == TipoAcceso.Usuario ? CamposUsuario : CamposGrupo))
                Agregar(OperacionDelDato(foto.Tipo, campo, nuevo), campo, null, anterior, nuevo);
            Elementos(CampoGrupo, antes?.Grupos, despues?.Grupos, OperacionAuditoriaPermiso.GrupoAgregado, OperacionAuditoriaPermiso.GrupoQuitado);
            Elementos(CampoPermiso, antes?.Permisos, despues?.Permisos, OperacionAuditoriaPermiso.PermisoAgregado, OperacionAuditoriaPermiso.PermisoQuitado);
            return filas;
        }

        /// <summary>Dar de baja una cuenta desde su ficha es la misma operación que hacerlo desde el listado.</summary>
        private static string OperacionDelDato(string tipo, string campo, string? nuevo) =>
            tipo != TipoAcceso.Usuario || campo != "Estado" ? OperacionAuditoriaLibro.Modificacion
            : nuevo == AuditoriaLibros.Estado(true) ? OperacionAuditoriaLibro.Reactivacion : OperacionAuditoriaLibro.Baja;

        private static IEnumerable<KeyValuePair<int, string>> Faltan(IReadOnlyDictionary<int, string>? en, IReadOnlyDictionary<int, string>? respectoDe) =>
            (en ?? new Dictionary<int, string>()).Where(e => respectoDe?.ContainsKey(e.Key) != true).OrderBy(e => e.Value, StringComparer.CurrentCulture);

        /// <summary>Detalle corto para la bitácora: "Vendedores · Descripción · 1 permiso agregado, 1 quitado".</summary>
        public static string Resumir(IReadOnlyList<AuditoriaPermiso> filas)
        {
            var partes = new List<string> { filas[0].AUP_Nombre };
            // En un alta o una eliminación los datos están todos: nombrarlos no dice nada.
            var datos = filas.Where(f => f.AUP_ElementoId == null && f.AUP_Operacion is not (OperacionAuditoriaLibro.Alta or OperacionAuditoriaPermiso.Eliminacion))
                .Select(f => f.AUP_Campo).ToList();
            if (datos.Count > 0) partes.Add(string.Join(", ", datos));
            foreach (var (campo, uno, varios) in new[] { (CampoGrupo, "grupo", "grupos"), (CampoPermiso, "permiso", "permisos") })
            {
                int agregados = filas.Count(f => f.AUP_Campo == campo && f.AUP_ValorNuevo != null && f.AUP_ElementoId != null);
                int quitados = filas.Count(f => f.AUP_Campo == campo && f.AUP_ValorNuevo == null && f.AUP_ElementoId != null);
                var cuentas = new List<string>();
                if (agregados > 0) cuentas.Add($"{agregados} {(agregados == 1 ? uno + " agregado" : varios + " agregados")}");
                if (quitados > 0) cuentas.Add($"{quitados} {(agregados > 0 ? "" : (quitados == 1 ? uno : varios) + " ")}{(quitados == 1 ? "quitado" : "quitados")}");
                if (cuentas.Count > 0) partes.Add(string.Join(", ", cuentas));
            }
            return string.Join(" · ", partes);
        }

        /// <summary>
        /// Un renglón "Sí / No" por cada grupo o permiso que tiene o tuvo. El original sale de deshacer los cambios desde el estado actual.
        /// </summary>
        /// <param name="ascendente">Filas de un solo usuario o grupo, de la más vieja a la más nueva.</param>
        public static IEnumerable<EstadoCampoDTO> EstadoDeElementos(IReadOnlyList<AuditoriaPermiso> ascendente, string campo, IReadOnlyDictionary<int, string> actual)
        {
            var cambios = ascendente.Where(f => f.AUP_Campo == campo && f.AUP_ElementoId != null).ToLookup(f => f.AUP_ElementoId!.Value);
            return cambios.Select(g => g.Key).Union(actual.Keys).Select(id =>
            {
                var propios = cambios[id].ToList();
                // Si lo primero que se registró fue agregarlo, antes no lo tenía. Lo que vino con el alta sí es original.
                bool original = propios.Count == 0 || propios[0].AUP_ValorNuevo == null || propios[0].AUP_Operacion == OperacionAuditoriaLibro.Alta;
                return new EstadoCampoDTO
                {
                    Campo = $"{campo} {(actual.TryGetValue(id, out var nombre) ? nombre : propios[^1].AUP_ValorNuevo ?? propios[^1].AUP_ValorAnterior)}",
                    Original = original ? "Sí" : "No",
                    Actual = actual.ContainsKey(id) ? "Sí" : "No",
                    Cambios = propios.Count(f => f.AUP_Operacion != OperacionAuditoriaLibro.Alta),
                };
            }).OrderBy(e => e.Campo, StringComparer.CurrentCulture);
        }
    }
}
