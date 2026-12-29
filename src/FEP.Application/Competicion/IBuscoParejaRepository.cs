namespace FEP.Application.Competicion;

/// <summary>Torneo para «Busco pareja»: su nombre, modalidad y fin de la inscripción (hora de Madrid).</summary>
public sealed record TorneoBuscoPareja(int IdTorneo, string? Nombre, string? Modalidad, string? Circuito, DateTime? FinInscripcion);

/// <summary>Nombre y género de una licencia de jugador (de <c>SFEP_Fichas</c>), sin más datos personales.</summary>
public sealed record FichaBuscoPareja(int Licencia, string? Nombre, string? Apellido1, string? Apellido2, string? Genero);

/// <summary>Lo que hay que saber de una licencia antes de apuntarla en un torneo.</summary>
/// <param name="AnioNacimiento">De su ficha; <c>null</c> si no consta.</param>
/// <param name="AnioMinimo">El año de nacimiento más antiguo que admite el torneo; <c>null</c> si no lo dice.</param>
/// <param name="YaInscrito">Ya tiene una inscripción que le impide hacer otra en esa categoría.</param>
public sealed record SituacionBuscoPareja(int? AnioNacimiento, int? AnioMinimo, bool YaInscrito);

/// <summary>Fila de <c>SFEP_Torneos_BuscoPareja</c>. Estado: P = en la lista; V = ya inscrito; B = baja.</summary>
public sealed record AltaBuscoParejaFila(
    int Id, int IdTorneo, int Licencia, string? Jugador, string? Genero, string? Categoria, string? Lado, string? Provincia,
    string? Email, string? Observaciones, DateTime? Fecha, string? Estado);

/// <summary>Alta nueva (Estado P).</summary>
public sealed record NuevaAltaBuscoPareja(
    int IdTorneo, int Licencia, string Jugador, string? Genero, string Categoria, string Lado, string Provincia, string Email,
    string? Observaciones, DateTime Fecha);

/// <summary>Datos de un alta que el jugador puede cambiar.</summary>
public sealed record CambioAltaBuscoPareja(int Id, string Categoria, string Lado, string Provincia, string Email, string? Observaciones);

/// <summary>Contacto ya enviado (<c>SFEP_Torneos_BuscoPareja_Contactos</c>).</summary>
public sealed record NuevoContactoBuscoPareja(int IdAlta, int QuienLicencia, string QuienJugador, string QuienEmail, string Mensaje, DateTime Fecha);

/// <summary>Contactos guardados desde una fecha: para limitar envíos.</summary>
/// <param name="MismoRemitenteYDestino">De esa licencia a esa misma alta.</param>
/// <param name="DelRemitente">De esa licencia, a cualquiera.</param>
/// <param name="DelEmail">Desde ese email, a cualquiera.</param>
/// <param name="AlDestinatario">A esa alta, de cualquiera.</param>
public sealed record ContactosRecientes(int MismoRemitenteYDestino, int DelRemitente, int DelEmail, int AlDestinatario);

/// <summary>
/// «Busco pareja» de los torneos de menores (tablas <c>SFEP_Torneos_BuscoPareja</c> y
/// <c>SFEP_Torneos_BuscoPareja_Contactos</c>; la web de menores en ASP no está en el repositorio de la web antigua).
/// </summary>
public interface IBuscoParejaRepository
{
    /// <summary>Torneo visible y no borrado; <c>null</c> si no.</summary>
    Task<TorneoBuscoPareja?> TorneoAsync(int idTorneo, CancellationToken ct);

    /// <summary>Altas en la lista (Estado P) de un torneo, de la más antigua a la más nueva.</summary>
    Task<IReadOnlyList<AltaBuscoParejaFila>> DisponiblesAsync(int idTorneo, CancellationToken ct);

    /// <summary>Un alta en cualquier estado; <c>null</c> si no existe.</summary>
    Task<AltaBuscoParejaFila?> AltaAsync(int id, CancellationToken ct);

    /// <summary>Si esa licencia ya está en la lista (Estado P) de ese torneo.</summary>
    Task<bool> EnListaAsync(int idTorneo, int licencia, CancellationToken ct);

    /// <summary>Ficha con esa licencia de jugador; <c>null</c> si no existe.</summary>
    Task<FichaBuscoPareja?> FichaAsync(int licencia, CancellationToken ct);

    /// <summary>Edad de esa licencia y si ya está inscrita en ese torneo (para esa categoría).</summary>
    Task<SituacionBuscoPareja> SituacionAsync(int idTorneo, int licencia, string categoria, CancellationToken ct);

    /// <summary>
    /// Si la clave personal (<c>SFEP_Fichas.ClaveMod</c>) de esa licencia es esa. Se compara en la BD: la clave nunca
    /// sale de ella. Falso si la ficha no tiene clave.
    /// </summary>
    Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct);

    /// <summary>Guarda el alta y devuelve su identificador.</summary>
    Task<int> CrearAsync(NuevaAltaBuscoPareja alta, CancellationToken ct);

    /// <summary>Cambia los datos de un alta que sigue en la lista.</summary>
    Task ModificarAsync(CambioAltaBuscoPareja cambio, CancellationToken ct);

    /// <summary>Saca el alta de la lista (Estado B y la fecha del cambio).</summary>
    Task BajaAsync(int id, DateTime fecha, CancellationToken ct);

    /// <summary>Contactos guardados desde <paramref name="desde"/> (para el límite de envíos).</summary>
    Task<ContactosRecientes> ContactosRecientesAsync(int idAlta, int quienLicencia, string quienEmail, DateTime desde, CancellationToken ct);

    /// <summary>Guarda un contacto ya enviado.</summary>
    Task GuardarContactoAsync(NuevoContactoBuscoPareja contacto, CancellationToken ct);
}
