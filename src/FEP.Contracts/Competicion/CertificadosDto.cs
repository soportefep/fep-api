namespace FEP.Contracts.Competicion;

/// <summary>Clave personal de la licencia (la de «Solicita tu clave») para descargar un certificado.</summary>
public sealed record ClaveCertificadoDto(string? Clave);

/// <summary>Petición del certificado de un jugador de una pareja: su número de licencia y su clave personal.</summary>
/// <param name="Licencia">Número de licencia del jugador (uno de los dos de la pareja).</param>
/// <param name="Clave">Clave personal de esa licencia.</param>
public sealed record ClaveCertificadoParejaDto(int? Licencia, string? Clave);

/// <summary>
/// Datos del certificado de participación de un jugador inscrito en un torneo por equipos (antes
/// Camp_Equipos_Certificado_Acceso.asp y gestion/Certificado_Torneo_Equipos_PDF.asp). Lleva el DNI: solo se da con la
/// clave personal de la licencia del jugador.
/// </summary>
/// <param name="Id">Jugador inscrito (<c>IdTJ</c> de SFEP_Inscripciones_Equipos_Jugadores).</param>
/// <param name="Jugador">Nombre y apellidos tal como se inscribió.</param>
/// <param name="Dni">DNI con el que se inscribió.</param>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="IdTorneo">Torneo (IdPrueba).</param>
/// <param name="Torneo">Nombre del torneo.</param>
/// <param name="Temporada">Año de la temporada.</param>
/// <param name="Lugar">Club organizador y su localidad («Club X (Ciudad)»), si se sabe.</param>
/// <param name="FechaInicio">Primer día del torneo.</param>
/// <param name="FechaFin">Último día del torneo.</param>
public sealed record CertificadoParticipacionDto(
    int Id, string Jugador, string? Dni, int Licencia, int IdTorneo, string Torneo, int? Temporada, string? Lugar,
    DateOnly? FechaInicio, DateOnly? FechaFin);
