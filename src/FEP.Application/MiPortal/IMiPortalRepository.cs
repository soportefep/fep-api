namespace FEP.Application.MiPortal;

/// <summary>Ficha de la persona con sesión, con los nombres de su provincia y comunidad.</summary>
public sealed record FichaPortalFila(
    int IdFicha, int? LicenciaJugador, int? LicenciaSilla, int? LicenciaTecnico, int? LicenciaArbitro, string? Nombre, string? Apellido1,
    string? Apellido2, string? Dni, DateTime? FechaNac, string? Genero, string? Foto, string? Domicilio, string? Localidad, string? CP,
    int? IdProvincia, string? Provincia, string? Comunidad, string? Telefono, string? Movil, string? Email, string? EnvioEmail);

/// <summary>La última licencia de un tipo (hasta el año actual) con su federación y clubes.</summary>
public sealed record LicenciaPortalFila(
    string Tipo, int? Anio, string? Tramitado, int? IdFederacion, string? Federacion, string? GestInd, string? Categoria,
    string? ClubLicencia, string? IdClubNacional, string? ClubNacional, string? TorneoNac, string? TipoTecnico, string? Prelicencia,
    DateTime? FechaFinLicencia);

/// <summary>Sanción de la ficha.</summary>
public sealed record SancionFila(DateTime? Fecha, string? Torneo, string? Sancion, string? InhabilitaNacional, string? InhabilitaProvincial);

/// <summary>Inscripción de la persona en un torneo.</summary>
public sealed record InscripcionPortalFila(
    int IdPrueba, string? Torneo, string? Club, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FechaInscripcion, string? Categoria,
    string? Genero, int? Jug1Licencia, string? Jugador1, string? Jugador2, string? Aleatorio);

/// <summary>Torneo (abierto o en juego).</summary>
public sealed record TorneoPortalFila(
    int IdPrueba, string? Torneo, string? Club, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FechaInscripcion);

/// <summary>Torneo jugado: el mejor cuadro (nivel) y la mejor ronda (avance) alcanzados.</summary>
public sealed record HistorialPortalFila(int? IdFederacion, string? Torneo, DateTime? FechaFin, string? Categoria, int? Nivel, int? Avance);

/// <summary>Provincia con su comunidad.</summary>
public sealed record ProvinciaFila(int IdProvincia, string? Provincia, int? IdComunidad, string? Comunidad);

/// <summary>Un dato cambiado, para <c>SFEP_HistorialCambios</c>.</summary>
public sealed record CambioHistorial(string Campo, string Anterior, string Nuevo);

/// <summary>Contacto ya validado y normalizado (mayúsculas como en la BD).</summary>
public sealed record ContactoNuevo(
    string Domicilio, string Localidad, string CP, int IdProvincia, int? IdComunidad, string? Telefono, string? Movil, string Email);

/// <summary>Lectura y cambios de Mi Portal. Todo con parámetros; la persona sale siempre del token (IdFicha).</summary>
public interface IMiPortalRepository
{
    /// <summary>
    /// Ficha cuya licencia (del tipo dado, o de cualquiera si es <c>null</c>) es esa y cuya clave personal es alguna de las
    /// dadas (distinguiendo mayúsculas). La clave nunca sale de la BD.
    /// </summary>
    Task<FederadoSesion?> AccesoAsync(char? tipo, int licencia, IReadOnlyList<string> claves, CancellationToken ct);

    Task<FichaPortalFila?> FichaAsync(int idFicha, CancellationToken ct);

    /// <summary>La última licencia de cada tipo que tiene la ficha, hasta ese año.</summary>
    Task<IReadOnlyList<LicenciaPortalFila>> LicenciasAsync(FichaPortalFila ficha, int anio, CancellationToken ct);

    Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct);

    /// <summary>Inscripciones con plazo abierto, torneos en juego, nacionales abiertos para él e historial.</summary>
    Task<(IReadOnlyList<InscripcionPortalFila> Inscripciones, IReadOnlyList<TorneoPortalFila> EnJuego, IReadOnlyList<TorneoPortalFila> Abiertos,
        IReadOnlyList<HistorialPortalFila> Historial)> CompeticionAsync(int licencia, int? anioNacimiento, string? genero, DateTime ahora, CancellationToken ct);

    Task<ProvinciaFila?> ProvinciaAsync(int idProvincia, CancellationToken ct);

    /// <summary>Nombre del club si existe y no está de baja.</summary>
    Task<string?> ClubActivoAsync(string idClub, CancellationToken ct);

    /// <summary>Guarda el contacto (si viene) y las comunicaciones, y apunta los cambios. Todo o nada.</summary>
    Task GuardarContactoAsync(int idFicha, ContactoNuevo? contacto, bool recibirComunicaciones, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct);

    /// <summary>Cambia la clave si la actual es alguna de las dadas. <c>false</c> si no coincide.</summary>
    Task<bool> CambiarClaveAsync(int idFicha, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct);

    /// <summary>
    /// Cambia el club nacional de la licencia de jugador de ese año si está tramitada y aún no ha jugado con otro equipo.
    /// <c>false</c> si no se ha podido.
    /// </summary>
    Task<bool> CambiarClubNacionalAsync(int idFicha, int anio, string idClub, CambioHistorial cambio, DateTime ahora, CancellationToken ct);
}

/// <summary>Foto de la ficha (JPEG) para el carné.</summary>
public interface IFotosFicha
{
    /// <summary>Los bytes de la foto, o <c>null</c> si no la hay o no se ha podido leer a tiempo.</summary>
    Task<byte[]?> FotoAsync(int licencia, CancellationToken ct);
}
