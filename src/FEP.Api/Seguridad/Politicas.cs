namespace FEP.Api.Seguridad;

/// <summary>
/// Políticas de autorización, una por superficie (las de cada permiso de gestión, en <see cref="Permisos"/>).
/// La pública y la de webhooks no tienen política: son anónimas y se protegen de otra forma. La fachada Legacy tampoco:
/// comprueba Org_id/Secret_Key en cada operación y responde el estado 001 de la API antigua.
/// </summary>
public static class Politicas
{
    /// <summary>Persona con sesión: jugador, técnico, árbitro o club.</summary>
    public const string UsuarioFep = "usuario-fep";

    /// <summary>Persona federada con sesión de Mi Portal (jugador, técnico o árbitro); nunca un club.</summary>
    public const string Federado = "federado";

    /// <summary>Club con sesión de Mi Club (rol club y su código en la claim «club»).</summary>
    public const string ClubSesion = "club-sesion";

    /// <summary>Personal FEP o de federación, con segundo factor (2FA).</summary>
    public const string Gestion = "gestion";

    /// <summary>Integrador con client credentials ligado a una federación.</summary>
    public const string Partner = "partner";
}
