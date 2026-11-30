using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Documentos de una federación en la API antigua (<c>Documentos</c>), con el MISMO orden de comprobación (credenciales,
/// después federación) y los mismos estados. Ver docs/web-antigua/contenidos.md, sección 4.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class ContenidosLegacyController(
    ContenidosLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<ContenidosLegacyController> registro)
    : LegacyControllerBase
{
    /// <summary>Documentos que ha subido una federación (de cualquier federación, como hoy).</summary>
    [AcceptVerbs("GET", "POST", Route = "Documentos")]
    [ProducesResponseType(typeof(DocumentosFederacionLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentosFederacionLegacy>> Documentos(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Documentos", ct) is null)
        {
            return Ok(ContenidosLegacy.Error(ContenidosLegacy.Fallo));
        }

        var federacion = LimpiarAsp.Texto(await ParametroAsync("federacion", ct), VarianteLimpiar.A);
        if (federacion.Length == 0)
        {
            return Ok(ContenidosLegacy.Error(ContenidosLegacy.FaltaFederacion));
        }

        var resultado = await casoDeUso.DocumentosAsync(federacion, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
