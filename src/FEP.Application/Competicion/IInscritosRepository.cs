namespace FEP.Application.Competicion;

/// <summary>
/// Inscripción de una pareja (<c>SFEP_Inscripciones</c>) con la federación (abreviatura) de la licencia del último año de
/// cada jugador. Incluye datos personales (DNI, teléfono, email, fecha de nacimiento) y de pago: solo los usa la fachada
/// Legacy (Listado_Insc, Listado_Eliminados), como hoy; ninguna respuesta de la cara nueva los devuelve.
/// </summary>
public sealed record InscripcionFila(
    int IdInsc, DateTime? FechaInscripcion, DateTime? ModFecha, string? Genero, string? Categoria, string? Aleatorio,
    string? Wildcard, decimal? PtPareja, decimal? PtJug1, decimal? PtJug2,
    int? Jug1Licencia, string? Jug1Nombre, string? Jug1Apellido1, string? Jug1Dni, string? Jug1Telf, string? Jug1Email, string? Jug1FechaNac, string? Jug1Fed,
    int? Jug2Licencia, string? Jug2Nombre, string? Jug2Apellido1, string? Jug2Dni, string? Jug2Telf, string? Jug2Email, string? Jug2FechaNac, string? Jug2Fed,
    string? IdSunpadJug1, string? SunpadJug1, string? IdSunpadJug2, string? SunpadJug2, string? IdTpv, string? PagoTpv);

/// <summary>Orden y filtros del listado de inscritos (Listado_Insc).</summary>
public enum OrdenListadoInscritos
{
    /// <summary>Por categoría, género y puntos de la pareja (descendente), con los filtros opcionales.</summary>
    CategoriaGeneroPuntos,

    /// <summary>Por puntos de la pareja (descendente), con los filtros opcionales.</summary>
    Puntos,

    /// <summary>Sin filtros de categoría ni género y en el orden de inscripción.</summary>
    SinFiltros,
}

/// <summary>Técnico (coach) acreditado en un torneo.</summary>
public sealed record CoachFila(int IdLicencia, string? NombreCompleto);

/// <summary>Lectura de inscritos de un torneo (Inscritos, Listado_Insc, Listado_Eliminados, Coach_Autorizados).</summary>
public interface IInscritosRepository
{
    /// <summary>El torneo (sin filtro de borrado): si existe, su fin de inscripción y su año.</summary>
    Task<(bool Existe, DateTime? FechaInscripcion, int? Anio)> TorneoAsync(int idPrueba, CancellationToken ct);

    /// <summary>
    /// Inscripciones no borradas por puntos de la pareja: de un género y una categoría, o (con <paramref name="catLiga"/>)
    /// de una categoría de liga sin filtrar género.
    /// </summary>
    Task<IReadOnlyList<InscripcionFila>> InscritosAsync(int idPrueba, string? genero, string? categoria, int? catLiga, CancellationToken ct);

    /// <summary>Inscripciones no borradas con los filtros opcionales y el orden pedido.</summary>
    Task<IReadOnlyList<InscripcionFila>> ListadoAsync(int idPrueba, string? categoria, string? genero, OrdenListadoInscritos orden, CancellationToken ct);

    /// <summary>
    /// Inscripciones en el orden del sorteo de previas (por género, categoría y posición), con el género, la categoría,
    /// el código y la wildcard del sorteo (sin filtro de borrado, como el ASP).
    /// </summary>
    Task<IReadOnlyList<InscripcionFila>> SorteoAsync(int idPrueba, CancellationToken ct);

    /// <summary>Inscripciones borradas, de la más reciente a la más antigua.</summary>
    Task<IReadOnlyList<InscripcionFila>> EliminadasAsync(int idPrueba, CancellationToken ct);

    /// <summary>Técnicos con licencia T tramitada del año del torneo acreditados en sus inscripciones (también borradas).</summary>
    Task<IReadOnlyList<CoachFila>> CoachesAsync(int idPrueba, int? anio, CancellationToken ct);
}
