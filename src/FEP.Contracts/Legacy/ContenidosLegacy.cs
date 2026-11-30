using System.Text.Json.Serialization;

namespace FEP.Contracts.Legacy;

/// <summary>
/// <c>/API/Produccion/Documentos</c>: documentos de una federación, con la MISMA forma que la API antigua (ver
/// docs/web-antigua/contenidos.md, sección 4). También los errores («001», «002») con la lista vacía.
/// </summary>
public sealed record DocumentosFederacionLegacy(
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("Documentos")] IReadOnlyList<DocumentoFederacionLegacy> Documentos);

/// <summary>Documento de una federación: <c>url</c> sin «www» y sin codificar, como hoy.</summary>
public sealed record DocumentoFederacionLegacy(
    [property: JsonPropertyName("Nombre")] string Nombre,
    [property: JsonPropertyName("Calendario")] string Calendario,
    [property: JsonPropertyName("url")] string Url);
