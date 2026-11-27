namespace FEP.Application.Comun;

/// <summary>
/// Quién hace la petición, según su token. Está centrado en la PERSONA (una ficha puede tener a la vez licencias de
/// jugador, técnico, árbitro, escolar o silla de ruedas), no en un «tipo de cuenta». Los casos de uso de <c>/me</c>
/// y de gestión lo usan para decidir sobre qué datos puede actuar.
/// </summary>
public interface IUsuarioActual
{
    bool Autenticado { get; }

    /// <summary>Identificador de la cuenta en FEP.Identity (claim <c>sub</c>).</summary>
    string? Id { get; }

    /// <summary>Nº de licencia de la persona (su ficha), si es un federado.</summary>
    string? Licencia { get; }

    /// <summary>Tipos de licencia vigentes de la persona: J, T, A, E, S.</summary>
    IReadOnlySet<string> TiposLicencia { get; }

    /// <summary>Club que gestiona (cuentas de club).</summary>
    string? IdClub { get; }

    /// <summary>
    /// Federación sobre la que actúa: 0 = FEP (ve todas), 1–22 = federaciones autonómicas. Toda consulta de gestión
    /// e integradores se filtra por ella: las federaciones son inquilinos independientes.
    /// </summary>
    int? IdFederacion { get; }

    /// <summary>Personal de la FEP (federación 0).</summary>
    bool EsFep { get; }

    bool TieneRol(string rol);

    /// <summary>Tiene un permiso de gestión concreto (fichas, torneos, banco…).</summary>
    bool TienePermiso(string permiso);
}
