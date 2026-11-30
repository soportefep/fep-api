namespace FEP.Application.Competicion;

/// <summary>Equipo de una eliminatoria de liga en el cuadro (<c>Posicion</c> 1 = local).</summary>
public sealed record EmparejamientoLigaFila(int Avance, int? Posicion, int NumEquipo, string? Equipo);

/// <summary>Resultado global de una eliminatoria (<c>SFEP_Torneos_Resultados</c>) y verificación del acta.</summary>
public sealed record ResultadoEliminatoriaFila(
    int Avance, int? PartidosEquipo1, int? PartidosEquipo2, string? GanaPareja1, string? Resultado,
    string? VerificadoEstado, DateTime? VerificadoFecha, int? VerificadoQuien);

/// <summary>Horario de una eliminatoria: el día o, si aún no lo hay, dos propuestas.</summary>
public sealed record HorarioEliminatoriaFila(int Avance, DateTime? Dia, DateTime? Opcion1, DateTime? Opcion2);

/// <summary>Equipo de un grupo de liga y si juega en la jornada pedida (para el «Descansa» del calendario).</summary>
public sealed record EquipoJornadaFila(int NumEquipo, string? Equipo, bool Juega);

/// <summary>
/// Un partido de una eliminatoria (<c>SFEP_Torneos_ResultadosEquipos</c>): licencias de los cuatro jugadores, sets,
/// observaciones y ganador (<c>GanaPareja1</c> = 1). Los nombres solo los trae el detalle (los de las fichas).
/// </summary>
public sealed record PartidoEliminatoriaFila(
    int Partido, int? Lic1Local, int? Lic2Local, int? Lic1Visitante, int? Lic2Visitante,
    int? Set1Local, int? Set1Visitante, int? Set2Local, int? Set2Visitante, int? Set3Local, int? Set3Visitante,
    string? ObsLocal, string? ObsVisitante, int? GanaPareja1,
    string? Jugador1Local = null, string? Jugador2Local = null, string? Jugador1Visitante = null, string? Jugador2Visitante = null);

/// <summary>Todo lo que pinta el calendario de una jornada de un grupo.</summary>
public sealed record CalendarioLigaFilas(
    string? Torneo,
    IReadOnlyList<GrupoLigaFila> Grupos,
    IReadOnlyList<int?> Jornadas,
    IReadOnlyList<int> Avances,
    IReadOnlyList<EmparejamientoLigaFila> Emparejamientos,
    IReadOnlyList<ResultadoEliminatoriaFila> Resultados,
    IReadOnlyList<HorarioEliminatoriaFila> Horarios,
    DateTime? InicioJornada,
    DateTime? FinJornada,
    IReadOnlyList<EquipoJornadaFila> EquiposGrupo);

/// <summary>Detalle de una eliminatoria: su grupo, sus equipos, su resultado, sus partidos (con nombres) y su horario.</summary>
public sealed record DetalleEliminatoriaFilas(
    bool GrupoExiste, string? Grupo, int? PartidosElim,
    IReadOnlyList<EmparejamientoLigaFila> Equipos,
    ResultadoEliminatoriaFila? Resultado,
    IReadOnlyList<PartidoEliminatoriaFila> Partidos,
    DateTime? Dia);

/// <summary>Acta de una eliminatoria: liga, grupo, los dos equipos del cuadro, el resultado y los partidos.</summary>
public sealed record ActaEliminatoriaFilas(
    string? Torneo, string? Grupo, int? PartidosElim,
    int? NumLocal, string? EquipoLocal, int? NumVisitante, string? EquipoVisitante,
    ResultadoEliminatoriaFila? Resultado,
    IReadOnlyList<PartidoEliminatoriaFila> Partidos);

/// <summary>
/// Calendario, eliminatorias y actas de las ligas por equipos. Origen: Ligas_Calendario, Ligas_DetalleEliminatoria,
/// Ligas_EquiposEliminatoria, Ligas_ActaEliminatoria y Ligas_AccesoActa de la API antigua (docs/api-antigua/ligas.md).
/// El grupo va como texto donde el ASP lo comparaba con una columna de texto.
/// </summary>
public interface IEliminatoriasLigaRepository
{
    /// <summary>El grupo por defecto del calendario: el primer grupo visible y no borrado de la liga (por id; el ASP no ordenaba).</summary>
    Task<int?> GrupoPorDefectoAsync(int idPrueba, CancellationToken ct);

    /// <summary>
    /// La primera jornada del grupo que empieza después de <paramref name="ahora"/>, por fecha (el ASP pretendía «la más
    /// próxima» pero no ordenaba); <c>null</c> si no hay.
    /// </summary>
    Task<int?> JornadaProximaAsync(int idPrueba, int idGrupo, DateTime ahora, CancellationToken ct);

    /// <summary>Calendario de una jornada de un grupo.</summary>
    Task<CalendarioLigaFilas> CalendarioAsync(int idPrueba, int idGrupo, int jornada, CancellationToken ct);

    /// <summary>Los equipos de una eliminatoria (de una jornada), por posición.</summary>
    Task<IReadOnlyList<EmparejamientoLigaFila>> EquiposEliminatoriaAsync(int idPrueba, int jornada, int avance, string grupo, CancellationToken ct);

    /// <summary>Detalle de una eliminatoria (el grupo no se comprueba contra la liga, como hoy).</summary>
    Task<DetalleEliminatoriaFilas> DetalleEliminatoriaAsync(int idPrueba, int jornada, int avance, int idGrupo, CancellationToken ct);

    /// <summary>Acta de una eliminatoria (sin jornada, como hoy).</summary>
    Task<ActaEliminatoriaFilas> ActaAsync(int idPrueba, int avance, int idGrupo, CancellationToken ct);
}
