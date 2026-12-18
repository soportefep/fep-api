namespace FEP.Contracts.Gestion;

/// <summary>Primer paso para entrar en la gestión: el usuario y la clave del SFEP.</summary>
public sealed record InicioSesionGestionDto(string? Usuario, string? Clave);

/// <summary>
/// Usuario y clave correctos: se ha mandado un código de 6 cifras al correo del usuario. <c>Reto</c> identifica este
/// intento en el segundo paso; <c>Correo</c> es la dirección a la que ha ido, medio oculta.
/// </summary>
public sealed record RetoSesionGestionDto(string Reto, string Correo, DateTimeOffset Caduca);

/// <summary>Segundo paso: el reto del primer paso y el código que ha llegado por correo.</summary>
public sealed record CodigoSesionGestionDto(string? Reto, string? Codigo);

/// <summary>
/// Sesión de gestión abierta. El token lo guarda solo el servidor de FEP.Gestion, nunca el navegador. <c>Site</c> es la web
/// de noticias de su federación (FEP, CAN o GAL), si tiene; <c>Permisos</c>, lo que puede abrir.
/// </summary>
public sealed record SesionGestionDto(
    string Token, DateTimeOffset Caduca, string Nombre, int IdUsuario, int Federacion, string? Site, IReadOnlyList<string> Permisos);
