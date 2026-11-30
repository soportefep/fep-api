using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy de rankings: MISMA forma que la API antigua (ver docs/api-antigua/rankings.md).
// Los números que el ASP escribía sin comillas son números; los que escribía entre comillas, texto.

/// <summary><c>/API/Produccion/RankingFed</c>.</summary>
public sealed record RankingFedLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Rankings")] IReadOnlyList<RankingFedItemLegacy> Rankings);

/// <summary>Ranking en <c>RankingFed</c>.</summary>
public sealed record RankingFedItemLegacy(
    [property: JsonPropertyName("IdRanking")] int IdRanking,
    [property: JsonPropertyName("Modalidad")] string Modalidad,
    [property: JsonPropertyName("Genero")] string Genero,
    [property: JsonPropertyName("Categoria")] string Categoria,
    [property: JsonPropertyName("Descripcion")] string Descripcion);

/// <summary><c>/API/Produccion/CategoriasRanking</c>.</summary>
public sealed record CategoriasRankingLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("CategoriasRanking")] IReadOnlyList<CategoriaRankingLegacy> CategoriasRanking);

/// <summary>Ranking de un jugador en <c>CategoriasRanking</c>.</summary>
public sealed record CategoriaRankingLegacy(
    [property: JsonPropertyName("NumRanking")] int NumRanking,
    [property: JsonPropertyName("IdFederacion")] int IdFederacion,
    [property: JsonPropertyName("Modalidad")] string Modalidad,
    [property: JsonPropertyName("Categoria")] string Categoria,
    [property: JsonPropertyName("NombreRanking")] string NombreRanking);

/// <summary><c>/API/Produccion/RankingFinal</c>.</summary>
public sealed record RankingFinalLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("RankingFinal")] IReadOnlyList<PuestoFinalLegacy> RankingFinal);

/// <summary>Puesto en <c>RankingFinal</c> (incluye el DNI, como hoy: ver la decisión pendiente en el análisis).</summary>
public sealed record PuestoFinalLegacy(
    [property: JsonPropertyName("Posicion")] int? Posicion,
    [property: JsonPropertyName("dni")] string Dni,
    [property: JsonPropertyName("Jugador")] string Jugador,
    [property: JsonPropertyName("TotalTorneos")] int? TotalTorneos,
    [property: JsonPropertyName("TotalPuntos")] double? TotalPuntos,
    [property: JsonPropertyName("TorneosAverage")] int? TorneosAverage,
    [property: JsonPropertyName("PuntosAverage")] double? PuntosAverage);

/// <summary><c>/API/Produccion/RankingTorneo</c>.</summary>
public sealed record RankingTorneoLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("RankingTorneo")] IReadOnlyList<PuntosTorneoLegacy> RankingTorneo);

/// <summary>Jugador en <c>RankingTorneo</c>.</summary>
public sealed record PuntosTorneoLegacy(
    [property: JsonPropertyName("Licencia")] long? Licencia,
    [property: JsonPropertyName("Jugador")] string Jugador,
    [property: JsonPropertyName("Ronda")] string Ronda,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("Extra")] string Extra,
    [property: JsonPropertyName("Obs")] string Obs);

/// <summary><c>/API/Produccion/RankingHistorial</c> (<c>result</c> es un texto: «OK» o el mensaje de error).</summary>
public sealed record RankingHistorialLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("RankingHistorial")] IReadOnlyList<ResultadoHistorialLegacy> RankingHistorial);

/// <summary>Torneo en <c>RankingHistorial</c>; <c>Ranking</c> = «S» si suma.</summary>
public sealed record ResultadoHistorialLegacy(
    [property: JsonPropertyName("Año")] int? Anio,
    [property: JsonPropertyName("Mes")] string Mes,
    [property: JsonPropertyName("Torneo")] string Torneo,
    [property: JsonPropertyName("Avance")] string Avance,
    [property: JsonPropertyName("Extra")] string Extra,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("Obs")] string Obs,
    [property: JsonPropertyName("Ranking")] string Ranking);

/// <summary><c>/API/Produccion/Ranking_FEP</c> con el estado 100 (todo texto, como hoy).</summary>
public sealed record RankingFepLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("id_ranking")] string IdRanking,
    [property: JsonPropertyName("ranking")] string Ranking,
    [property: JsonPropertyName("fecha_rankeo")] string FechaRankeo,
    [property: JsonPropertyName("deportistas")] IReadOnlyList<DeportistaFepLegacy> Deportistas);

/// <summary>Deportista en <c>Ranking_FEP</c>.</summary>
public sealed record DeportistaFepLegacy(
    [property: JsonPropertyName("num_licencia")] string NumLicencia,
    [property: JsonPropertyName("nombre")] string Nombre,
    [property: JsonPropertyName("apellido1")] string Apellido1,
    [property: JsonPropertyName("apellido2")] string Apellido2,
    [property: JsonPropertyName("Posicion")] string Posicion,
    [property: JsonPropertyName("Total_Torneos")] string TotalTorneos,
    [property: JsonPropertyName("Total_Puntos")] string TotalPuntos,
    [property: JsonPropertyName("Average_Torneos")] string AverageTorneos,
    [property: JsonPropertyName("Average_Puntos")] string AveragePuntos);

/// <summary><c>/API/Produccion/Ranking_FEP</c> con un error: <c>{"resultado":"…", "data": []}</c>.</summary>
public sealed record RankingFepErrorLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("data")] IReadOnlyList<object> Data);

/// <summary><c>/API/Produccion/FCP_Rnk_FEP</c> sin datos o con error: <c>{"result":"…", "RnkUnico": []}</c>.</summary>
public sealed record RankingUnicoErrorLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("RnkUnico")] IReadOnlyList<object> RnkUnico);

/// <summary>
/// Jugador de <c>FCP_Rnk_FEP</c>. La respuesta correcta es un ARRAY de estos (no un objeto). <c>NumlicenciaCAT</c> es
/// un número, o un texto si el número territorial guardado no es numérico (hoy, JSON roto).
/// </summary>
public sealed record PuestoUnicoLegacy(
    [property: JsonPropertyName("Posicion")] int? Posicion,
    [property: JsonPropertyName("NumlicenciaFEP")] int NumlicenciaFep,
    [property: JsonPropertyName("NumlicenciaCAT")] object NumlicenciaCat,
    [property: JsonPropertyName("Jugador")] string Jugador,
    [property: JsonPropertyName("TorneosJugados")] int? TorneosJugados,
    [property: JsonPropertyName("PuntosTotales")] double? PuntosTotales,
    [property: JsonPropertyName("TorneosAverage")] int? TorneosAverage,
    [property: JsonPropertyName("PuntosFEP")] double? PuntosFep,
    [property: JsonPropertyName("Torneos")] IReadOnlyList<TorneoUnicoLegacy> Torneos);

/// <summary>Torneo que suma en <c>FCP_Rnk_FEP</c>.</summary>
public sealed record TorneoUnicoLegacy(
    [property: JsonPropertyName("Torneo")] string Torneo,
    [property: JsonPropertyName("FechaFin")] string FechaFin,
    [property: JsonPropertyName("Puntos")] double? Puntos,
    [property: JsonPropertyName("Obs")] string Obs);
