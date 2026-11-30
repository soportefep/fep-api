namespace FEP.Contracts.Rankings;

/// <summary>Un ranking de una federación.</summary>
/// <param name="Federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
/// <param name="Tipo">Número del ranking dentro de la federación.</param>
/// <param name="Nombre">Nombre del ranking.</param>
/// <param name="Modalidad">Modalidad (p. ej. «PAREJAS»).</param>
/// <param name="Genero">Género (M, F o X).</param>
/// <param name="Categoria">Categoría (p. ej. «ABSOLUTO», «CADETE»).</param>
public sealed record RankingDto(int Federacion, int Tipo, string Nombre, string? Modalidad, string? Genero, string? Categoria);

/// <summary>Puesto de un jugador en una clasificación (nunca incluye datos personales como el DNI).</summary>
/// <param name="Posicion">Posición (con filtro de provincia, la posición dentro de la provincia; los empates la comparten).</param>
/// <param name="Licencia">Nº de licencia del jugador.</param>
/// <param name="Jugador">Nombre completo.</param>
/// <param name="Torneos">Torneos jugados.</param>
/// <param name="Puntos">Puntos totales.</param>
/// <param name="TorneosAverage">Torneos que cuentan para el average.</param>
/// <param name="PuntosAverage">Puntos del average (los que ordenan la clasificación).</param>
public sealed record PuestoRankingDto(
    int? Posicion, int Licencia, string Jugador, int? Torneos, decimal? Puntos, int? TorneosAverage, decimal? PuntosAverage);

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
public sealed record ResultadoRankingDto(
    int IdTorneo, int? Anio, string? Torneo, DateOnly? FechaFin, string? Ronda, string? Extra, decimal? Puntos, string? Observaciones, bool Suma);
