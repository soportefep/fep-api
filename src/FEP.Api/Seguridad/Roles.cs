namespace FEP.Api.Seguridad;

/// <summary>
/// Roles que emite FEP.Identity en el token. Los asigna la FEP, nunca la persona. Una misma persona puede tener
/// varios a la vez (p. ej. jugador y árbitro): salen de los tipos de licencia vigentes de su ficha.
/// </summary>
public static class Roles
{
    /// <summary>Licencia de jugador/a vigente (tipos J, E escolar y S silla de ruedas).</summary>
    public const string Jugador = "jugador";

    /// <summary>Licencia de técnico/a o entrenador/a vigente (tipo T).</summary>
    public const string Tecnico = "tecnico";

    /// <summary>Licencia de juez-árbitro vigente (tipo A).</summary>
    public const string Arbitro = "arbitro";

    /// <summary>Cuenta de un club.</summary>
    public const string Club = "club";

    /// <summary>Personal de una federación autonómica: solo ve y gestiona su federación.</summary>
    public const string FederacionAutonomica = "federacion-autonomica";

    /// <summary>Personal de la FEP: ve todas las federaciones; lo que puede hacer lo limitan sus permisos.</summary>
    public const string PersonalFep = "personal-fep";

    /// <summary>Administración técnica de la FEP: todos los permisos (usuarios, permisos, configuración).</summary>
    public const string AdminFep = "admin-fep";
}
