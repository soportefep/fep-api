namespace FEP.Contracts.Licencias;

/// <summary>
/// Petición de la clave personal de una licencia (antes Licencias_SolicitaClave.asp): la licencia y, para comprobar que
/// es su titular, su DNI y su fecha de nacimiento. La clave se manda al email de la licencia, nunca en la respuesta.
/// </summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Tipo">Tipo de licencia: <c>J</c> jugador (por defecto), <c>S</c> jugador en silla, <c>T</c> técnico o <c>A</c> juez-árbitro.</param>
/// <param name="Dni">DNI o NIE del titular, con la letra.</param>
/// <param name="FechaNacimiento">Fecha de nacimiento del titular.</param>
public sealed record SolicitudClaveDto(int? Licencia, string? Tipo, string? Dni, DateOnly? FechaNacimiento);

/// <summary>Clave enviada: a qué email (oculto en parte, como lo enseñaba la web antigua).</summary>
public sealed record ClaveEnviadaDto(string Email);
