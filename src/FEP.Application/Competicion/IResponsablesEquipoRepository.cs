namespace FEP.Application.Competicion;

/// <summary>Quién firma: el capitán/a o un coach de un equipo, un juez-árbitro del torneo o el coach de una pareja.</summary>
public enum RolResponsable
{
    Capitan,
    Coach,
    Arbitro,

    /// <summary>Coach de una o varias parejas de un torneo de parejas (SFEP_Inscripciones.Coach).</summary>
    CoachPareja,
}

/// <summary>
/// Capitán/a, coach o juez-árbitro con lo que hace falta para firmar sus autorizaciones y para su certificado.
/// </summary>
/// <param name="Id">El equipo (capitán/a y coach), la asignación del juez-árbitro (<c>IdJuez</c>) o, para el coach de una pareja, una inscripción (<c>IdInsc</c>) en la que es coach.</param>
/// <param name="Hueco">Coach: 1 a 5 (Coach, Coach2…Coach5); 0 en los demás.</param>
/// <param name="Licencia">Coach: licencia de técnico; juez-árbitro: la de juez-árbitro; capitán/a: la suya si la tiene (para el DNI).</param>
/// <param name="Dni">DNI de la ficha de esa licencia (el capitán/a sin licencia no lo tiene).</param>
/// <param name="Firmado">Ya ha firmado (su <c>FechaAceptacion…</c> no está vacía).</param>
/// <param name="Codigo">Capitán/a: el código del equipo (<c>Aleatorio</c>), con el que firma y pide el certificado.</param>
public sealed record ResponsableFila(
    RolResponsable Rol, int Id, int Hueco, int? Licencia, string? Nombre, string? Dni, bool Firmado, int IdTorneo, string? Torneo,
    int? Anio, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion, string? Club, string? Localidad, bool Sorteado,
    string? Equipo, string? Codigo);

/// <summary>
/// Firma de las autorizaciones y certificados del capitán/a y los coach de los equipos y de los jueces-árbitros de los
/// torneos por equipos (Camp_Equipos_Capitan_Firmar.asp, Camp_Equipos_Coach_Firmar.asp, Camp_Equipos_Arbitros_Firmar.asp
/// y sus PDF de gestion/).
/// </summary>
public interface IResponsablesEquipoRepository
{
    /// <summary>Capitán/a de un equipo no borrado de un torneo no borrado; <c>null</c> si no existe.</summary>
    Task<ResponsableFila?> CapitanAsync(int idEquipo, CancellationToken ct);

    /// <summary>Coach <paramref name="hueco"/> (1 a 5) de un equipo; <c>null</c> si no existe o ese hueco está vacío.</summary>
    Task<ResponsableFila?> CoachAsync(int idEquipo, int hueco, CancellationToken ct);

    /// <summary>Juez-árbitro asignado a un torneo (<c>SFEP_Torneos_Jueces</c> no borrado, con ficha); <c>null</c> si no existe.</summary>
    Task<ResponsableFila?> ArbitroAsync(int idJuez, CancellationToken ct);

    /// <summary>
    /// Coach de la inscripción de una pareja no borrada de un torneo no borrado: el primero (<c>Coach</c>, puesto 1) o el
    /// segundo (<c>Coach2</c>, puesto 2); <c>null</c> si no existe o no tiene ese coach.
    /// </summary>
    Task<ResponsableFila?> CoachParejaAsync(int idInsc, int puesto, CancellationToken ct);

    /// <summary>
    /// Si la clave personal (<c>SFEP_Fichas.ClaveMod</c>) de la ficha con esa licencia de técnico (coach) o de juez-árbitro
    /// es esa. Se compara en la BD.
    /// </summary>
    Task<bool> ClaveCorrectaAsync(RolResponsable rol, int licencia, string clave, CancellationToken ct);

    /// <summary>Firma del capitán/a (AceptaLOPDCapitan, AceptaFotosCapitan y FechaAceptacionCapitan).</summary>
    Task FirmarCapitanAsync(int idEquipo, bool aceptaImagenes, DateTime ahora, CancellationToken ct);

    /// <summary>
    /// Firma de un coach en todos los equipos del torneo donde es coach (en cualquiera de los cinco huecos), como
    /// Camp_Equipos_Coach_Firmar.asp.
    /// </summary>
    Task FirmarCoachAsync(int idTorneo, int licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct);

    /// <summary>
    /// Firma del coach de parejas en todas las inscripciones del torneo donde es coach (AceptaLOPDCoach y AceptaFotosCoach,
    /// o AceptaLOPDCoach2 y AceptaFotosCoach2 donde es el segundo), como Aceptar_Coach_Clausulas.asp y, en menores,
    /// Autorizaciones-Coach-Firmar.asp. La tabla de parejas no tiene columna para la fecha.
    /// </summary>
    Task FirmarCoachParejaAsync(int idTorneo, int licencia, bool aceptaImagenes, CancellationToken ct);

    /// <summary>Firma de un juez-árbitro en el torneo (todas sus asignaciones en él).</summary>
    Task FirmarArbitroAsync(int idTorneo, int licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct);
}
