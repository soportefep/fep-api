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
