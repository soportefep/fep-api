using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

// Respuestas de la fachada Legacy (/API/Produccion/...): MISMA forma que la API antigua en producción, incluidas sus
// rarezas (result frente a resultado, «Paises» con mayúscula, la lista de federaciones llamada «comunidades»).
// Ver docs/api-antigua/territorios.md. No se usan en las superficies nuevas.

/// <summary><c>/API/Produccion/provincias</c>.</summary>
public sealed record ProvinciasLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("provincias")] IReadOnlyList<ProvinciaLegacy> Provincias);

/// <summary>Provincia en la API antigua.</summary>
public sealed record ProvinciaLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("provincia")] string? Provincia,
    [property: JsonPropertyName("comunidad")] int? Comunidad);

/// <summary><c>/API/Produccion/comunidades</c>.</summary>
public sealed record ComunidadesLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("comunidades")] IReadOnlyList<ComunidadLegacy> Comunidades);

/// <summary>Comunidad autónoma en la API antigua.</summary>
public sealed record ComunidadLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("comunidad")] string? Comunidad);

/// <summary><c>/API/Produccion/paises</c> y <c>/API/Produccion/Historico</c> (copia de paises).</summary>
public sealed record PaisesLegacy(
    [property: JsonPropertyName("resultado")] string Resultado,
    [property: JsonPropertyName("paises")] IReadOnlyList<PaisLegacy> Paises);

/// <summary>País en la API antigua (la clave del nombre es «Paises», con mayúscula).</summary>
public sealed record PaisLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("Paises")] string? Paises);

/// <summary><c>/API/Produccion/federaciones</c> (la lista se llama «comunidades» en la API antigua).</summary>
public sealed record FederacionesLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("comunidades")] IReadOnlyList<FederacionLegacy> Comunidades);

/// <summary>Federación en la API antigua.</summary>
public sealed record FederacionLegacy(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("federacion")] string? Federacion,
    [property: JsonPropertyName("abreviatura")] string? Abreviatura,
    [property: JsonPropertyName("comunidad")] int? Comunidad);
