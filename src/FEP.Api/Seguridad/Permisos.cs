namespace FEP.Api.Seguridad;

/// <summary>
/// Permisos de la superficie de gestión (claim <c>permiso</c> del token). Sustituyen al árbol
/// <c>SFEP_Usuarios_Niveles</c> × <c>SFEP_Usuarios_Permisos</c> de la gestión antigua. Cada acción de gestión exige
/// el suyo: <c>[Authorize(Policy = Permisos.Politica(Permisos.Fichas))]</c>.
/// </summary>
public static class Permisos
{
    public const string Fichas = "fichas";
    public const string Torneos = "torneos";
    public const string Rankings = "rankings";
    public const string Sanciones = "sanciones";
    public const string Banco = "banco";
    public const string Comunicaciones = "comunicaciones";
    public const string Portal = "portal";
    public const string Configuracion = "configuracion";
    public const string Informes = "informes";
    public const string Actas = "actas";
    public const string Clubes = "clubes";
    public const string Calendario = "calendario";
    public const string Formacion = "formacion";
    public const string Certificados = "certificados";
    public const string Elecciones = "elecciones";
    public const string Eventos = "eventos";

    /// <summary>Herramientas internas del personal: control horario, calendario laboral, notas.</summary>
    public const string Personal = "personal";

    /// <summary>Todos los permisos (se registra una política por cada uno).</summary>
    public static readonly IReadOnlyList<string> Todos =
    [
        Fichas, Torneos, Rankings, Sanciones, Banco, Comunicaciones, Portal, Configuracion, Informes, Actas,
        Clubes, Calendario, Formacion, Certificados, Elecciones, Eventos, Personal,
    ];

    /// <summary>Nombre de la política que exige un permiso.</summary>
    public static string Politica(string permiso) => "permiso:" + permiso;
}
