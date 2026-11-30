namespace FEP.Application.Competicion;

/// <summary>Prueba del calendario de una federación (<c>SFEP_Calendario</c>).</summary>
public sealed record CalendarioFila(DateTime FechaIni, DateTime? FechaFin, string? Campeonato, string? Sede, string? Categoria);

/// <summary>Torneo en un listado (<c>SFEP_Torneos</c> con el nombre de su club).</summary>
public sealed record TorneoFila(
    int IdPrueba, int IdFederacion, string? Torneo, string? Club, DateTime? FechaInicio, DateTime? FechaFin,
    DateTime? FechaInscripcion, string? TipoTorneo, string? ModalidadTorneo, string? Ciudad);

/// <summary>Filtro del listado de torneos visibles y no borrados (como Listado_Torneos).</summary>
/// <param name="Liga">«S» solo ligas por equipos; «N» el resto.</param>
/// <param name="Modalidad">Modalidad exacta, o <c>null</c> para todas.</param>
/// <param name="Tipo">Tipo de torneo exacto (PAREJAS, EQUIPOS…), o <c>null</c> para todos.</param>
public sealed record FiltroTorneos(int IdFederacion, int Anio, string Liga, string? Modalidad, string? Tipo);

/// <summary>Año de nacimiento de una ficha: <c>Vacia</c> si la fecha es «»; <c>Anio</c> nulo si es NULL o no se entiende.</summary>
public sealed record NacimientoFila(bool Vacia, int? Anio);

/// <summary>Categoría de un torneo (<c>SFEP_Torneos_Desglose</c>) con el año inicial de su categoría de menores.</summary>
public sealed record CategoriaTorneoFila(string? Tipo, string? Descripcion, int? AnoInicial);

/// <summary>
/// Lectura de competición (calendario, torneos y categorías). Origen: Calendario, Listado_Torneos, Categorias_Torneo y
/// TorneosFinalizadosJugador de la API antigua (docs/api-antigua/competicion.md).
/// </summary>
public interface ICompeticionRepository
{
    /// <summary>Si existe la federación.</summary>
    Task<bool> FederacionExisteAsync(int idFederacion, CancellationToken ct);

    /// <summary>
    /// Calendario visible de una federación y un año (con fecha de inicio), por fecha de inicio. <paramref name="categoria"/>
    /// se compara tal cual con la intercalación de la BD (la fachada la pasa ya en mayúsculas, como el ASP).
    /// </summary>
    Task<IReadOnlyList<CalendarioFila>> CalendarioAsync(int idFederacion, int anio, string? categoria, CancellationToken ct);

    /// <summary>Torneos visibles y no borrados, por fecha de fin de inscripción descendente.</summary>
    Task<IReadOnlyList<TorneoFila>> TorneosAsync(FiltroTorneos filtro, CancellationToken ct);

    /// <summary>
    /// Torneos de parejas visibles y no borrados de una federación o de la FEP (0) terminados antes de
    /// <paramref name="antesDe"/>, por fecha de fin descendente, paginados. Devuelve también el total.
    /// </summary>
    Task<(int Total, IReadOnlyList<TorneoFila> Filas)> FinalizadosAsync(int idFederacion, DateTime antesDe, int saltar, int limite, CancellationToken ct);

    /// <summary>Si existe el torneo y no está borrado.</summary>
    Task<bool> TorneoExisteAsync(int idPrueba, CancellationToken ct);

    /// <summary>Año de nacimiento de la ficha de una licencia, o <c>null</c> si no hay ficha.</summary>
    Task<NacimientoFila?> NacimientoAsync(int licencia, CancellationToken ct);

    /// <summary>
    /// Categorías de un torneo cuyo rango de años de nacimiento (<c>AnoMin</c>–<c>AnoMax</c>) incluye TODOS los años
    /// dados, por año inicial descendente (las absolutas, sin año, al final). Sin filtro de visible, borrado ni género.
    /// </summary>
    Task<IReadOnlyList<CategoriaTorneoFila>> CategoriasPorEdadAsync(int idPrueba, IReadOnlyCollection<int> anios, CancellationToken ct);

    /// <summary>Federación de la licencia de jugador del año más reciente, o <c>null</c> si no tiene.</summary>
    Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct);
}
