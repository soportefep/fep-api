namespace FEP.Contracts.Rankings;

/// <summary>Un ranking de una federación.</summary>
/// <param name="Federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
/// <param name="Tipo">Número del ranking dentro de la federación.</param>
/// <param name="Nombre">Nombre del ranking.</param>
/// <param name="Modalidad">Modalidad (p. ej. «PAREJAS»).</param>
/// <param name="Genero">Género (M, F o X).</param>
/// <param name="Categoria">Categoría (p. ej. «ABSOLUTO», «CADETE»).</param>
/// <param name="FechaActualizacion">Fecha de la última actualización del ranking.</param>
/// <param name="Jugadores">Jugadores clasificados, según la gestión del ranking.</param>
/// <param name="Pruebas">Pruebas que están sumando en el ranking.</param>
/// <param name="PdfUrl">Ranking completo en PDF, si lo hay.</param>
/// <param name="MejoresResultados">Resultados que forman el average de cada jugador.</param>
public sealed record RankingDto(
    int Federacion, int Tipo, string Nombre, string? Modalidad, string? Genero, string? Categoria,
    DateOnly? FechaActualizacion = null, int? Jugadores = null, int? Pruebas = null, string? PdfUrl = null, int? MejoresResultados = null);

/// <summary>Puesto de un jugador en una clasificación (nunca incluye datos personales como el DNI).</summary>
/// <param name="Posicion">Posición (con filtro de provincia, la posición dentro de la provincia; los empates la comparten).</param>
/// <param name="Licencia">Nº de licencia del jugador.</param>
/// <param name="Jugador">Nombre completo.</param>
/// <param name="Torneos">Torneos jugados.</param>
/// <param name="Puntos">Puntos totales.</param>
/// <param name="TorneosAverage">Torneos que cuentan para el average.</param>
/// <param name="PuntosAverage">Puntos del average (los que ordenan la clasificación).</param>
/// <param name="Sube">Puestos que ha subido desde la actualización anterior (negativo: los que ha bajado).</param>
/// <param name="JornadasPuesto">Actualizaciones que lleva en ese puesto.</param>
/// <param name="FotoUrl">Foto de su ficha, si la tiene.</param>
public sealed record PuestoRankingDto(
    int? Posicion, int Licencia, string Jugador, int? Torneos, decimal? Puntos, int? TorneosAverage, decimal? PuntosAverage,
    int? Sube = null, int? JornadasPuesto = null, string? FotoUrl = null);

/// <summary>Puntos que dio un torneo a un jugador en un ranking.</summary>
/// <param name="Licencia">Nº de licencia del jugador.</param>
/// <param name="Jugador">Nombre completo.</param>
/// <param name="Ronda">Ronda alcanzada.</param>
/// <param name="Puntos">Puntos obtenidos.</param>
/// <param name="Extra">Puntos o concepto extra.</param>
/// <param name="Observaciones">Observaciones.</param>
public sealed record PuntosTorneoDto(int Licencia, string Jugador, string? Ronda, decimal? Puntos, string? Extra, string? Observaciones);

/// <summary>Resultado de un jugador en un torneo de un ranking.</summary>
/// <param name="IdTorneo">Identificador del torneo.</param>
/// <param name="Anio">Año del torneo.</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="FechaFin">Fecha de fin del torneo.</param>
/// <param name="Ronda">Ronda alcanzada.</param>
/// <param name="Extra">Puntos o concepto extra.</param>
/// <param name="Puntos">Puntos obtenidos.</param>
/// <param name="Observaciones">Observaciones.</param>
/// <param name="Suma">Si el torneo entra en el average del jugador.</param>
/// <param name="EnPeriodo">
/// El torneo terminó en los 12 meses anteriores a la última actualización del ranking: puede estar sumando (en verde en
/// la web actual). <c>null</c> si el ranking no tiene fecha de actualización.
/// </param>
public sealed record ResultadoRankingDto(
    int IdTorneo, int? Anio, string? Torneo, DateOnly? FechaFin, string? Ronda, string? Extra, decimal? Puntos, string? Observaciones, bool Suma,
    bool? EnPeriodo = null);

/// <summary>
/// Estadísticas públicas de un jugador (origen: <c>Estadisticas.asp</c> de la web actual). Sin DNI, fecha de
/// nacimiento ni datos de contacto: la categoría se calcula en la API.
/// </summary>
/// <param name="Licencia">Nº de licencia.</param>
/// <param name="Jugador">Nombre completo.</param>
/// <param name="Categoria">Categoría por edad en el año en curso (BENJAMIN … JUNIOR, SUB-23, SENIOR, CAT-35 … CAT-60).</param>
/// <param name="ClubAutonomico">Club de su última licencia de jugador para la competición autonómica.</param>
/// <param name="ClubNacional">Club de su última licencia de jugador para la competición nacional.</param>
/// <param name="FotoUrl">Foto de su ficha, si la tiene.</param>
/// <param name="Partidos">Partidos ganados y perdidos en los torneos del ranking único del último año.</param>
/// <param name="Sets">Sets ganados y perdidos en esos torneos.</param>
/// <param name="Juegos">Juegos ganados y perdidos en esos torneos (solo de los sets terminados).</param>
/// <param name="UltimaPareja">Su pareja en el último de esos torneos.</param>
/// <param name="MejorResultado">Su mejor resultado en esos torneos.</param>
/// <param name="Evolucion">Puesto y puntos en las últimas 12 actualizaciones del ranking único, de la más antigua a la más reciente.</param>
/// <param name="TorneosEquipos">Campeonatos de España por equipos en los que ha jugado o puntuado (desde 2013), el más reciente primero.</param>
/// <param name="TorneosJugados">Torneos del ranking único que ha jugado en el último año.</param>
/// <param name="Palmares">Cuántas veces ha llegado a cada ronda en esos torneos (contando su mejor ronda en cada uno), de campeón hacia abajo.</param>
/// <param name="Companeros">Sus parejas más habituales en esos torneos (hasta 3) y con cuántos torneos.</param>
/// <param name="MejorPuesto">Su mejor puesto en el ranking único de todo el histórico (el más reciente si lo repite).</param>
public sealed record EstadisticasJugadorDto(
    int Licencia, string Jugador, string? Categoria, string? ClubAutonomico, string? ClubNacional, string? FotoUrl,
    BalanceDto? Partidos, BalanceDto? Sets, BalanceDto? Juegos, string? UltimaPareja, MejorResultadoDto? MejorResultado,
    IReadOnlyList<EvolucionRankingDto> Evolucion, IReadOnlyList<TorneoEquiposDto> TorneosEquipos,
    int? TorneosJugados = null, IReadOnlyList<PalmaresDto>? Palmares = null, IReadOnlyList<CompaneroDto>? Companeros = null,
    EvolucionRankingDto? MejorPuesto = null);

/// <summary>Ganados y perdidos.</summary>
public sealed record BalanceDto(int Ganados, int Perdidos);

/// <summary>Mejor resultado (ronda más alta en el nivel más alto) y cuántas veces lo ha conseguido.</summary>
/// <param name="Ronda">Campeón, Finalista, Semifinalista, Cuartos, Octavos, 16's, 32's o 64's.</param>
/// <param name="Nivel">«Primera Categoría» … «Décima Categoría».</param>
/// <param name="Veces">Veces que ha alcanzado esa ronda en ese nivel en el periodo.</param>
public sealed record MejorResultadoDto(string Ronda, string? Nivel, int Veces);

/// <summary>Puesto y puntos en una actualización del ranking único.</summary>
public sealed record EvolucionRankingDto(DateOnly Fecha, int? Posicion, decimal? Puntos);

/// <summary>Campeonato por equipos en el que ha estado inscrito.</summary>
public sealed record TorneoEquiposDto(int IdTorneo, int? Anio, string Torneo, DateOnly? FechaFin, bool Juega, bool Puntua);

/// <summary>Veces que ha llegado a una ronda (su mejor ronda en cada torneo).</summary>
/// <param name="Ronda">Campeón, Finalista, Semifinalista, Cuartos, Octavos, 16's, 32's o 64's.</param>
/// <param name="Veces">Torneos en los que esa fue su mejor ronda.</param>
public sealed record PalmaresDto(string Ronda, int Veces);

/// <summary>Una pareja habitual y en cuántos torneos han jugado juntos.</summary>
public sealed record CompaneroDto(string Jugador, int Torneos);

/// <summary>Jugadores encontrados en un ranking de una federación, con su puesto real.</summary>
/// <param name="Ranking">El ranking.</param>
/// <param name="Total">Jugadores encontrados en ese ranking (puede haber más que en <paramref name="Puestos"/>).</param>
/// <param name="Puestos">Los primeros encontrados, en orden de clasificación (hasta el límite pedido).</param>
public sealed record BusquedaRankingDto(RankingDto Ranking, int Total, IReadOnlyList<PuestoRankingDto> Puestos);
