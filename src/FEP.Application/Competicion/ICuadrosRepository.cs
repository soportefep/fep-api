namespace FEP.Application.Competicion;

/// <summary>Un cuadro de un torneo: torneo, género, categoría, fase (nombre del cuadro en mayúsculas) y nivel.</summary>
public sealed record ClaveCuadro(int IdPrueba, string Genero, string Categoria, string Fase, int Nivel)
{
    /// <summary>Liguilla o grupos: la fase empieza por «LIG» o «GRU».</summary>
    public bool EsLiguilla => Fase.StartsWith("LIG", StringComparison.Ordinal) || Fase.StartsWith("GRU", StringComparison.Ordinal);

    /// <summary>Consolación: además de sus líneas incluye la primera ronda del cuadro final.</summary>
    public bool EsConsola => Fase == "CONSOLA";
}

/// <summary>Línea de un cuadro (<c>SFEP_Torneos_Cuadros</c>).</summary>
public sealed record LineaCuadroFila(int? Avance, int? Posicion, int? Pareja, string? Cds, string? Letra, string? Exento);

/// <summary>Jugador de una pareja del cuadro (<c>SFEP_Torneos_Jugadores</c>).</summary>
public sealed record JugadorParejaFila(int NumPareja, int? OrdenPareja, string? Jugador, int? IdFicha);

/// <summary>Equipo de un torneo por equipos.</summary>
public sealed record EquipoFila(int NumEquipo, string? Equipo);

/// <summary>Cabeza de serie con la suma de puntos de su pareja.</summary>
public sealed record CabezaSerieFila(string? Cds, decimal? Puntos);

/// <summary>Jugador de una cabeza de serie (sin filtrar por cuadro, como el ASP).</summary>
public sealed record JugadorCabezaSerieFila(string? Cds, string? Jugador, int? OrdenPareja);

/// <summary>Fila de la clasificación de una liguilla (<c>SFEP_Torneos_Liguilla</c>).</summary>
public sealed record LiguillaFila(
    int? Posicion, string? Pareja, decimal? Puntos, decimal? PG, decimal? PP, decimal? SetG, decimal? SetP, decimal? JG, decimal? JP);

/// <summary>Horario de un partido (<c>SFEP_Torneos_Horarios</c>).</summary>
public sealed record HorarioFila(int? IdPartido, int? Avance, int? Posicion, DateTime? Dia, string? Lugar, string? Obs, string? Vs);

/// <summary>Resultado de un partido (<c>SFEP_Torneos_Resultados</c>).</summary>
public sealed record ResultadoFila(
    int? IdPartido, int? Avance, int? Posicion, string? Resultado, string? GanaPareja1, string? GanaPareja2, string? ObsEquipo1, string? ObsEquipo2);

/// <summary>
/// Todo lo que necesita un cuadro (Cuadro / Enfrentamientos), leído de una vez: lo que el ASP consultaba con decenas de
/// consultas (una o varias por línea).
/// </summary>
/// <param name="CategoriaLiga">Nombre de la categoría de liga cuyo id es la categoría pedida (si es un número y existe).</param>
/// <param name="AvanceMaxTitulo">Mayor avance del cuadro «Final» (fases FINAL y CONSOLA) o de la fase: <c>NumAvanceMax</c>.</param>
/// <param name="AvanceMaxFinal">Mayor avance del cuadro «Final» (la primera ronda, que también sale en la consolación).</param>
/// <param name="AvanceMaxFase">Mayor avance de la fase (la ronda de las cabezas de serie).</param>
/// <param name="AvanceMinFase">Menor avance de la fase (la ronda que da acceso desde una previa).</param>
/// <param name="ParejasDistintas">Parejas distintas de la fase (incluida la 0), para las jornadas de liguilla.</param>
public sealed record CuadroDatos(
    string? Liga, string? TipoTorneo, string? CategoriaLiga, bool TieneNombre, string? Nombre,
    int? AvanceMaxTitulo, int? AvanceMaxFinal, int? AvanceMaxFase, int? AvanceMinFase, int ParejasDistintas,
    IReadOnlyList<LineaCuadroFila> Lineas, IReadOnlyList<JugadorParejaFila> Jugadores, IReadOnlyList<EquipoFila> Equipos,
    IReadOnlyList<CabezaSerieFila> CabezasSerie, IReadOnlyList<JugadorCabezaSerieFila> JugadoresCabezas,
    IReadOnlyList<LiguillaFila> Clasificacion, IReadOnlyList<HorarioFila> Horarios, IReadOnlyList<ResultadoFila> Resultados);

/// <summary>Lectura de un cuadro de un torneo (Cuadro, Enfrentamientos).</summary>
public interface ICuadrosRepository
{
    /// <summary>Si el cuadro tiene alguna línea.</summary>
    Task<bool> ExisteAsync(ClaveCuadro clave, CancellationToken ct);

    /// <summary>Primera fila del desglose de esa categoría y género con todas sus columnas (o <c>null</c>).</summary>
    Task<IReadOnlyDictionary<string, object?>?> DesgloseAsync(ClaveCuadro clave, CancellationToken ct);

    /// <summary>
    /// Datos del cuadro. <paramref name="idCatLiga"/>: la categoría como id de categoría de liga (si es un número).
    /// <paramref name="horariosOcultos"/>: incluir horarios no visibles en una fase normal (Enfrentamientos, federación 1).
    /// </summary>
    Task<CuadroDatos> DatosAsync(ClaveCuadro clave, int? idCatLiga, bool horariosOcultos, CancellationToken ct);
}

/// <summary>
/// Partido de un jugador (ProximosPartidos): horario visible de un torneo de parejas en el que juega una de sus
/// inscripciones, con el nombre del club del torneo y los nombres de la pareja contraria.
/// </summary>
public sealed record PartidoJugadorFila(
    int IdPrueba, string? Torneo, DateTime? Dia, string? Lugar, string? Pista, string? ClubTorneo, string? Cuadro, int? Nivel, int? Avance,
    string? OponenteJug1Nombre, string? OponenteJug1Apellido1, string? OponenteJug2Nombre, string? OponenteJug2Apellido1, bool HayOponente);

/// <summary>Partidos de un jugador (ProximosPartidos).</summary>
public interface IPartidosJugadorRepository
{
    /// <summary>
    /// Partidos con horario visible posterior a <paramref name="desde"/> de la persona <paramref name="idFicha"/>: primero
    /// aquellos en los que su inscripción es la pareja 2 y después la pareja 1, como el ASP.
    /// </summary>
    Task<(IReadOnlyList<PartidoJugadorFila> ComoPareja2, IReadOnlyList<PartidoJugadorFila> ComoPareja1)> PartidosAsync(int idFicha, DateTime desde, CancellationToken ct);
}
