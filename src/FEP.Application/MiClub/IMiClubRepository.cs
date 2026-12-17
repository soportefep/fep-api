using FEP.Application.MiPortal;

namespace FEP.Application.MiClub;

/// <summary>El club que entra en Mi Club: su código (<c>SFEP_Clubes.IdClub</c>, texto de 7 cifras) y su nombre.</summary>
public sealed record ClubSesion(string IdClub, string Nombre);

/// <summary>Fila de <c>SFEP_Clubes</c> con lo que enseña Mi Club, y si está renovado este año (<c>SFEP_Clubes_Licencia</c>).</summary>
public sealed record ClubFila(
    string IdClub, string? Club, string? Provincia, string? Comunidad, string? Baja, string? Renovado, string? Asamblea,
    string? Direccion, string? Localidad, string? CP, string? Telefono, string? Telefono2, string? Fax, string? Email, string? Web,
    string? Contacto, string? Presidente, string? Cif, string? NumRegistro,
    int? PistasCubCristal, int? PistasCubMuro, int? PistasDesCristal, int? PistasDesMuro, int? PistasInd,
    string? ReservaWeb, string? ReservaSms, string? ReservaTelf, string? Clases, string? OrganizaPartidos, string? Latitud, string? Longitud,
    ResponsableFila? Responsable = null);

/// <summary>
/// Responsable del club (columnas <c>RespNombre</c>… de <c>SFEP_Clubes</c>). En <see cref="ClubFila"/> es <c>null</c> si la BD
/// aún no tiene esas columnas (docs/sql/responsable-club.sql).
/// </summary>
public sealed record ResponsableFila(string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Email);

/// <summary>Torneo por equipos de clubes, visible, con algún plazo que termina desde <c>desde</c> en adelante.</summary>
/// <param name="Participa">El club puede participar: está en la lista del torneo, o el torneo es para todos o para los renovados y lo está.</param>
public sealed record PruebaAbiertaFila(
    int IdPrueba, string? Torneo, string? Sede, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin, string? Preinscripcion,
    DateTime? FinPreinscripcion, DateTime? FinInscripcion, bool Participa);

/// <summary>Preinscripción no borrada del club (<c>SFEP_TorneosEquipos_Acesso</c>) y cuántos equipos se han creado con ella.</summary>
public sealed record PreinscripcionClubFila(
    int IdAcceso, int IdPrueba, string? Codigo, string? MandadoMail, string? CodigoPasarela, string? Fp, decimal? Precio,
    int? EquiposMasc, int? EquiposFem, int? EquiposMix, int EquiposCreados);

/// <summary>Un equipo del club con su torneo.</summary>
public sealed record EquipoClubFila(
    int IdEquipo, int IdPrueba, string? Torneo, string? Sede, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin,
    DateTime? FinInscripcion, string? NombreEquipo, int? NumEquipo, string? Categoria, string? Genero, string? Clave, string? Aceptado,
    string? Capitan, int? LicenciaCapitan, string? Telefono, string? Email, string? Responsable, IReadOnlyList<int> Entrenadores);

/// <summary>Jugador de un equipo.</summary>
public sealed record JugadorEquipoFila(int IdEquipo, int? Licencia, string? Nombre, string? Categoria, string? Genero);

/// <summary>Valores nuevos de <c>SFEP_Clubes</c> (por nombre de columna) que el club cambia él mismo.</summary>
public sealed record DatosClubNuevos(IReadOnlyDictionary<string, object?> Columnas);

/// <summary>Acceso a datos de Mi Club. Todo con parámetros: el club sale siempre del token.</summary>
public interface IMiClubRepository
{
    /// <summary>El club si alguna de las claves coincide con <c>SFEP_Clubes.ClaveMod</c>; prueba el código tal cual y con ceros delante.</summary>
    Task<ClubSesion?> AccesoAsync(IReadOnlyList<string> codigos, IReadOnlyList<string> claves, CancellationToken ct);

    Task<ClubFila?> ClubAsync(string idClub, int anio, CancellationToken ct);

    /// <summary>Equipos no borrados del club (inscritos con su código o con una preinscripción suya), con su torneo.</summary>
    Task<IReadOnlyList<EquipoClubFila>> EquiposAsync(string idClub, CancellationToken ct);

    Task<IReadOnlyList<JugadorEquipoFila>> JugadoresAsync(IReadOnlyList<int> idsEquipo, CancellationToken ct);

    /// <summary>Nombre de cada licencia de técnico que se encuentre.</summary>
    Task<IReadOnlyDictionary<int, string>> TecnicosAsync(IReadOnlyList<int> licencias, CancellationToken ct);

    /// <summary>Guarda los datos y apunta cada cambio en <c>SFEP_Clubes_HistorialCambios</c>, en una transacción.</summary>
    Task GuardarDatosAsync(string idClub, DatosClubNuevos datos, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct);

    /// <summary>Torneos por equipos de clubes con algún plazo que termina en <paramref name="desde"/> o después.</summary>
    Task<IReadOnlyList<PruebaAbiertaFila>> PruebasAbiertasAsync(string idClub, int anio, DateTime desde, CancellationToken ct);

    /// <summary>Preinscripciones no borradas del club en esos torneos.</summary>
    Task<IReadOnlyList<PreinscripcionClubFila>> PreinscripcionesAsync(string idClub, IReadOnlyList<int> idsPrueba, CancellationToken ct);

    /// <summary>Cambia la clave si la actual coincide; false si no.</summary>
    Task<bool> CambiarClaveAsync(string idClub, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct);
}
