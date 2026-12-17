namespace FEP.Contracts.Licencias;

/// <summary>«Consultar tu licencia»: lo que ve la persona federada al entrar con su licencia y su clave (antes Licencias_TuLicenciaOk.asp).</summary>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Anio">Temporada en curso.</param>
/// <param name="FotoUrl">Foto de la ficha, si la tiene.</param>
/// <param name="Datos">Datos personales, solo para verlos: los cambia la federación de la licencia.</param>
/// <param name="Licencias">Su última licencia de cada tipo.</param>
/// <param name="RecibeComunicaciones">Si ha aceptado que la FEP le mande comunicaciones.</param>
/// <param name="ClubNacional">Club de competición nacional y si se puede cambiar; <c>null</c> sin licencia de jugador.</param>
/// <param name="Carne">El carné de jugador de la temporada.</param>
/// <param name="Sanciones">Sus sanciones, la más reciente primero.</param>
/// <param name="Inscripciones">Torneos por parejas en los que está inscrito y que no han terminado.</param>
/// <param name="Historico">Torneos jugados, el más reciente primero (100 como mucho).</param>
public sealed record FichaLicenciaDto(
    string Nombre, int Anio, string? FotoUrl, DatosFichaDto Datos, IReadOnlyList<LicenciaFichaDto> Licencias, bool RecibeComunicaciones,
    ClubNacionalDto? ClubNacional, CarneLicenciaDto Carne, IReadOnlyList<SancionFichaDto> Sanciones,
    IReadOnlyList<InscripcionFichaDto> Inscripciones, IReadOnlyList<TorneoJugadoDto> Historico);

/// <summary>Datos personales de la ficha. <c>Genero</c>: M o F. <c>Cuenta</c>: la de la domiciliación, con solo las cuatro últimas cifras.</summary>
public sealed record DatosFichaDto(
    string? Dni, string? Nombre, string? Apellido1, string? Apellido2, string? Genero, DateOnly? FechaNacimiento, string? Domicilio,
    string? CodigoPostal, string? Localidad, string? Provincia, string? Comunidad, string? Telefono, string? Movil, string? Email,
    string? FormaPago, string? Cuenta);

/// <summary>Una licencia de la ficha.</summary>
/// <param name="Tipo"><c>J</c> jugador, <c>T</c> técnico, <c>A</c> juez-árbitro o <c>S</c> silla.</param>
/// <param name="Numero">Número de licencia.</param>
/// <param name="UltimoAnio">Última temporada con licencia.</param>
/// <param name="Tramitada">Si está tramitada en la temporada en curso.</param>
/// <param name="Federacion">Federación de la licencia.</param>
/// <param name="Categoria">Categoría de la licencia (jugador).</param>
/// <param name="ClubAutonomico">Club de la licencia (jugador).</param>
/// <param name="TipoTecnico"><c>Monitor</c> o <c>Entrenador</c> (técnico).</param>
/// <param name="Prelicencia">Es una prelicencia (técnico y árbitro).</param>
public sealed record LicenciaFichaDto(
    string Tipo, int Numero, int? UltimoAnio, bool Tramitada, string? Federacion, string? Categoria, string? ClubAutonomico,
    string? TipoTecnico, bool? Prelicencia);

/// <summary>Club de competición nacional.</summary>
/// <param name="Nombre">El club actual; <c>null</c> si no tiene.</param>
/// <param name="SePuedeCambiar">Con la licencia de este año tramitada y sin haber jugado ya con un equipo.</param>
/// <param name="Motivo">Por qué no se puede cambiar.</param>
/// <param name="Clubes">Clubes renovados que se pueden elegir (vacío si no se puede cambiar).</param>
public sealed record ClubNacionalDto(string? Nombre, bool SePuedeCambiar, string? Motivo, IReadOnlyList<ClubAltaDto> Clubes);

/// <summary>Carné de jugador, que compone la web.</summary>
/// <param name="Disponible">Con la licencia anual de jugador tramitada este año.</param>
/// <param name="Motivo">Por qué no se puede descargar.</param>
/// <param name="Licencia">Número de licencia.</param>
/// <param name="ValidoHasta">Último día de validez.</param>
/// <param name="Expide">Federación que lo expide, como sale en el carné.</param>
public sealed record CarneLicenciaDto(bool Disponible, string? Motivo, int? Licencia, DateOnly? ValidoHasta, string? Expide);

/// <summary>Sanción.</summary>
public sealed record SancionFichaDto(DateOnly? Fecha, string? Torneo, string? Sancion, bool InhabilitaNacional, bool InhabilitaProvincial);

/// <summary>Torneo en el que está inscrito. <c>Estado</c>: abierta (plazo de inscripción abierto), cerrada (sin empezar) o en-juego.</summary>
public sealed record InscripcionFichaDto(
    int IdTorneo, string Torneo, string? Categoria, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion, string Estado);

/// <summary>Torneo jugado, con el mejor cuadro y la mejor ronda.</summary>
public sealed record TorneoJugadoDto(int IdTorneo, string Torneo, DateOnly? FechaFin, string? Categoria, string? Nivel, string? Ronda);

/// <summary>Cambio de los datos que se pueden cambiar en la web. Lo que va a <c>null</c> no se toca.</summary>
/// <param name="Licencia">Número de licencia de jugador, técnico, juez-árbitro o silla.</param>
/// <param name="Clave">Clave personal actual.</param>
/// <param name="ClaveNueva">Clave nueva: de 8 a 10 letras (sin tildes ni eñes) o números.</param>
/// <param name="RecibeComunicaciones">Recibir o no las comunicaciones de la FEP.</param>
/// <param name="IdClubNacional">Club de competición nacional.</param>
public sealed record CambiarFichaLicenciaDto(int? Licencia, string? Clave, string? ClaveNueva, bool? RecibeComunicaciones, string? IdClubNacional);
