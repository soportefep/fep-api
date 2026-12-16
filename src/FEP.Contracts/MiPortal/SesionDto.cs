namespace FEP.Contracts.MiPortal;

/// <summary>Inicio de sesión en Mi Portal con el número de licencia y la clave personal (la de «Solicita tu clave»).</summary>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="Clave">Clave personal.</param>
/// <param name="Tipo">De qué licencia es el número: <c>J</c> jugador (por defecto), <c>S</c> silla, <c>T</c> técnico o <c>A</c> árbitro.</param>
public sealed record InicioSesionDto(int Licencia, string? Clave, string? Tipo = null);

/// <summary>
/// Sesión abierta. El token se manda en <c>Authorization: Bearer</c> a <c>/api/v1/me</c>; lo guarda el servidor de la
/// web (nunca el navegador) y caduca en <c>caduca</c>.
/// </summary>
/// <param name="Token">Token firmado de la sesión.</param>
/// <param name="Caduca">Cuándo deja de valer (UTC).</param>
/// <param name="Nombre">Nombre de la persona, para saludarla.</param>
/// <param name="Licencia">Licencia con la que ha entrado.</param>
/// <param name="Tipo">Tipo de esa licencia (J, S, T o A).</param>
public sealed record SesionDto(string Token, DateTimeOffset Caduca, string Nombre, int Licencia, string Tipo);
