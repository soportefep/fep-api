namespace FEP.Contracts.MiClub;

/// <summary>Inicio de sesión de Mi Club: código del club (IdClub, p. ej. 0129026) y su clave.</summary>
public sealed record InicioSesionClubDto(string? Club, string? Clave);

/// <summary>Sesión de Mi Club abierta: el token (solo para el servidor de la web), cuándo caduca y qué club es.</summary>
public sealed record SesionClubDto(string Token, DateTimeOffset Caduca, string Nombre, string IdClub);

/// <summary>Ficha del club: los datos que cambia el propio club y los que solo cambia la federación.</summary>
public sealed record FichaClubDto(
    string IdClub,
    string Nombre,
    string? Provincia,
    string? Comunidad,
    bool Baja,
    bool? RenovadoEsteAnio,
    bool Asamblea,
    DatosClubDto Datos,
    ResponsableClubDto? Responsable = null,
    bool ResponsableDisponible = false);

/// <summary>
/// Responsable del club para los torneos por equipos (columnas <c>Resp*</c> de <c>SFEP_Clubes</c>, docs/sql/responsable-club.sql):
/// rellena sus preinscripciones. <see cref="FichaClubDto.ResponsableDisponible"/> es <c>false</c> mientras la BD no tenga esas columnas.
/// </summary>
public sealed record ResponsableClubDto(string? Nombre, string? Apellidos, string? Dni, string? Telefono, string? Email);

/// <summary>
/// Torneo por equipos de clubes, con algún plazo abierto, en el que el club puede participar, con sus preinscripciones.
/// <c>FinPreinscripcion</c>: hasta cuándo puede preinscribirse (hora de Madrid); <c>FinInscripcion</c>: hasta cuándo se
/// pueden crear equipos. <c>SePuedePreinscribir</c> y <c>SePuedenCrearEquipos</c>: si cada plazo está abierto ahora.
/// </summary>
public sealed record PruebaAbiertaClubDto(
    int IdPrueba,
    string Torneo,
    string? Sede,
    string? Provincia,
    DateTime? FechaInicio,
    DateTime? FechaFin,
    DateTime? FinPreinscripcion,
    DateTime? FinInscripcion,
    bool SePuedePreinscribir,
    bool SePuedenCrearEquipos,
    IReadOnlyList<PreinscripcionMiClubDto> Preinscripciones);

/// <summary>
/// Preinscripción del club en un torneo. <c>Estado</c>: <c>validada</c> (la federación ya mandó el código y con él se crean
/// los equipos), <c>en-revision</c> (pagada, gratis o por transferencia: falta que la federación la revise) o
/// <c>pendiente-pago</c>. El <c>Codigo</c> solo va si está validada.
/// </summary>
public sealed record PreinscripcionMiClubDto(
    int IdAcceso, string Estado, string? Codigo, int EquiposMasculinos, int EquiposFemeninos, int EquiposMixtos, int EquiposCreados);

/// <summary>Datos que el club puede cambiar él mismo (cada cambio queda en <c>SFEP_Clubes_HistorialCambios</c>).</summary>
public sealed record DatosClubDto(
    string? Nombre,
    string? Direccion,
    string? Localidad,
    string? CodigoPostal,
    string? Telefono,
    string? Telefono2,
    string? Fax,
    string? Email,
    string? Web,
    string? Contacto,
    string? Presidente,
    string? Cif,
    string? NumRegistro,
    int? PistasCubiertasCristal,
    int? PistasCubiertasMuro,
    int? PistasDescubiertasCristal,
    int? PistasDescubiertasMuro,
    int? PistasIndividuales,
    bool ReservaWeb,
    bool ReservaSms,
    bool ReservaTelefono,
    bool Clases,
    bool OrganizaPartidos,
    string? Latitud,
    string? Longitud);

/// <summary>Torneo por equipos en el que el club tiene algún equipo inscrito.</summary>
public sealed record TorneoClubDto(
    int IdPrueba,
    string Torneo,
    string? Sede,
    string? Provincia,
    DateTime? FechaInicio,
    DateTime? FechaFin,
    DateTime? FinInscripcion,
    IReadOnlyList<EquipoClubDto> Equipos);

/// <summary>Equipo del club en un torneo, con su clave (la que se pide para gestionarlo).</summary>
public sealed record EquipoClubDto(
    int IdEquipo,
    string? Nombre,
    int? Numero,
    string? Categoria,
    string? Genero,
    string? Clave,
    bool? Aceptado,
    CapitanEquipoDto? Capitan,
    string? Responsable,
    IReadOnlyList<PersonaEquipoDto> Entrenadores,
    IReadOnlyList<JugadorEquipoDto> Jugadores);

/// <summary>Capitán del equipo.</summary>
public sealed record CapitanEquipoDto(string? Nombre, int? Licencia, string? Telefono, string? Email);

/// <summary>Entrenador del equipo: licencia y, si se encuentra su ficha, nombre.</summary>
public sealed record PersonaEquipoDto(int Licencia, string? Nombre);

/// <summary>Jugador del equipo.</summary>
public sealed record JugadorEquipoDto(int? Licencia, string Nombre, string? Categoria, string? Genero);
