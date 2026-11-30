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
