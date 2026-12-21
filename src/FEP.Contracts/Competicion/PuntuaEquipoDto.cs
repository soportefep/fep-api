namespace FEP.Contracts.Competicion;

/// <summary>
/// Plazo para elegir qué jugadores/as puntúan en los equipos de un torneo (<c>SFEP_Torneos.FechaFijarPuntua</c>).
/// </summary>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="FechaLimite">Hasta cuándo se puede, en hora de Madrid; <c>null</c> si el torneo no tiene plazo.</param>
/// <param name="Abierto">Si todavía se puede (hay fecha límite y no ha pasado).</param>
public sealed record PlazoPuntuaDto(int IdTorneo, DateTimeOffset? FechaLimite, bool Abierto);

/// <summary>Jugadores/as de un equipo y quiénes puntúan, para elegirlos con el código del equipo.</summary>
/// <param name="IdEquipo">Equipo inscrito (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Equipo">Nombre del equipo.</param>
/// <param name="FechaLimite">Hasta cuándo se puede cambiar, en hora de Madrid; <c>null</c> si el torneo no tiene plazo.</param>
/// <param name="Abierto">Si todavía se puede cambiar.</param>
/// <param name="Modificable">Si hay algún jugador/a que se pueda marcar o desmarcar; si no, ya están todos fijados.</param>
/// <param name="Requeridos">Cuántos jugadores/as tienen que puntuar en total (los fijos y los marcados).</param>
/// <param name="Jugadores">Jugadores/as del equipo (no borrados), de más a menos puntos.</param>
public sealed record PuntuaEquipoDto(
    int IdEquipo, int IdTorneo, string Torneo, string Equipo, DateTimeOffset? FechaLimite, bool Abierto, bool Modificable, int Requeridos,
    IReadOnlyList<JugadorPuntuaDto> Jugadores);

/// <summary>Jugador/a del equipo con si puntúa.</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Puntos">Puntos con los que se inscribió.</param>
/// <param name="Puntua">Si puntúa para el equipo.</param>
/// <param name="Variable">Si se puede cambiar (<c>PuntuaVariable = 'S'</c>); si no, lo fija la configuración del equipo.</param>
public sealed record JugadorPuntuaDto(int Licencia, string Nombre, decimal Puntos, bool Puntua, bool Variable);

/// <summary>Jugadores/as que puntúan, entre los que se pueden cambiar.</summary>
/// <param name="Codigo">Código del equipo.</param>
/// <param name="Licencias">Licencias marcadas (de los que se pueden cambiar); los fijos no hace falta mandarlos.</param>
public sealed record GuardarPuntuaDto(string? Codigo, IReadOnlyList<int>? Licencias);
