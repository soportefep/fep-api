namespace FEP.Contracts.Competicion;

/// <summary>Formulario de inscripción de un torneo del circuito inclusivo: se apunta una persona cada vez.</summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FinInscripcion">Cierre de la inscripción (hora de Madrid).</param>
/// <param name="Abierta">Se puede inscribir ahora.</param>
/// <param name="Motivo">Por qué no: <c>cancelado</c>, <c>cerrada</c> o <c>no-inclusivo</c>.</param>
/// <param name="Informacion">Información para la inscripción (HTML saneado).</param>
/// <param name="Condiciones">Condiciones de la inscripción (HTML saneado).</param>
/// <param name="Comunidades">Comunidades autónomas, para quien va en silla.</param>
public sealed record FormularioInclusivoDto(
    int IdTorneo, string Torneo, DateTime? FinInscripcion, bool Abierta, string? Motivo, string? Informacion, string? Condiciones,
    IReadOnlyList<ComunidadInclusivoDto> Comunidades);

/// <summary>Comunidad autónoma.</summary>
public sealed record ComunidadInclusivoDto(int Id, string Nombre);

/// <summary>Persona que se inscribe.</summary>
/// <param name="Tipo"><c>silla</c> (jugador/a en silla de ruedas) o <c>federado</c> (jugador/a con licencia de la FEP).</param>
/// <param name="Licencia">Federado/a: número de licencia de jugador/a.</param>
/// <param name="Dni">DNI o NIE.</param>
/// <param name="FechaNacimiento">Tiene que ser la de su ficha, si la hay.</param>
/// <param name="Nombre">En silla.</param>
/// <param name="Apellido1">En silla.</param>
/// <param name="Apellido2">En silla (opcional).</param>
/// <param name="Genero">En silla: <c>M</c> o <c>F</c>, para la ficha si hay que crearla.</param>
/// <param name="IdComunidad">En silla: comunidad autónoma, de la que salen la federación y el club si hay que crear la licencia.</param>
/// <param name="Movil">Opcional.</param>
/// <param name="Email">Opcional: ahí llega el resguardo.</param>
/// <param name="AceptaPrivacidad">Acepta la política de privacidad.</param>
public sealed record InscribirInclusivoDto(
    string? Tipo, int? Licencia, string? Dni, DateOnly? FechaNacimiento, string? Nombre, string? Apellido1, string? Apellido2,
    string? Genero, int? IdComunidad, string? Movil, string? Email, bool AceptaPrivacidad);

/// <summary>Inscripción hecha. No se paga.</summary>
/// <param name="IdInscripcion">Inscripción (<c>IdInsc</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Jugador">Quién se ha inscrito.</param>
/// <param name="Codigo">Código de inscripción, para eliminarla.</param>
/// <param name="LicenciaNueva">No tenía licencia: se le ha creado una, pendiente de que la tramite su federación.</param>
/// <param name="Resguardo">Se ha mandado el resguardo a su email.</param>
public sealed record InscripcionInclusivaDto(
    int IdInscripcion, int IdTorneo, string Torneo, string Jugador, string Codigo, bool LicenciaNueva, bool Resguardo);
