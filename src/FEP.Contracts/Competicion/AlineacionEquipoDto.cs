namespace FEP.Contracts.Competicion;

/// <summary>
/// Eliminatorias de un equipo con su alineación (antes EquiposAlineaciones.asp y Equipos-Alineaciones-*.asp). Solo sale con
/// el código del equipo y nunca lleva la alineación del rival: se publica en los cuadros cuando ya no se puede cambiar.
/// </summary>
/// <param name="Id">Equipo inscrito (<c>IdEquipo</c>).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Nombre">Nombre del equipo.</param>
/// <param name="Capitan">Capitán/a.</param>
/// <param name="MinutosAntes">Minutos antes de cada partido en que se cierra su alineación.</param>
/// <param name="Jugadores">Jugadores/as del equipo.</param>
/// <param name="Eliminatorias">Sus eliminatorias ya sorteadas, por horario (las que aún no lo tienen, al final).</param>
public sealed record AlineacionesEquipoDto(
    int Id, int IdTorneo, string Torneo, string Nombre, string? Capitan, int MinutosAntes,
    IReadOnlyList<JugadorAlineacionDto> Jugadores, IReadOnlyList<EliminatoriaEquipoDto> Eliminatorias);

/// <summary>Jugador/a del equipo para la alineación.</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Categoria">Categoría.</param>
/// <param name="Puntos">Puntos con los que cuenta para el equipo.</param>
/// <param name="Edad">Edad que cumple en el año del torneo; solo en veteranos.</param>
/// <param name="Firmado">Ha firmado sus autorizaciones: sin firmar no se puede alinear.</param>
/// <param name="Genero">M o F, si consta en su ficha.</param>
public sealed record JugadorAlineacionDto(int Licencia, string Nombre, string? Categoria, decimal Puntos, int? Edad, bool Firmado, string? Genero = null);

/// <summary>Eliminatoria de un equipo.</summary>
/// <param name="Clave">Identifica la eliminatoria al guardar.</param>
/// <param name="Cuadro">Título del cuadro.</param>
/// <param name="Ronda">«Final», «Cuartos», «Jornada 2»…</param>
/// <param name="Rival">Equipo rival, si ya se conoce.</param>
/// <param name="Horario">Hora del partido (si ya está publicada).</param>
/// <param name="Lugar">Lugar.</param>
/// <param name="Pista">Pista.</param>
/// <param name="Tope">Última hora para poner o cambiar la alineación.</param>
/// <param name="Estado">
/// <c>abierta</c> (desde que el equipo está en la ronda, aunque falten el rival o la hora), <c>cerrada</c> (ya ha pasado la hora tope), <c>ronda-anterior</c> (el equipo aún no
/// ha jugado la ronda anterior del cuadro), <c>jugada</c> o <c>no-disponible</c> (el torneo no tiene configurado cuántos partidos se juegan).
/// </param>
/// <param name="Parejas">Las parejas guardadas, una por partido (sin licencias si aún no se ha puesto).</param>
/// <param name="CapitanRival">Capitán/a del equipo rival.</param>
public sealed record EliminatoriaEquipoDto(
    string Clave, string Cuadro, string Ronda, string? Rival, DateTimeOffset? Horario, string? Lugar, string? Pista,
    DateTimeOffset? Tope, string Estado, IReadOnlyList<ParejaAlineacionDto> Parejas, string? CapitanRival = null);

/// <summary>Pareja de un partido de la eliminatoria.</summary>
/// <param name="Partido">Número del partido (1, 2, 3…).</param>
/// <param name="Licencia1">Licencia del primer jugador/a.</param>
/// <param name="Licencia2">Licencia del segundo jugador/a.</param>
/// <param name="Requisito">Lo que pide ese partido (suma de edades en veteranos, categoría en menores), si pide algo.</param>
/// <param name="EdadMinima">Suma de edades que pide (veteranos).</param>
/// <param name="Genero">M o F si ese partido es solo de chicos o de chicas (menores).</param>
public sealed record ParejaAlineacionDto(int Partido, int? Licencia1, int? Licencia2, string? Requisito, int? EdadMinima = null, string? Genero = null);

/// <summary>Alineación de una eliminatoria, con el código del equipo.</summary>
/// <param name="Codigo">Código del equipo que se mandó por email.</param>
/// <param name="Clave">La eliminatoria (<c>clave</c> del listado).</param>
/// <param name="Parejas">Las parejas, en el orden de los partidos.</param>
/// <param name="SoloComprobar">Comprueba sin guardar.</param>
public sealed record GuardarAlineacionDto(string? Codigo, string? Clave, IReadOnlyList<ParejaElegidaDto>? Parejas, bool SoloComprobar = false);

/// <summary>Los dos jugadores/as elegidos para un partido.</summary>
public sealed record ParejaElegidaDto(int? Licencia1, int? Licencia2);

/// <summary>Resultado de comprobar o guardar una alineación.</summary>
/// <param name="Guardado">Si se ha guardado.</param>
/// <param name="Valido">Si cumple las normas.</param>
/// <param name="Errores">Lo que hay que corregir.</param>
/// <param name="Avisos">Lo que conviene revisar, sin impedir guardar.</param>
/// <param name="CorreoEnviado">Si se ha mandado la alineación por email al equipo o a su capitán/a.</param>
public sealed record ResultadoAlineacionDto(bool Guardado, bool Valido, IReadOnlyList<string> Errores, IReadOnlyList<string> Avisos, bool CorreoEnviado = false);
