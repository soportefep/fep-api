namespace FEP.Application.Rankings;

/// <summary>Ficha deportiva de un jugador con los clubes de su última licencia de jugador.</summary>
public sealed record FichaEstadisticasFila(
    int Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? NombreCompleto, DateTime? FechaNac, string? Foto,
    string? ClubAutonomico, string? ClubNacional);

/// <summary>Pareja con la que jugó un torneo del ranking único.</summary>
/// <param name="Companero">Nombre del compañero o compañera (<c>null</c> si no se encuentra).</param>
public sealed record ParejaTorneoFila(int IdPrueba, DateTime? FechaFin, int NumPareja, string? Companero);

/// <summary>Partido de un torneo (<c>SFEP_Torneos_Resultados</c>): parejas, ganador y juegos de cada set.</summary>
public sealed record PartidoFila(
    int IdPrueba, int? IdPareja1, int? IdPareja2, string? GanaPareja1, string? GanaPareja2,
    int? Set1Jug1, int? Set1Jug2, int? Set2Jug1, int? Set2Jug2, int? Set3Jug1, int? Set3Jug2);

/// <summary>Nivel y ronda alcanzada en un cuadro (<c>SFEP_Torneos_Cuadros</c>) del torneo <paramref name="IdPrueba"/>.</summary>
public sealed record ResultadoCuadroFila(int Nivel, int Avance, int? IdPrueba = null);

/// <summary>Puesto y puntos en una actualización del ranking (<c>SFEP_Ranking_Historico</c>).</summary>
public sealed record HistoricoRankingFila(DateTime Fecha, int? Posicion, decimal? Puntos);

/// <summary>Campeonato por equipos con la inscripción del jugador.</summary>
public sealed record TorneoEquiposFila(int IdPrueba, int? Anio, string? Torneo, DateTime? FechaFin, string? Juega, string? Puntua);

/// <summary>Todo lo que necesitan las estadísticas de un jugador.</summary>
/// <param name="Parejas">Su pareja en cada torneo del ranking único del periodo.</param>
/// <param name="Partidos">Partidos de esos torneos (de todas las parejas: se filtran en la aplicación).</param>
/// <param name="Cuadros">Nivel y ronda que alcanzó en los cuadros de esos torneos.</param>
public sealed record EstadisticasJugadorFilas(
    FichaEstadisticasFila Ficha, IReadOnlyList<ParejaTorneoFila> Parejas, IReadOnlyList<PartidoFila> Partidos,
    IReadOnlyList<ResultadoCuadroFila> Cuadros, IReadOnlyList<HistoricoRankingFila> Historico, IReadOnlyList<TorneoEquiposFila> Equipos,
    HistoricoRankingFila? MejorPuesto = null);

/// <summary>
/// Lectura de las estadísticas de un jugador (origen: <c>Estadisticas.asp</c> de la web actual). Solo lee: la web actual
/// escribía en <c>SFEP_estadisticasWeb</c> en cada visita para pintar el gráfico.
/// </summary>
public interface IEstadisticasJugadorRepository
{
    /// <summary>
    /// Datos de un jugador no fallecido; <c>null</c> si no existe. Los torneos son los del ranking único (10000 y 10001
    /// de la FEP) terminados en los 12 meses anteriores a su última actualización.
    /// </summary>
    Task<EstadisticasJugadorFilas?> EstadisticasAsync(int licencia, CancellationToken ct);
}
