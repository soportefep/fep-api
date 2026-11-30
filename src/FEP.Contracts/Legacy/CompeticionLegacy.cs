using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy de competición: MISMA forma que la API antigua (ver docs/api-antigua/competicion.md).

/// <summary><c>/API/Produccion/Calendario</c>.</summary>
public sealed record CalendarioLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("data")] IReadOnlyList<PruebaCalendarioLegacy> Data);

/// <summary>Prueba del calendario (todo texto; la clave <c>categoría</c> lleva tilde, como hoy).</summary>
public sealed record PruebaCalendarioLegacy(
    [property: JsonPropertyName("fechaini")] string FechaIni,
    [property: JsonPropertyName("fechafin")] string FechaFin,
    [property: JsonPropertyName("campeonato")] string Campeonato,
    [property: JsonPropertyName("sede")] string Sede,
    [property: JsonPropertyName("categoría")] string Categoria);

/// <summary><c>/API/Produccion/Listado_Torneos</c> (el 002 significa «sin resultados»).</summary>
public sealed record ListadoTorneosLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Torneos")] IReadOnlyList<TorneoListadoLegacy> Torneos);

/// <summary>Torneo en <c>Listado_Torneos</c>.</summary>
public sealed record TorneoListadoLegacy(
    [property: JsonPropertyName("idprueba")] int IdPrueba,
    [property: JsonPropertyName("torneo")] string Torneo,
    [property: JsonPropertyName("fechainicio")] string FechaInicio,
    [property: JsonPropertyName("fechafin")] string FechaFin,
    [property: JsonPropertyName("fechainscripcion")] string FechaInscripcion,
    [property: JsonPropertyName("club")] string Club,
    [property: JsonPropertyName("ciudad")] string Ciudad,
    [property: JsonPropertyName("modalidad")] string Modalidad,
    [property: JsonPropertyName("tipotorneo")] string TipoTorneo);

/// <summary><c>/API/Produccion/Categorias_Torneo</c>.</summary>
public sealed record CategoriasTorneoLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("data")] IReadOnlyList<CategoriaTorneoLegacy> Data);

/// <summary>Categoría en <c>Categorias_Torneo</c>.</summary>
public sealed record CategoriaTorneoLegacy(
    [property: JsonPropertyName("categoria")] string Categoria,
    [property: JsonPropertyName("Descripcion")] string Descripcion);

/// <summary><c>/API/Produccion/TorneosFinalizadosJugador</c>.</summary>
public sealed record TorneosFinalizadosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Torneos")] IReadOnlyList<TorneoFinalizadoLegacy> Torneos);

/// <summary>Torneo en <c>TorneosFinalizadosJugador</c>.</summary>
public sealed record TorneoFinalizadoLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Club")] string Club,
    [property: JsonPropertyName("FechaIni")] string FechaIni,
    [property: JsonPropertyName("FechaFin")] string FechaFin);

/// <summary><c>/API/Produccion/Cat_Visibles</c> con el estado 100 (sin <c>data</c>: un array por género).</summary>
public sealed record CatVisiblesLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("Cuadros_Masculinos")] IReadOnlyList<CuadroVisibleLegacy> Masculinos,
    [property: JsonPropertyName("Cuadros_Femeninos")] IReadOnlyList<CuadroVisibleLegacy> Femeninos,
    [property: JsonPropertyName("Cuadros_Mixtos")] IReadOnlyList<CuadroVisibleLegacy> Mixtos);

/// <summary><c>/API/Produccion/Cat_Visibles</c> con un error: <c>{"resultado":"…", "data": []}</c>.</summary>
public sealed record CatVisiblesErrorLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("data")] IReadOnlyList<object> Data);

/// <summary>Cuadro visible en <c>Cat_Visibles</c>.</summary>
public sealed record CuadroVisibleLegacy(
    [property: JsonPropertyName("Nivel")] int? Nivel,
    [property: JsonPropertyName("Genero")] string Genero,
    [property: JsonPropertyName("Categoria")] string Categoria,
    [property: JsonPropertyName("Fase")] string Fase,
    [property: JsonPropertyName("Descripcion")] string Descripcion);

/// <summary><c>/API/Produccion/CampeonatosJugador</c> (TorneosJugador.asp).</summary>
public sealed record CampeonatosJugadorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Torneos")] IReadOnlyList<CampeonatoJugadorLegacy> Torneos);

/// <summary>
/// Torneo en <c>CampeonatosJugador</c>. <c>codigoInscripcion</c> es texto en «inscrito» y «compitiendo» y <c>null</c> en
/// «abierto» y «en_juego», como hoy.
/// </summary>
public sealed record CampeonatoJugadorLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Club")] string Club,
    [property: JsonPropertyName("FechaIni")] string FechaIni,
    [property: JsonPropertyName("FechaFin")] string FechaFin,
    [property: JsonPropertyName("FechaFinInscripcion")] string FechaFinInscripcion,
    [property: JsonPropertyName("codigoInscripcion")] string? CodigoInscripcion,
    [property: JsonPropertyName("Estado")] string Estado);

/// <summary><c>/API/Produccion/Datos_Torneo</c>: <c>Torneo</c> es un array con la ficha (estado 100) o vacío (error).</summary>
public sealed record RespuestaDatosTorneoLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Torneo")] IReadOnlyList<FichaTorneoLegacy> Torneo);

/// <summary>
/// Ficha de un torneo en <c>Datos_Torneo</c>, con los campos en el MISMO orden que la API antigua. <c>FechaFinJugadores</c>
/// solo sale en torneos por equipos e <c>InfoAdicional</c> solo si hay texto y las credenciales no son de la federación 14.
/// <c>CategoriasCuadro</c> es <c>null</c> si el torneo no tiene cuadros.
/// </summary>
public sealed record FichaTorneoLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("federacion")] int Federacion,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Club")] string Club,
    [property: JsonPropertyName("IdClub")] string IdClub,
    [property: JsonPropertyName("direccionClub")] string DireccionClub,
    [property: JsonPropertyName("Provincia")] string Provincia,
    [property: JsonPropertyName("webClub")] string WebClub,
    [property: JsonPropertyName("FechaIni")] string FechaIni,
    [property: JsonPropertyName("FechaFin")] string FechaFin,
    [property: JsonPropertyName("FechaFinInscripcion")] string FechaFinInscripcion,
    [property: JsonPropertyName("FechaFinJugadores"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FechaFinJugadores,
    [property: JsonPropertyName("Lugar")] string Lugar,
    [property: JsonPropertyName("Latitud")] string Latitud,
    [property: JsonPropertyName("Longitud")] string Longitud,
    [property: JsonPropertyName("TipoTorneo")] string TipoTorneo,
    [property: JsonPropertyName("Modalidad")] string Modalidad,
    [property: JsonPropertyName("Cartel")] string Cartel,
    [property: JsonPropertyName("PagoTPV")] string PagoTpv,
    [property: JsonPropertyName("SolicitaWC")] string SolicitaWc,
    [property: JsonPropertyName("SolicitaCoach")] int SolicitaCoach,
    [property: JsonPropertyName("InfoAdicional"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InfoAdicional,
    [property: JsonPropertyName("TextoInfoFormulario")] string TextoInfoFormulario,
    [property: JsonPropertyName("TextoInfoObservaciones")] string TextoInfoObservaciones,
    [property: JsonPropertyName("TextoInfoImagen")] string TextoInfoImagen,
    [property: JsonPropertyName("TextoInfoSeguridad")] string TextoInfoSeguridad,
    [property: JsonPropertyName("CategoriasCuadro")] IReadOnlyList<CuadroDatosTorneoLegacy>? CategoriasCuadro,
    [property: JsonPropertyName("CategoriasInscripcion")] IReadOnlyList<CategoriaInscripcionLegacy> CategoriasInscripcion,
    [property: JsonPropertyName("Juez")] IReadOnlyList<JuezLegacy> Juez,
    [property: JsonPropertyName("DocumentosInteres")] IReadOnlyList<DocumentoLegacy> DocumentosInteres);

/// <summary>Cuadro visible en <c>Datos_Torneo</c>.</summary>
public sealed record CuadroDatosTorneoLegacy(
    [property: JsonPropertyName("catinscripcion")] string CatInscripcion,
    [property: JsonPropertyName("genero")] string Genero,
    [property: JsonPropertyName("cat")] string Cat,
    [property: JsonPropertyName("nivel")] int? Nivel,
    [property: JsonPropertyName("cuadro")] string Cuadro,
    [property: JsonPropertyName("descripcioncuadro")] string DescripcionCuadro,
    [property: JsonPropertyName("numparejas")] int NumParejas,
    [property: JsonPropertyName("tamano_cuadro")] int? TamanoCuadro);

/// <summary>
/// Categoría de inscripción en <c>Datos_Torneo</c>. <c>EdadMaxima</c>/<c>EdadMinima</c> son los años de nacimiento
/// mínimo y máximo (nombres cruzados, como hoy); <c>SinLicencia</c> es lo contrario de <c>Renovado</c>.
/// </summary>
public sealed record CategoriaInscripcionLegacy(
    [property: JsonPropertyName("idcategoria")] string IdCategoria,
    [property: JsonPropertyName("genero")] string Genero,
    [property: JsonPropertyName("descripcioninscripcion")] string DescripcionInscripcion,
    [property: JsonPropertyName("cuota")] double? Cuota,
    [property: JsonPropertyName("SinLicencia")] bool SinLicencia,
    [property: JsonPropertyName("EdadMaxima")] int? EdadMaxima,
    [property: JsonPropertyName("EdadMinima")] int? EdadMinima,
    [property: JsonPropertyName("RankingMinimo")] int? RankingMinimo,
    [property: JsonPropertyName("RankingMaximo")] int? RankingMaximo,
    [property: JsonPropertyName("SunpadMinimo")] decimal? SunpadMinimo,
    [property: JsonPropertyName("SunpadMaximo")] decimal? SunpadMaximo,
    [property: JsonPropertyName("ResidenciaAutonomia")] string ResidenciaAutonomia,
    [property: JsonPropertyName("ClubAutonomia")] string ClubAutonomia,
    [property: JsonPropertyName("ResidenciaProvincia")] string ResidenciaProvincia,
    [property: JsonPropertyName("ClubProvincia")] string ClubProvincia,
    [property: JsonPropertyName("Comunitarios")] bool Comunitarios,
    [property: JsonPropertyName("Extranjeros")] bool Extranjeros,
    [property: JsonPropertyName("Residentes")] bool Residentes,
    [property: JsonPropertyName("puedeInscribirse")] bool PuedeInscribirse);

/// <summary>Juez en <c>Datos_Torneo</c> (incluye el móvil, como hoy: decisión pendiente).</summary>
public sealed record JuezLegacy(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("telefono")] string Telefono,
    [property: JsonPropertyName("tipo")] string Tipo);

/// <summary>Documento en <c>Datos_Torneo</c>.</summary>
public sealed record DocumentoLegacy(
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("enlace")] string Enlace);

/// <summary><c>/API/Produccion/Inscritos</c>.</summary>
public sealed record RespuestaInscritosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Inscritos")] IReadOnlyList<InscritoLegacy> Inscritos);

/// <summary>
/// Pareja inscrita en <c>Inscritos</c>. Ranking (Sunpad / 100, dos decimales), id de Sunpad y puntos son números o
/// <c>null</c>; el id de Sunpad sale como texto si no es numérico (hoy, JSON roto).
/// </summary>
public sealed record InscritoLegacy(
    [property: JsonPropertyName("Numero")] int Numero,
    [property: JsonPropertyName("Fecha")] string Fecha,
    [property: JsonPropertyName("Jug1")] string Jug1,
    [property: JsonPropertyName("Jug1_Ranking")] decimal? Jug1Ranking,
    [property: JsonPropertyName("Jug1_IdSunpad")] object? Jug1IdSunpad,
    [property: JsonPropertyName("Jug1_Fed")] string Jug1Fed,
    [property: JsonPropertyName("Jug2")] string Jug2,
    [property: JsonPropertyName("Jug2_Ranking")] decimal? Jug2Ranking,
    [property: JsonPropertyName("Jug2_IdSunpad")] object? Jug2IdSunpad,
    [property: JsonPropertyName("Jug2_Fed")] string Jug2Fed,
    [property: JsonPropertyName("Puntos")] double? Puntos);

/// <summary><c>/API/Produccion/Listado_Insc</c> (Listado_Inscritos.asp).</summary>
public sealed record ListadoInscritosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Listado")] IReadOnlyList<InscritoListadoLegacy> Listado);

/// <summary>
/// Inscrito en <c>Listado_Insc</c> CON DATOS PERSONALES (DNI, teléfono, email y fecha de nacimiento de los dos
/// jugadores), como hoy: decisión pendiente. <c>orden</c>, <c>cuadro</c> y <c>wc</c> solo salen para la federación 1004.
/// </summary>
public sealed record InscritoListadoLegacy(
    [property: JsonPropertyName("IdInsc")] int IdInsc,
    [property: JsonPropertyName("Fecha")] string Fecha,
    [property: JsonPropertyName("Jug1_Lic")] string Jug1Lic,
    [property: JsonPropertyName("Jug1")] string Jug1,
    [property: JsonPropertyName("Jug1_Pt")] double Jug1Pt,
    [property: JsonPropertyName("Jug1_dni")] string Jug1Dni,
    [property: JsonPropertyName("Jug1_telefono")] string Jug1Telefono,
    [property: JsonPropertyName("Jug1_email")] string Jug1Email,
    [property: JsonPropertyName("Jug1_FechaNac")] string Jug1FechaNac,
    [property: JsonPropertyName("Jug1_Fed")] string Jug1Fed,
    [property: JsonPropertyName("Jug2_Lic")] string Jug2Lic,
    [property: JsonPropertyName("Jug2")] string Jug2,
    [property: JsonPropertyName("Jug2_Pt")] double Jug2Pt,
    [property: JsonPropertyName("Jug2_dni")] string Jug2Dni,
    [property: JsonPropertyName("Jug2_telefono")] string Jug2Telefono,
    [property: JsonPropertyName("Jug2_email")] string Jug2Email,
    [property: JsonPropertyName("Jug2_Fechanac")] string Jug2FechaNac,
    [property: JsonPropertyName("Jug2_Fed")] string Jug2Fed,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("Categoria")] string Categoria,
    [property: JsonPropertyName("Genero")] string Genero,
    [property: JsonPropertyName("CodigoInsc")] string CodigoInsc,
    [property: JsonPropertyName("orden"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Orden,
    [property: JsonPropertyName("cuadro"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Cuadro,
    [property: JsonPropertyName("wc"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Wc);

/// <summary><c>/API/Produccion/Listado_Eliminados</c> (estados en texto).</summary>
public sealed record EliminadosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Eliminados")] IReadOnlyList<EliminadoLegacy> Eliminados);

/// <summary>Inscripción borrada en <c>Listado_Eliminados</c> (con el id de la operación de pago, como hoy).</summary>
public sealed record EliminadoLegacy(
    [property: JsonPropertyName("Numero")] int Numero,
    [property: JsonPropertyName("aleatorio")] string Aleatorio,
    [property: JsonPropertyName("FechaInscr")] string FechaInscr,
    [property: JsonPropertyName("FechaEliminacion")] string FechaEliminacion,
    [property: JsonPropertyName("Jug1")] string Jug1,
    [property: JsonPropertyName("Jug2")] string Jug2,
    [property: JsonPropertyName("IdTPV")] string IdTpv,
    [property: JsonPropertyName("Pagado")] string Pagado);

/// <summary><c>/API/Produccion/Coach_Autorizados</c> (estados en texto).</summary>
public sealed record CoachAutorizadosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Coach")] IReadOnlyList<CoachLegacy> Coach);

/// <summary>Técnico acreditado en <c>Coach_Autorizados</c>.</summary>
public sealed record CoachLegacy(
    [property: JsonPropertyName("numlicencia")] int NumLicencia,
    [property: JsonPropertyName("coach")] string Coach);

/// <summary>
/// <c>/API/Produccion/Cuadro</c> y <c>/API/Produccion/Enfrentamientos</c> con el estado 100 (con un error:
/// <c>{"result":"0NN","data":[]}</c>, ver <see cref="CuadroErrorLegacy"/>). Los tipos de línea, horario y resultado son
/// los de cada operación (Enfrentamientos añade ids).
/// </summary>
public sealed record CuadroLegacy<TLinea, THorario, TResultado>(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Titulo_Cuadro")] string TituloCuadro,
    [property: JsonPropertyName("Observaciones_Cuadro")] string ObservacionesCuadro,
    [property: JsonPropertyName("NumAvanceMax")] int NumAvanceMax,
    [property: JsonPropertyName("cuadro")] IReadOnlyList<TLinea> Cuadro,
    [property: JsonPropertyName("Cabezas_Serie")] IReadOnlyList<CabezaSerieLegacy> CabezasSerie,
    [property: JsonPropertyName("Clasificacion")] IReadOnlyList<ClasificacionLegacy> Clasificacion,
    [property: JsonPropertyName("Horarios")] IReadOnlyList<THorario> Horarios,
    [property: JsonPropertyName("Resultados")] IReadOnlyList<TResultado> Resultados);

/// <summary>Error de <c>Cuadro</c> / <c>Enfrentamientos</c>.</summary>
public sealed record CuadroErrorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("data")] IReadOnlyList<object> Data);

/// <summary>Línea de <c>Cuadro</c>.</summary>
public sealed record LineaCuadroLegacy(
    [property: JsonPropertyName("Fase")] string Fase,
    [property: JsonPropertyName("NumAvance")] int? NumAvance,
    [property: JsonPropertyName("Avance")] string Avance,
    [property: JsonPropertyName("Linea")] int? Linea,
    [property: JsonPropertyName("CS")] string CS,
    [property: JsonPropertyName("Previa")] string Previa,
    [property: JsonPropertyName("Pareja")] string Pareja);

/// <summary>Línea de <c>Enfrentamientos</c>: añade la pareja y el <c>IdFicha</c> de sus jugadores (pese al nombre, no la licencia).</summary>
public sealed record LineaEnfrentamientoLegacy(
    [property: JsonPropertyName("Fase")] string Fase,
    [property: JsonPropertyName("NumAvance")] int? NumAvance,
    [property: JsonPropertyName("Avance")] string Avance,
    [property: JsonPropertyName("Linea")] int? Linea,
    [property: JsonPropertyName("CS")] string CS,
    [property: JsonPropertyName("Previa")] string Previa,
    [property: JsonPropertyName("IdPareja")] int IdPareja,
    [property: JsonPropertyName("Jug1_Lic")] int? Jug1Lic,
    [property: JsonPropertyName("Jug2_Lic")] int? Jug2Lic,
    [property: JsonPropertyName("Pareja")] string Pareja);

/// <summary>Cabeza de serie. <c>Num_CS</c> es un número, o texto si no lo es (hoy, JSON roto).</summary>
public sealed record CabezaSerieLegacy(
    [property: JsonPropertyName("Num_CS")] object? NumCs,
    [property: JsonPropertyName("Pareja")] string Pareja,
    [property: JsonPropertyName("Puntos")] double? Puntos);

/// <summary>Fila de la clasificación de una liguilla.</summary>
public sealed record ClasificacionLegacy(
    [property: JsonPropertyName("Posicion")] int? Posicion,
    [property: JsonPropertyName("Pareja")] string Pareja,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("Partidos_ganados")] double? PartidosGanados,
    [property: JsonPropertyName("Partidos_perdidos")] double? PartidosPerdidos,
    [property: JsonPropertyName("Sets_ganados")] double? SetsGanados,
    [property: JsonPropertyName("Sets_perdidos")] double? SetsPerdidos,
    [property: JsonPropertyName("Dif_sets")] double? DifSets,
    [property: JsonPropertyName("Juegos_ganados")] double? JuegosGanados,
    [property: JsonPropertyName("Juegos_perdidos")] double? JuegosPerdidos,
    [property: JsonPropertyName("Dif_juegos")] double? DifJuegos);

/// <summary>Horario de un partido en <c>Cuadro</c>.</summary>
public sealed record HorarioCuadroLegacy(
    [property: JsonPropertyName("fase")] string Fase,
    [property: JsonPropertyName("NumAvance")] int? NumAvance,
    [property: JsonPropertyName("avance")] string Avance,
    [property: JsonPropertyName("posicion")] int? Posicion,
    [property: JsonPropertyName("lugar")] string Lugar,
    [property: JsonPropertyName("horario")] string Horario,
    [property: JsonPropertyName("streaming")] bool Streaming);

/// <summary>Horario de un partido en <c>Enfrentamientos</c> (con <c>IdPartido</c>).</summary>
public sealed record HorarioEnfrentamientoLegacy(
    [property: JsonPropertyName("fase")] string Fase,
    [property: JsonPropertyName("IdPartido")] int IdPartido,
    [property: JsonPropertyName("NumAvance")] int? NumAvance,
    [property: JsonPropertyName("avance")] string Avance,
    [property: JsonPropertyName("posicion")] int? Posicion,
    [property: JsonPropertyName("lugar")] string Lugar,
    [property: JsonPropertyName("horario")] string Horario,
    [property: JsonPropertyName("streaming")] bool Streaming);

/// <summary>Resultado de un partido en <c>Cuadro</c>.</summary>
public sealed record ResultadoCuadroLegacy(
    [property: JsonPropertyName("fase")] string Fase,
    [property: JsonPropertyName("NumAvance")] int? NumAvance,
    [property: JsonPropertyName("avance")] string Avance,
    [property: JsonPropertyName("posicion")] int? Posicion,
    [property: JsonPropertyName("gana")] int Gana,
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("incidencia")] string Incidencia);

/// <summary>Resultado de un partido en <c>Enfrentamientos</c> (con <c>IdPartido</c>).</summary>
public sealed record ResultadoEnfrentamientoLegacy(
    [property: JsonPropertyName("fase")] string Fase,
    [property: JsonPropertyName("IdPartido")] int IdPartido,
    [property: JsonPropertyName("NumAvance")] int? NumAvance,
    [property: JsonPropertyName("avance")] string Avance,
    [property: JsonPropertyName("posicion")] int? Posicion,
    [property: JsonPropertyName("gana")] int Gana,
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("incidencia")] string Incidencia);

/// <summary><c>/API/Produccion/ProximosPartidos</c> (pese al nombre, los partidos de los últimos 48 meses y los futuros).</summary>
public sealed record RespuestaProximosPartidosLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Partidos")] IReadOnlyList<PartidoLegacy> Partidos);

/// <summary>Partido de un jugador en <c>ProximosPartidos</c>.</summary>
public sealed record PartidoLegacy(
    [property: JsonPropertyName("idCompeticion")] int IdCompeticion,
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("RondaActual")] string RondaActual,
    [property: JsonPropertyName("Fecha")] string Fecha,
    [property: JsonPropertyName("Hora")] string Hora,
    [property: JsonPropertyName("Lugar")] string Lugar,
    [property: JsonPropertyName("Pista")] string Pista,
    [property: JsonPropertyName("Oponente")] string Oponente);
