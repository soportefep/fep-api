using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de <c>/API/Produccion/Documentos</c> (documentos de una federación) con la MISMA respuesta que la API
/// antigua (docs/web-antigua/contenidos.md, sección 4): URL sin «www» ni codificar, <c>Calendario</c> sin recortar, de
/// cualquier federación. Diferencias deliberadas: federación que no es un número → 400 (hoy, 500 o inyección SQL); JSON
/// siempre válido; desempate estable en el orden.
/// </summary>
public sealed class ContenidosLegacy(IContenidosRepository repositorio)
{
    public const string Correcto = "100";
    public const string Fallo = "001";
    public const string FaltaFederacion = "002";

    private const string UrlDocumentos = "https://padelfederacion.es/Paginas/Docs/";

    public static DocumentosFederacionLegacy Error(string estado) => new(estado, []);

    public async Task<Resultado<DocumentosFederacionLegacy>> DocumentosAsync(string federacion, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(federacion, out var id))
        {
            return Resultado<DocumentosFederacionLegacy>.Invalido("federacion", "federacion debe ser un número.");
        }

        var filas = await repositorio.DocumentosFederacionAsync(id, ct).ConfigureAwait(false);
        return Resultado<DocumentosFederacionLegacy>.Ok(new(Correcto, [.. filas.Select(d => new DocumentoFederacionLegacy(
            LimpiarAsp.Rtrim(d.Descripcion), d.Calendario ?? string.Empty, UrlDocumentos + d.Archivo))]));
    }
}
