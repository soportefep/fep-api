namespace FEP.Contracts.MiPortal;

/// <summary>Ficha y licencias de la persona con sesión (antes Licencias_TuLicenciaOk.asp). Solo la ve ella.</summary>
/// <param name="Nombre">Nombre.</param>
/// <param name="Apellido1">Primer apellido.</param>
/// <param name="Apellido2">Segundo apellido.</param>
/// <param name="Dni">DNI/NIE.</param>
/// <param name="FechaNacimiento">Fecha de nacimiento.</param>
/// <param name="Genero">M o F.</param>
/// <param name="FotoUrl">Foto de la ficha, si la tiene.</param>
/// <param name="Contacto">Datos de contacto y preferencias.</param>
/// <param name="ContactoEditable">
/// Si puede cambiar el domicilio, los teléfonos y el email aquí. No, si su licencia la gestiona su federación territorial
/// (<c>GestInd</c>): entonces se cambian allí. La clave, las comunicaciones y el club nacional se cambian siempre aquí.
/// </param>
/// <param name="FederacionGestora">Federación territorial que gestiona la ficha cuando no es editable aquí.</param>
/// <param name="Licencias">Licencias de jugador, silla, técnico y árbitro (la última de cada tipo).</param>
/// <param name="Sanciones">Sanciones, de la más reciente a la más antigua.</param>
public sealed record PerfilDto(
    string Nombre, string? Apellido1, string? Apellido2, string? Dni, DateOnly? FechaNacimiento, string? Genero, string? FotoUrl,
    ContactoDto Contacto, bool ContactoEditable, string? FederacionGestora, IReadOnlyList<LicenciaPortalDto> Licencias,
    IReadOnlyList<SancionDto> Sanciones);

/// <summary>Contacto y preferencias de la ficha.</summary>
/// <param name="Domicilio">Domicilio.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="CodigoPostal">Código postal (5 cifras).</param>
/// <param name="IdProvincia">Provincia.</param>
/// <param name="Provincia">Nombre de la provincia.</param>
/// <param name="Comunidad">Nombre de la comunidad autónoma.</param>
/// <param name="Telefono">Teléfono fijo.</param>
/// <param name="Movil">Móvil.</param>
/// <param name="Email">Email.</param>
/// <param name="RecibirComunicaciones">Si quiere recibir las comunicaciones de la FEP por email.</param>
public sealed record ContactoDto(
    string? Domicilio, string? Localidad, string? CodigoPostal, int? IdProvincia, string? Provincia, string? Comunidad,
    string? Telefono, string? Movil, string? Email, bool RecibirComunicaciones);

/// <summary>La última licencia de un tipo.</summary>
/// <param name="Tipo">J jugador, S silla, T técnico, A árbitro.</param>
/// <param name="TipoNombre">Jugador, Silla, Técnico/Monitor o Árbitro.</param>
/// <param name="Numero">Número de licencia.</param>
/// <param name="Temporada">Año de la última licencia de ese tipo (null si nunca la ha tramitado).</param>
/// <param name="Tramitada">Si esa licencia está tramitada.</param>
/// <param name="Vigente">Tramitada y de la temporada actual.</param>
/// <param name="Federacion">Federación de la licencia.</param>
/// <param name="Categoria">Modalidad o tarifa (anual, trimestral…).</param>
/// <param name="ClubLicencia">Club de la licencia (competición autonómica).</param>
/// <param name="ClubNacional">Club de competición nacional (solo jugador).</param>
/// <param name="IdClubNacional">Su identificador.</param>
/// <param name="PuedeCambiarClubNacional">Licencia de jugador de este año tramitada y sin jugar aún con otro equipo.</param>
/// <param name="Prelicencia">Si es prelicencia (técnico y árbitro).</param>
/// <param name="Carnet">Si se puede descargar el carné (licencia vigente).</param>
public sealed record LicenciaPortalDto(
    string Tipo, string TipoNombre, int Numero, int? Temporada, bool Tramitada, bool Vigente, string? Federacion, string? Categoria,
    string? ClubLicencia, string? ClubNacional, string? IdClubNacional, bool PuedeCambiarClubNacional, bool Prelicencia, bool Carnet);

/// <summary>Sanción deportiva.</summary>
public sealed record SancionDto(DateTime? Fecha, string? Torneo, string? Sancion, bool InhabilitaNacional, bool InhabilitaProvincial);

/// <summary>Competición de la persona: inscripciones, torneos abiertos para ella e historial.</summary>
/// <param name="Inscripciones">Inscrita con el plazo aún abierto (se pueden eliminar con el código).</param>
/// <param name="EnJuego">Torneos en los que está compitiendo ahora.</param>
/// <param name="Abiertos">Pruebas nacionales (FEP) con la inscripción abierta y alguna categoría de su edad y género.</param>
/// <param name="Historial">Torneos jugados, del más reciente al más antiguo.</param>
public sealed record CompeticionPortalDto(
    IReadOnlyList<InscripcionPortalDto> Inscripciones, IReadOnlyList<TorneoPortalDto> EnJuego, IReadOnlyList<TorneoPortalDto> Abiertos,
    IReadOnlyList<HistorialPortalDto> Historial);

/// <summary>Inscripción en un torneo.</summary>
/// <param name="IdPrueba">Torneo.</param>
/// <param name="Torneo">Nombre.</param>
/// <param name="Club">Club sede.</param>
/// <param name="FechaInicio">Inicio.</param>
/// <param name="FechaFin">Fin.</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción.</param>
/// <param name="Categoria">Categoría.</param>
/// <param name="Genero">M, F o X.</param>
/// <param name="Pareja">Nombre de la pareja.</param>
/// <param name="Codigo">Código de la inscripción (para eliminarla).</param>
public sealed record InscripcionPortalDto(
    int IdPrueba, string? Torneo, string? Club, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion,
    string? Categoria, string? Genero, string? Pareja, string? Codigo);

/// <summary>Torneo.</summary>
public sealed record TorneoPortalDto(
    int IdPrueba, string? Torneo, string? Club, string? Provincia, DateTime? FechaInicio, DateTime? FechaFin, DateTime? FinInscripcion);

/// <summary>Torneo jugado y hasta dónde llegó.</summary>
/// <param name="Torneo">Nombre.</param>
/// <param name="FechaFin">Fin.</param>
/// <param name="Nacional">Si es de la FEP.</param>
/// <param name="Categoria">Categoría.</param>
/// <param name="Cuadro">Cuadro (Primera, Segunda, Previa…).</param>
/// <param name="Resultado">Campeón, Finalista, Semifinalista…</param>
public sealed record HistorialPortalDto(string? Torneo, DateTime? FechaFin, bool Nacional, string? Categoria, string? Cuadro, string? Resultado);

/// <summary>Cambio de los datos de contacto y de las comunicaciones.</summary>
/// <param name="Domicilio">Domicilio.</param>
/// <param name="Localidad">Localidad.</param>
/// <param name="CodigoPostal">Código postal (5 cifras).</param>
/// <param name="IdProvincia">Provincia.</param>
/// <param name="Telefono">Teléfono fijo (opcional).</param>
/// <param name="Movil">Móvil.</param>
/// <param name="Email">Email.</param>
/// <param name="RecibirComunicaciones">Si quiere recibir las comunicaciones de la FEP.</param>
public sealed record CambioContactoDto(
    string? Domicilio, string? Localidad, string? CodigoPostal, int? IdProvincia, string? Telefono, string? Movil, string? Email,
    bool RecibirComunicaciones);

/// <summary>Cambio de la clave personal.</summary>
/// <param name="Actual">Clave actual.</param>
/// <param name="Nueva">Clave nueva: de 8 a 10 letras o cifras (también . _ ! * #).</param>
public sealed record CambioClaveDto(string? Actual, string? Nueva);

/// <summary>Cambio del club de competición nacional.</summary>
/// <param name="IdClub">Club (de alta).</param>
public sealed record CambioClubNacionalDto(string? IdClub);
