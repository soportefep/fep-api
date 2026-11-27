namespace FEP.Api.Seguridad;

/// <summary>
/// Políticas de autorización, una por superficie (las de cada permiso de gestión, en <see cref="Permisos"/>).
/// La pública y la de webhooks no tienen política: son anónimas y se protegen de otra forma.
/// </summary>
public static class Politicas
{
    /// <summary>Persona con sesión: jugador, técnico, árbitro o club.</summary>
    public const string UsuarioFep = "usuario-fep";

    /// <summary>Personal FEP o de federación, con segundo factor (2FA).</summary>
    public const string Gestion = "gestion";

    /// <summary>Integrador con client credentials ligado a una federación.</summary>
    public const string Partner = "partner";

    /// <summary>Integrador de la API antigua (Org_id/Secret_Key), solo en la fachada temporal.</summary>
    public const string Legacy = "legacy";
}
