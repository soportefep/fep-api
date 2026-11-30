using FEP.Application.Integraciones;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Base de la fachada TEMPORAL de la API antigua (<c>/API/Produccion/&lt;Operacion&gt;</c>): mismas rutas, mismos
/// parámetros (query o formulario, GET o POST) y misma forma de respuesta, para no romper a los integradores mientras
/// migran a <c>/api/partners/v1</c>. Cada operación documenta su comportamiento original en <c>docs/api-antigua/</c>.
/// </summary>
/// <remarks>
/// La API antigua no respondía 401: comprobaba <c>Org_id</c>/<c>Secret_Key</c> en cada operación y devolvía su estado
/// <c>001</c>. Por eso esta superficie no usa <c>[Authorize]</c>: cada acción llama a <see cref="FederacionAsync"/> y, si
/// devuelve <c>null</c>, responde el 001 con la forma de su operación. Cada uso queda registrado con la federación.
/// No se reproducen las operaciones inseguras (<c>ResultadoTPV</c>, <c>Ligas_ControlAcceso</c>) ni se añaden nuevas.
/// </remarks>
[ApiController]
[AllowAnonymous]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class LegacyControllerBase : ControllerBase
{
    /// <summary>
    /// Federación de las credenciales <c>Org_id</c>/<c>Secret_Key</c> de la petición (query o formulario, como
    /// <c>request()</c> en ASP), o <c>null</c> si faltan o no son válidas. Registra el uso.
    /// </summary>
    protected async Task<int?> FederacionAsync(ICredencialesLegacy credenciales, ILogger registro, string operacion, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(credenciales);
        ArgumentNullException.ThrowIfNull(registro);

        var federacion = await credenciales.ValidarAsync(await ParametroAsync("Org_id", ct), await ParametroAsync("Secret_Key", ct), ct);

        if (federacion is { } id)
        {
            registro.LogInformation("API antigua: {Operacion} usada por la federación {IdFederacion}", operacion, id);
        }
        else
        {
            registro.LogWarning("API antigua: {Operacion} con credenciales incorrectas o ausentes", operacion);
        }

        return federacion;
    }

    /// <summary>Valor de un parámetro de la query o, si no está, del formulario (como <c>request("…")</c> en ASP).</summary>
    protected async Task<string?> ParametroAsync(string nombre, CancellationToken ct)
    {
        if (Request.Query.TryGetValue(nombre, out var enQuery))
        {
            return enQuery.ToString();
        }

        if (Request.HasFormContentType)
        {
            var formulario = await Request.ReadFormAsync(ct);
            if (formulario.TryGetValue(nombre, out var enFormulario))
            {
                return enFormulario.ToString();
            }
        }

        return null;
    }
}
