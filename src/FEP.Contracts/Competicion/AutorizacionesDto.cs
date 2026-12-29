namespace FEP.Contracts.Competicion;

/// <summary>
/// Inscripción cuyas autorizaciones (LOPD y cesión de imágenes) hay que firmar para poder descargar el certificado de
/// participación: un jugador de un equipo o los dos jugadores de una pareja. Sin datos personales: los nombres son los
/// que ya salen en los inscritos del torneo.
/// </summary>
/// <param name="Id">Jugador del equipo (<c>IdTJ</c>) o pareja (<c>IdInsc</c>).</param>
/// <param name="Tipo"><c>equipos</c> o <c>parejas</c>.</param>
/// <param name="IdTorneo">Torneo (IdPrueba).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Equipo">Nombre del equipo (solo en los equipos).</param>
/// <param name="FechaInicio">Primer día del torneo.</param>
/// <param name="Menores">Torneo de menores: firma el padre, la madre o el tutor (en los equipos, con su nombre y DNI).</param>
/// <param name="Estado">
/// <c>abierta</c> (se puede firmar), <c>inscripcion-abierta</c> (equipos: se firma cuando cierra la inscripción) o
/// <c>plazo-cerrado</c> (se firma hasta 24 horas antes del inicio del torneo).
/// </param>
/// <param name="Jugadores">El jugador (equipos) o los dos (parejas), con si ya han firmado.</param>
/// <param name="Silla">Torneo de silla de ruedas: la licencia que se pide, y su clave, son las de silla.</param>
public sealed record AutorizacionesInscripcionDto(
    int Id, string Tipo, int IdTorneo, string Torneo, string? Equipo, DateOnly? FechaInicio, bool Menores, string Estado,
    IReadOnlyList<JugadorAutorizacionesDto> Jugadores, bool Silla = false);

/// <summary>Jugador de la inscripción y si ya ha firmado sus autorizaciones.</summary>
public sealed record JugadorAutorizacionesDto(string Nombre, bool Firmado);

/// <summary>Firma de las autorizaciones de la inscripción con la clave personal de la licencia.</summary>
/// <param name="Licencia">En las parejas, el número de licencia del jugador que firma (uno de los dos).</param>
/// <param name="Clave">Clave personal de la licencia.</param>
/// <param name="AceptaLopd">Acepta la cláusula de protección de datos (obligatorio para participar).</param>
/// <param name="AceptaImagenes">Autoriza (o no) la cesión de imágenes.</param>
/// <param name="Tutor">Menores: nombre y apellidos del padre, la madre o el tutor legal que firma.</param>
/// <param name="DniTutor">Menores: su DNI.</param>
public sealed record FirmaAutorizacionesDto(
    int? Licencia, string? Clave, bool? AceptaLopd, bool? AceptaImagenes, string? Tutor, string? DniTutor);
