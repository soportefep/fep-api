namespace FEP.Contracts.Competicion;

/// <summary>
/// Capitán/a o coach de un equipo inscrito, o juez-árbitro de un torneo por equipos, cuyas autorizaciones (protección de
/// datos y cesión de imágenes) se firman. Sin datos personales: solo el nombre y si ya ha firmado.
/// </summary>
/// <param name="Rol"><c>capitan</c>, <c>coach</c> o <c>arbitro</c>.</param>
/// <param name="Id">El equipo (capitán/a y coach) o la asignación del juez-árbitro al torneo (<c>IdJuez</c>).</param>
/// <param name="Hueco">Coach: cuál de los cinco del equipo (1 a 5).</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Equipo">Capitán/a y coach: nombre del equipo.</param>
/// <param name="Nombre">Nombre del capitán/a, coach o juez-árbitro.</param>
/// <param name="FechaInicio">Día que empieza el torneo.</param>
/// <param name="Estado"><c>abierta</c>, <c>inscripcion-abierta</c> (aún no se firma) o <c>plazo-cerrado</c> (24 h antes del inicio).</param>
/// <param name="Firmado">Ya ha firmado las autorizaciones.</param>
public sealed record AutorizacionesResponsableDto(
    string Rol, int Id, int? Hueco, int IdTorneo, string Torneo, string? Equipo, string Nombre, DateOnly? FechaInicio, string Estado,
    bool Firmado);

/// <summary>Firma de las autorizaciones de un capitán/a, coach o juez-árbitro.</summary>
/// <param name="Clave">Capitán/a: el código del equipo. Coach y juez-árbitro: la clave personal de su licencia de técnico o de juez-árbitro.</param>
/// <param name="AceptaLopd">Acepta la cláusula de protección de datos (obligatoria).</param>
/// <param name="AceptaImagenes">Autoriza (o no) la cesión de imágenes.</param>
public sealed record FirmaResponsableDto(string? Clave, bool? AceptaLopd, bool? AceptaImagenes);

/// <summary>Datos del certificado de un capitán/a, coach o juez-árbitro. Lleva el DNI: solo con la clave.</summary>
/// <param name="Rol"><c>capitan</c>, <c>coach</c> o <c>arbitro</c>.</param>
/// <param name="Nombre">Nombre completo.</param>
/// <param name="Dni">DNI de su ficha, si consta.</param>
/// <param name="IdTorneo">Torneo (<c>IdPrueba</c>).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Temporada">Año del torneo.</param>
/// <param name="Lugar">Club (y localidad) donde se juega.</param>
/// <param name="FechaInicio">Día que empieza.</param>
/// <param name="FechaFin">Día que termina.</param>
/// <param name="Licencia">Licencia de técnico (coach) o de juez-árbitro; el capitán/a no la lleva en el certificado.</param>
/// <param name="Equipo">Capitán/a: el equipo del que es capitán/a.</param>
public sealed record CertificadoResponsableDto(
    string Rol, string Nombre, string? Dni, int? Licencia, int IdTorneo, string Torneo, int? Temporada, string? Lugar,
    DateOnly? FechaInicio, DateOnly? FechaFin, string? Equipo);
