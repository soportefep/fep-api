namespace FEP.Application.Rankings;

/// <summary>Un ranking (<c>SFEP_Ranking_Tipos</c>): clave <c>TipoRanking</c> + <c>IdFederacion</c>.</summary>
/// <remarks>Los datos de la gestión del ranking (fecha, jugadores, pruebas, PDF y torneos del average) solo los usa la cara nueva.</remarks>
public sealed record RankingTipoFila(
    int TipoRanking, int IdFederacion, string? Ranking, string? Modalidad, string? Genero, string? Categoria,
    DateTime? FechaAct = null, int? Jugadores = null, int? Pruebas = null, string? ArchivoPdf = null, int? TorneosAverage = null);

/// <summary>Puesto en una clasificación (<c>SFEP_RankingFinal</c> con la ficha y el club de la licencia del último año).</summary>
/// <remarks><c>Dni</c> solo lo usa la fachada Legacy (RankingFinal); la cara nueva nunca lo devuelve.</remarks>
public sealed record PuestoFila(
    int TipoRanking, int NumLicencia, int? Posicion, string? NombreCompleto, string? Dni,
    int? TorneosJugador, decimal? PuntosTotal, int? Torneos, decimal? Puntos, int? Sube = null, int? JornadasPuesto = null,
    string? Foto = null);

/// <summary>Puesto de un ranking de la FEP tal como lo lee Ranking_FEP (nombre y apellidos guardados en el ranking).</summary>
public sealed record PuestoFepFila(
    string? Ranking, DateTime? FechaAct, int NumLicencia, int? Posicion, string? Nombre, string? Apellido1, string? Apellido2,
    int? TorneosJugador, decimal? PuntosTotal, int? Torneos, decimal? Puntos);

/// <summary>Puesto del ranking único de la FEP (FCP_Rnk_FEP): ficha unida por <c>IdFicha</c>.</summary>
public sealed record PuestoUnicoFila(
    int? Posicion, int NumLicencia, string? NumTerritorial, string? NombreCompleto,
    int? TorneosJugador, decimal? PuntosTotal, int? Torneos, decimal? Puntos);

/// <summary>Torneo que está sumando en el ranking único de un jugador.</summary>
public sealed record TorneoSumandoFila(int IdJugador, string? Torneo, DateTime? FechaFin, decimal? Puntos, string? Obs);

/// <summary>Puntos de un jugador en un torneo (<c>SFEP_RankingTorneos</c>).</summary>
public sealed record PuntosTorneoFila(int Licencia, string? NombreCompleto, string? Ronda, string? Extra, decimal? Puntos, string? Obs);

/// <summary>
/// Resultado de un jugador en un torneo de un ranking, para su historial. <c>Cuenta</c>: el torneo puntúa en ese
/// ranking (está en <c>SFEP_Torneos_Rankings</c> con <c>SumaRanking</c>).
/// </summary>
public sealed record HistorialFila(
    int IdPrueba, int? Anio, string? Torneo, DateTime? FechaFin, string? Ronda, string? Extra, decimal? Puntos, string? Obs, bool Cuenta);

/// <summary>
/// Lectura de rankings. Origen: RankingFed, CategoriasRanking, RankingFinal, RankingTorneo, RankingHistorial, Ranking_FEP
/// y FCP_RnkUnico de la API antigua (docs/api-antigua/rankings.md).
/// </summary>
public interface IRankingsRepository
{
    /// <summary>Rankings visibles, no borrados y que no son suma de otros, por modalidad, categoría y tipo.</summary>
    Task<IReadOnlyList<RankingTipoFila>> TiposAsync(int idFederacion, CancellationToken ct);

    /// <summary>Rankings (visibles, no borrados, no suma) en los que aparece un jugador, por tipo.</summary>
    Task<IReadOnlyList<RankingTipoFila>> TiposDeJugadorAsync(int licencia, CancellationToken ct);

    /// <summary>
    /// Clasificación de uno o varios tipos de una federación (<c>PuntosTotal &gt; 0</c>), por posición. Filtra por la
    /// provincia del club de la licencia o por la de la ficha si se indica.
    /// </summary>
    Task<IReadOnlyList<PuestoFila>> ClasificacionAsync(
        int idFederacion, IReadOnlyCollection<int> tipos, int? provinciaClub, int? provinciaFicha, CancellationToken ct);

    /// <summary>Clasificación de un ranking de la FEP (federación 0) como la lee Ranking_FEP, por posición.</summary>
    Task<IReadOnlyList<PuestoFepFila>> ClasificacionFepAsync(int tipo, CancellationToken ct);

    /// <summary>Ranking único de la FEP (<c>Puntos &gt; 0</c>) con los torneos que suman de cada jugador.</summary>
    Task<(IReadOnlyList<PuestoUnicoFila> Puestos, IReadOnlyList<TorneoSumandoFila> Torneos)> RankingUnicoAsync(int tipo, CancellationToken ct);

    /// <summary>Puntos que dio un torneo en un ranking, de más a menos.</summary>
    Task<IReadOnlyList<PuntosTorneoFila>> PuntosTorneoAsync(int idPrueba, int idFederacion, int tipo, CancellationToken ct);

    /// <summary>Federación de la licencia de jugador del año más reciente, o <c>null</c> si no tiene.</summary>
    Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct);

    /// <summary>
    /// Resultados de un jugador en un ranking, por fecha de fin descendente, y cuántos torneos entran en su average
    /// (<c>SFEP_RankingFinal.Torneos</c>; 0 si no está clasificado).
    /// </summary>
    Task<(IReadOnlyList<HistorialFila> Filas, int TorneosAverage)> HistorialAsync(int licencia, int tipo, int idFederacion, CancellationToken ct);
}
