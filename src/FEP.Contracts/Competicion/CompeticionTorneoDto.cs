using System.Text.Json.Serialization;

namespace FEP.Contracts.Competicion;

/// <summary>Parejas inscritas en un torneo, por categoría y género (solo inscripciones no borradas).</summary>
/// <param name="IdTorneo">Identificador público del torneo (<c>IdPrueba</c>).</param>
/// <param name="Categorias">Listas de inscritos visibles, una por categoría y género.</param>
/// <param name="Coaches">
/// Coach (técnicos/as) que las parejas han pedido acreditar, con licencia de técnico tramitada en el año del torneo; por
/// nombre. Sin número de licencia.
/// </param>
public sealed record InscritosTorneoDto(int IdTorneo, IReadOnlyList<CategoriaInscritosDto> Categorias, IReadOnlyList<CoachInscritoDto>? Coaches = null);

/// <summary>Coach inscrito en un torneo.</summary>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="AceptaClausulas">Ha aceptado las cláusulas del torneo.</param>
/// <param name="Insc">Una inscripción en la que es coach, para firmar sus autorizaciones (<c>responsables/coach-pareja/{insc}/{puesto}</c>).</param>
/// <param name="Puesto">Si en esa inscripción es el primer coach (1) o el segundo (2, torneos de menores).</param>
public sealed record CoachInscritoDto(string Nombre, bool AceptaClausulas, int? Insc = null, int Puesto = 1);

/// <summary>Inscritos de una categoría y un género.</summary>
/// <param name="Categoria">Categoría tal como está guardada (<c>ABSOLUTO</c>, <c>Cat40</c>…, o la categoría de liga).</param>
/// <param name="Genero">Género tal como está guardado (M, F o X).</param>
/// <param name="Nombre">Nombre para mostrar («Absoluta masculina», «Categoría +40 años femenina»…).</param>
/// <param name="Parejas">Parejas, de más a menos puntos (a igualdad, antes la última inscrita).</param>
public sealed record CategoriaInscritosDto(string Categoria, string Genero, string Nombre, IReadOnlyList<ParejaInscritaDto> Parejas);

/// <summary>Pareja inscrita.</summary>
/// <param name="IdPareja">Número de inscripción.</param>
/// <param name="Jugadores">Jugadores (uno solo si busca pareja).</param>
/// <param name="Puntos">Puntos de la pareja con los que se inscribió (los del ranking que se usa para el sorteo).</param>
/// <param name="FechaInscripcion">Cuándo se inscribió (hora de Madrid); <c>null</c> si no consta.</param>
public sealed record ParejaInscritaDto(int? IdPareja, IReadOnlyList<JugadorPublicoDto> Jugadores, decimal? Puntos, DateTime? FechaInscripcion = null);

/// <summary>Equipos inscritos en un torneo por equipos, por género y categoría (solo inscripciones no borradas).</summary>
/// <param name="IdTorneo">Identificador público del torneo (<c>IdPrueba</c>).</param>
/// <param name="Grupos">
/// Una lista por género (masculino, femenino y mixto, en ese orden) y, dentro, por categoría; solo las que tienen equipos.
/// </param>
/// <param name="Publicado">
/// Si el listado ya es público del todo: cuando ha cerrado la inscripción de equipos o ha empezado el torneo. Mientras tanto,
/// <c>false</c> y de cada equipo solo su número, nombre, club y comunidad (sin jugadores, capitán/a, técnicos ni puntos).
/// </param>
public sealed record EquiposInscritosDto(int IdTorneo, IReadOnlyList<GrupoEquiposDto> Grupos, bool Publicado = true);

/// <summary>Equipos inscritos de un género y una categoría.</summary>
/// <param name="Genero">Género tal como está guardado (M, F o X).</param>
/// <param name="Categoria">
/// Categoría para mostrar si el torneo las tiene («Primera categoría»… en las copas por categorías; «Infantil», «Cadete»
/// o «Junior» en menores); <c>null</c> si no.
/// </param>
/// <param name="Nombre">Nombre para mostrar («Masculino», «Femenino · Primera categoría»…).</param>
/// <param name="Equipos">Equipos por orden de club (o de nombre) y número de equipo, como la web pública.</param>
/// <param name="MaxJugadores">
/// Máximo de jugadores por equipo de este género: <c>NumJugMax</c> de <c>SFEP_Torneos_Desglose</c>, el que usa el formulario
/// de inscripción de la web (Camp_Equipos_Equipo.asp); <c>null</c> si el torneo no lo tiene.
/// </param>
public sealed record GrupoEquiposDto(
    string Genero, string? Categoria, string Nombre, IReadOnlyList<EquipoInscritoDto> Equipos, int? MaxJugadores = null);

/// <summary>Equipo inscrito: su capitán/a (solo el nombre, como el listado en Excel de la web: decisión del 04/12/2026), sin contacto.</summary>
/// <param name="Id">Número del equipo (<c>IdEquipo</c>).</param>
/// <param name="Nombre">Nombre del equipo; si no tiene, el de su club (o su federación) y su número de equipo.</param>
/// <param name="Club">Club al que representa, si es un club.</param>
/// <param name="Comunidad">Comunidad a la que representa (en las copas por comunidades) o la de su club.</param>
/// <param name="Puntos">Puntos del equipo con los que se inscribió.</param>
/// <param name="Jugadores">Jugadores del equipo (no borrados), de más a menos puntos.</param>
/// <param name="Capitan">Nombre del capitán/a del equipo, si lo tiene (sin teléfono ni email).</param>
/// <param name="Coaches">Coach del equipo (hasta 5), en su orden, con sus comprobaciones; sin licencia ni contacto.</param>
/// <param name="FechaInscripcion">Cuándo se inscribió (<c>FechaInsc</c>); <c>null</c> si no consta.</param>
/// <param name="CapitanFirmado">El capitán/a ha firmado sus autorizaciones (<c>FechaAceptacionCapitan</c>).</param>
public sealed record EquipoInscritoDto(
    int Id, string Nombre, string? Club, string? Comunidad, decimal? Puntos, IReadOnlyList<JugadorPublicoDto> Jugadores,
    string? Capitan = null, IReadOnlyList<CoachEquipoDto>? Coaches = null, DateTime? FechaInscripcion = null, bool? CapitanFirmado = null);

/// <summary>
/// Coach de un equipo, como lo enseñaba Camp_Equipos_Integrantes.asp. Para ejercer de coach tiene que tener la licencia
/// de técnico al día y estar en el Registro Nacional de Técnicos.
/// </summary>
/// <param name="Nombre">Nombre completo, de su ficha de técnico.</param>
/// <param name="LicenciaAlDia">Licencia de técnico tramitada del año del torneo.</param>
/// <param name="RegistroTecnicos">Inscrito en el Registro Nacional de Técnicos.</param>
/// <param name="Firmado">Ha firmado las autorizaciones del equipo.</param>
/// <param name="Hueco">Cuál de los coach del equipo es (1 a 5: Coach…Coach5), para firmar y pedir su certificado.</param>
public sealed record CoachEquipoDto(string Nombre, bool LicenciaAlDia, bool RegistroTecnicos, bool Firmado, int? Hueco = null);

/// <summary>Jugador en un listado público (solo el nombre y datos deportivos: nunca DNI, teléfono, email ni nacimiento).</summary>
/// <param name="Nombre">Nombre y apellidos.</param>
/// <param name="Federacion">Abreviatura de la federación de su licencia más reciente.</param>
/// <param name="Ranking">Posición en el ranking (hoy no la guarda la inscripción: siempre <c>null</c>).</param>
/// <param name="Puntos">Puntos del jugador con los que se inscribió.</param>
/// <param name="Licencia">Número de licencia (en los equipos; en las parejas, <c>null</c>).</param>
/// <param name="Categoria">Categoría por edad con la que se inscribió (ABSOLUTO, JUNIOR, CAT35…; en los equipos).</param>
/// <param name="IdInscripcion">
/// Número del jugador inscrito en el equipo (<c>IdTJ</c>), el de los enlaces para firmar las autorizaciones y descargar el
/// certificado de participación (en los equipos; en las parejas, <c>null</c>).
/// </param>
/// <param name="Firmado">
/// Si ya ha firmado las autorizaciones de la inscripción (en los equipos, <c>FechaAceptacion</c>; en las parejas, las
/// cláusulas de Aceptar_Clausulas.asp).
/// </param>
public sealed record JugadorPublicoDto(
    string Nombre, string? Federacion, int? Ranking, decimal? Puntos,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Licencia = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Categoria = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? IdInscripcion = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] bool? Firmado = null);

/// <summary>Cuadro de un torneo (eliminatoria, consolación, previa o grupo de liguilla).</summary>
/// <param name="Categoria">Categoría tal como está guardada.</param>
/// <param name="Genero">Género tal como está guardado (M, F o X).</param>
/// <param name="Nivel">Nivel (1–10 categorías, 21 previa, 31 pre-previa, 201/301/401/501 previas de 2ª a 5ª).</param>
/// <param name="Fase">Nombre del cuadro tal como está guardado (<c>Final</c>, <c>Consola</c>, <c>GrupoA</c>, <c>Liguilla</c>…).</param>
/// <param name="Titulo">Título para mostrar (nombre personalizado o el de su nivel y fase).</param>
/// <param name="Observaciones">Observaciones de la categoría (texto tal cual).</param>
/// <param name="Rondas">Rondas de la primera a la final (en grupos, por partido o jornada).</param>
/// <param name="Campeon">Pareja campeona, si ya la hay (solo eliminatorias).</param>
/// <param name="Finalista">Pareja finalista, si ya hay campeón (solo eliminatorias).</param>
public sealed record CuadroDto(
    string Categoria, string Genero, int Nivel, string Fase, string Titulo, string? Observaciones, IReadOnlyList<RondaDto> Rondas,
    ParejaCuadroDto? Campeon, ParejaCuadroDto? Finalista);

/// <summary>Ronda de un cuadro.</summary>
/// <param name="Avance">Número de ronda como se guarda (1 final, 2 semifinales, 3 cuartos…; en grupos, el nº de partido).</param>
/// <param name="Nombre">Nombre de la ronda («Final», «Semifinales», «Cuartos», «Octavos»…; en grupos, «Jornada n» o «Partido n»).</param>
/// <param name="Partidos">Partidos de la ronda, por posición.</param>
public sealed record RondaDto(int Avance, string Nombre, IReadOnlyList<PartidoDto> Partidos);

/// <summary>Partido de un cuadro, con su horario (si es visible) y su resultado.</summary>
/// <param name="IdPartido">Identificador del partido.</param>
/// <param name="Posicion">Posición del partido en su ronda (desde 1).</param>
/// <param name="Pareja1">Pareja de arriba (<c>null</c> si aún no se conoce).</param>
/// <param name="Pareja2">Pareja de abajo (<c>null</c> si aún no se conoce).</param>
/// <param name="Ganador">1 o 2 si ya hay ganador; <c>null</c> si no.</param>
/// <param name="Resultado">Resultado tal como está guardado («6/4 6/3», «W.O.»…).</param>
/// <param name="Horario">Día y hora (hora de Madrid, con su desfase).</param>
/// <param name="Lugar">Lugar.</param>
/// <param name="Pista">Pista.</param>
/// <param name="StreamingUrl">Dirección de la retransmisión (hoy la BD solo guarda si se retransmite: siempre <c>null</c>).</param>
/// <param name="Streaming">Se retransmite.</param>
/// <param name="Incidencia">Incidencia del partido (lesión, abandono…).</param>
/// <param name="Enfrentamiento">
/// En los torneos por equipos, los partidos de la eliminatoria (antes EquiposEnfrentamientos.asp): qué pareja jugó por
/// cada equipo y su resultado. <c>null</c> en parejas o si aún no hay ningún partido de la eliminatoria.
/// </param>
public sealed record PartidoDto(
    int? IdPartido, int Posicion, ParejaCuadroDto? Pareja1, ParejaCuadroDto? Pareja2, int? Ganador, string? Resultado,
    DateTimeOffset? Horario, string? Lugar, string? Pista, string? StreamingUrl, bool Streaming, string? Incidencia,
    IReadOnlyList<PartidoEliminatoriaDto>? Enfrentamiento = null);

/// <summary>Partido de una eliminatoria por equipos.</summary>
/// <param name="Numero">Número del partido dentro de la eliminatoria (1, 2, 3…).</param>
/// <param name="Jugadores1">Pareja que jugó por el equipo de arriba (nombre de cada jugador; vacía si aún no se sabe).</param>
/// <param name="Jugadores2">Pareja que jugó por el equipo de abajo.</param>
/// <param name="Ganador">1 o 2 si ya hay ganador; <c>null</c> si no.</param>
/// <param name="Resultado">Juegos de cada set del equipo de arriba y del de abajo, «7/6-6/2» (<c>null</c> sin sets).</param>
/// <param name="Incidencia">Observación del partido («Abandono», «W.O.»…).</param>
/// <param name="Incidencia1">Observación puesta al equipo de arriba.</param>
/// <param name="Incidencia2">Observación puesta al equipo de abajo.</param>
public sealed record PartidoEliminatoriaDto(
    int Numero, IReadOnlyList<string> Jugadores1, IReadOnlyList<string> Jugadores2, int? Ganador, string? Resultado, string? Incidencia,
    string? Incidencia1 = null, string? Incidencia2 = null);

/// <summary>Pareja (o equipo) en un cuadro.</summary>
/// <param name="IdPareja">Número de la pareja en el cuadro (<c>null</c> en un bye o una plaza de previa).</param>
/// <param name="Jugadores">Nombres de los jugadores (o del equipo; «BYE» o «PREVIA A» si la plaza está libre).</param>
/// <param name="CabezaDeSerie">Cabeza de serie.</param>
public sealed record ParejaCuadroDto(int? IdPareja, IReadOnlyList<string> Jugadores, int? CabezaDeSerie);
