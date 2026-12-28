namespace FEP.Contracts.Competicion;

/// <summary>Torneo en un listado.</summary>
/// <param name="Id">Identificador público del torneo (<c>IdPrueba</c>).</param>
/// <param name="Federacion">Federación organizadora (0 = FEP).</param>
/// <param name="Nombre">Nombre del torneo.</param>
/// <param name="FechaInicio">Fecha de inicio.</param>
/// <param name="FechaFin">Fecha de fin.</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción (hora de Madrid).</param>
/// <param name="Club">Club sede.</param>
/// <param name="Ciudad">Ciudad.</param>
/// <param name="Modalidad">Modalidad.</param>
/// <param name="Tipo">Tipo de torneo (PAREJAS, EQUIPOS…).</param>
/// <param name="CartelUrl">Cartel del torneo, si lo tiene.</param>
/// <param name="Grupos">Grupos de competición (<c>absoluto</c>, <c>menores</c>, <c>veteranos</c>, <c>silla</c>) según la
/// categoría de su prueba en el calendario. Vacía si el torneo no está en el calendario o su categoría no es de ningún grupo.</param>
/// <param name="FinPreinscripcion">Solo torneos por equipos con preinscripción: fin del plazo para preinscribirse (hora de Madrid).</param>
/// <param name="Enlace">Página del torneo fuera de la FEP (la de su federación u organizador), si se gestiona allí. Solo en el listado del Programa Impulso.</param>
public sealed record TorneoResumenDto(
    int Id, int Federacion, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion,
    string? Club, string? Ciudad, string? Modalidad, string? Tipo, string? CartelUrl, IReadOnlyList<string> Grupos,
    DateTime? FinPreinscripcion = null, string? Enlace = null);

/// <summary>Ficha de un torneo (sin cuadros: están en los endpoints de cuadros).</summary>
/// <param name="Id">Identificador público del torneo (<c>IdPrueba</c>).</param>
/// <param name="Federacion">Federación organizadora (0 = FEP).</param>
/// <param name="Nombre">Nombre del torneo.</param>
/// <param name="FechaInicio">Fecha de inicio.</param>
/// <param name="FechaFin">Fecha de fin.</param>
/// <param name="FinInscripcion">Fin del plazo de inscripción (en torneos por equipos, el de la preinscripción de equipos).</param>
/// <param name="FinInscripcionJugadores">Solo torneos por equipos: fin del plazo para inscribir jugadores.</param>
/// <param name="Tipo">Tipo de torneo (PAREJAS, EQUIPOS…).</param>
/// <param name="Modalidad">Modalidad.</param>
/// <param name="Ciudad">Ciudad.</param>
/// <param name="Provincia">Provincia (código).</param>
/// <param name="Club">Club sede, si lo hay.</param>
/// <param name="CartelUrl">Cartel del torneo.</param>
/// <param name="PagoTpv">Se paga la inscripción con tarjeta.</param>
/// <param name="Wildcard">Se pueden solicitar invitaciones (wildcard).</param>
/// <param name="Entrenadores">Número de entrenadores que se pueden acreditar.</param>
/// <param name="InfoAdicional">Información adicional (texto tal cual).</param>
/// <param name="InfoInscripcion">Información del formulario de inscripción.</param>
/// <param name="Observaciones">Observaciones.</param>
/// <param name="InfoImagen">Información sobre derechos de imagen.</param>
/// <param name="InfoSeguridad">Información de seguridad.</param>
/// <param name="Categorias">Categorías en las que se puede inscribir.</param>
/// <param name="Jueces">Jueces del torneo (sin datos de contacto).</param>
/// <param name="Documentos">Documentos de interés.</param>
/// <param name="VideoUrl">
/// Vídeo del torneo en YouTube (<c>https://www.youtube.com/watch?v=…</c>) que se guarda en la gestión (Torneos_Video.asp),
/// si está marcado como visible; <c>null</c> si no hay.
/// </param>
/// <param name="Marcadores">Marcadores on-line activos (los partidos que se están arbitrando en directo), por partido.</param>
/// <param name="Videos">Retransmisión en YouTube de cada partido (la que se guarda en el arbitraje activo), por partido del cuadro.</param>
/// <param name="Retransmitidos">
/// Partidos del cuadro (<c>idPartido</c>) con marcador en el arbitraje activo, publicado o no: todos se retransmiten en directo.
/// </param>
/// <param name="Notificaciones">
/// Notificaciones del torneo que escribe la FEP en la gestión (Torneos_Notificaciones.asp), en HTML saneado (lista blanca:
/// sin scripts, eventos ni estilos); <c>null</c> si no hay. Los adjuntos van en <paramref name="Documentos"/>.
/// </param>
/// <param name="InscripcionWeb">
/// La pareja se inscribe (y paga) en la web nueva: torneo de parejas de la FEP que antes se inscribía en Camp_Parejas.asp
/// y la pasarela de pago está configurada. Si no, «Inscribirme» sigue llevando a la web actual.
/// </param>
/// <param name="Empresas">Torneo de empresas (<c>Empresas='S'</c>): ya no se organizan, solo queda su histórico.</param>
/// <param name="ClaseEquipos">Solo torneos por equipos: de quién son los equipos (CLUBES, AUTONOMICA…).</param>
/// <param name="FinPreinscripcionClub">
/// Hasta cuándo puede un club preinscribirse (hora de Madrid); <c>null</c> si en este torneo no se preinscriben clubes.
/// </param>
/// <param name="Copa">
/// Copa de España de Ligas Autonómicas: los equipos los crea y los paga cada federación, con su propio proceso.
/// </param>
/// <param name="Liga">Liga (<c>Liga='S'</c>), por equipos o por parejas. En las de equipos, las categorías llevan la cuota de cada equipo.</param>
/// <param name="Inclusivo">
/// Circuito inclusivo por parejas (<c>Circuito='INCLUSIVO'</c>): se inscribe en Camp_Parejas_Inclusivo.asp, que no cobra por la web.
/// </param>
/// <param name="Clasificatorios">
/// Clasificatorios de menores de cada federación, si este torneo es el que los agrupa (Camp_Clasificatorio.asp); vacío en los demás.
/// </param>
/// <param name="CopaParejas">Copa por parejas: a cada pareja la inscribe su federación, con su clave, y después paga la pareja.</param>
/// <param name="Grupos">
/// Grupo del torneo, como en el listado: <c>absoluto</c>, <c>menores</c>, <c>veteranos</c> o <c>silla</c> (que tiene la modalidad ABSOLUTO).
/// </param>
public sealed record TorneoDetalleDto(
    int Id, int Federacion, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, DateTime? FinInscripcion,
    DateTime? FinInscripcionJugadores, string? Tipo, string? Modalidad, string? Ciudad, int? Provincia, ClubTorneoDto? Club,
    string? CartelUrl, bool PagoTpv, bool Wildcard, int Entrenadores, string? InfoAdicional, string? InfoInscripcion,
    string? Observaciones, string? InfoImagen, string? InfoSeguridad, IReadOnlyList<CategoriaInscripcionDto> Categorias,
    IReadOnlyList<JuezTorneoDto> Jueces, IReadOnlyList<DocumentoTorneoDto> Documentos,
    string? VideoUrl = null, IReadOnlyList<MarcadorTorneoDto>? Marcadores = null, IReadOnlyList<VideoPartidoDto>? Videos = null,
    IReadOnlyList<int>? Retransmitidos = null, string? Notificaciones = null, bool InscripcionWeb = false, bool Empresas = false,
    string? ClaseEquipos = null, DateTime? FinPreinscripcionClub = null, bool Copa = false, bool Liga = false,
    bool Inclusivo = false, IReadOnlyList<ClasificatorioDto>? Clasificatorios = null, bool CopaParejas = false,
    IReadOnlyList<string>? Grupos = null);

/// <summary>Clasificatorio de menores de una federación, con su propia ficha.</summary>
/// <param name="Id">Torneo (el <c>id</c> de su ficha).</param>
/// <param name="Federacion">Federación autonómica que lo organiza.</param>
/// <param name="NombreFederacion">Nombre corto de la federación, como está en la gestión.</param>
/// <param name="Nombre">Nombre del torneo.</param>
/// <param name="FechaInicio">Primer día.</param>
/// <param name="FechaFin">Último día.</param>
/// <param name="Ciudad">Ciudad donde se juega.</param>
public sealed record ClasificatorioDto(
    int Id, int Federacion, string? NombreFederacion, string Nombre, DateOnly? FechaInicio, DateOnly? FechaFin, string? Ciudad);

/// <summary>Marcador on-line de un partido del torneo.</summary>
/// <param name="IdPartido">Partido del cuadro (el <c>idPartido</c> de los cuadros y horarios), si se sabe.</param>
/// <param name="Url">Página del marcador en directo (para un iframe).</param>
/// <param name="EnJuego">
/// El partido se está jugando: el marcador está publicado, el torneo no ha terminado y el partido es de hoy (la gestión
/// no marca el final del partido; la web lo da por terminado en cuanto tiene resultado).
/// </param>
public sealed record MarcadorTorneoDto(int? IdPartido, string Url, bool EnJuego = false);

/// <summary>Club sede de un torneo.</summary>
/// <param name="Id">Código del club.</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Direccion">Dirección.</param>
/// <param name="Web">Web.</param>
/// <param name="Latitud">Latitud (grados decimales).</param>
/// <param name="Longitud">Longitud (grados decimales).</param>
public sealed record ClubTorneoDto(string Id, string Nombre, string? Direccion, string? Web, decimal? Latitud, decimal? Longitud);

/// <summary>Categoría de inscripción de un torneo con sus requisitos.</summary>
/// <param name="Id">Identificador (el tipo de categoría, o el id de la categoría de liga).</param>
/// <param name="Nombre">Nombre.</param>
/// <param name="Genero">Género (M, F o X).</param>
/// <param name="Cuota">Cuota de inscripción.</param>
/// <param name="AnioNacimientoDesde">Año de nacimiento más antiguo admitido.</param>
/// <param name="AnioNacimientoHasta">Año de nacimiento más reciente admitido.</param>
/// <param name="RankingDesde">Posición de ranking mínima exigida (0 = sin límite).</param>
/// <param name="RankingHasta">Posición de ranking máxima exigida (0 = sin límite).</param>
/// <param name="SunpadDesde">Nivel Sunpad mínimo.</param>
/// <param name="SunpadHasta">Nivel Sunpad máximo.</param>
/// <param name="ComunidadResidencia">Comunidad de residencia exigida.</param>
/// <param name="ComunidadClub">Comunidad del club exigida.</param>
/// <param name="ProvinciaResidencia">Provincia de residencia exigida.</param>
/// <param name="ProvinciaClub">Provincia del club exigida.</param>
/// <param name="Comunitarios">Admite comunitarios.</param>
/// <param name="Extranjeros">Admite extranjeros.</param>
/// <param name="Residentes">Admite residentes.</param>
/// <param name="ExigeLicenciaRenovada">Exige tener la licencia renovada.</param>
public sealed record CategoriaInscripcionDto(
    string Id, string Nombre, string? Genero, decimal? Cuota, int? AnioNacimientoDesde, int? AnioNacimientoHasta,
    int? RankingDesde, int? RankingHasta, decimal? SunpadDesde, decimal? SunpadHasta, string? ComunidadResidencia,
    string? ComunidadClub, string? ProvinciaResidencia, string? ProvinciaClub, bool Comunitarios, bool Extranjeros,
    bool Residentes, bool ExigeLicenciaRenovada);

/// <summary>Juez de un torneo.</summary>
/// <param name="Nombre">Nombre completo.</param>
/// <param name="Tipo">Función (juez árbitro, adjunto…).</param>
/// <param name="Id">Su asignación al torneo (<c>IdJuez</c>), para firmar sus autorizaciones y pedir su certificado.</param>
/// <param name="Firmado">Ha firmado sus autorizaciones en este torneo.</param>
public sealed record JuezTorneoDto(string Nombre, string? Tipo, int? Id = null, bool? Firmado = null);

/// <summary>Documento de un torneo.</summary>
/// <param name="Nombre">Nombre del documento.</param>
/// <param name="Url">Dirección del fichero.</param>
public sealed record DocumentoTorneoDto(string Nombre, string Url);

/// <summary>Retransmisión en YouTube de un partido del torneo.</summary>
/// <param name="IdPartido">Partido del cuadro (el <c>idPartido</c> de los cuadros y horarios).</param>
/// <param name="Url">Vídeo de YouTube (<c>https://www.youtube.com/watch?v=…</c>).</param>
public sealed record VideoPartidoDto(int IdPartido, string Url);
