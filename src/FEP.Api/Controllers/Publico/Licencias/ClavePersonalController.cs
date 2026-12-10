using FEP.Api.Infraestructura.Limites;
using FEP.Application.Licencias;
using FEP.Contracts.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Licencias;

/// <summary>
/// «Solicita tu clave» (antes Licencias_SolicitaClave.asp): manda la clave personal de una licencia al email de su
/// ficha cuando quien la pide da el DNI y la fecha de nacimiento del titular. La clave nunca va en la respuesta.
/// </summary>
[Route(RutasApi.Publico + "/licencias/clave-personal")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ClavePersonalController(SolicitudClave casoDeUso) : PublicoControllerBase
{
    /// <summary>Manda la clave personal de la licencia a su email (y la crea si la ficha aún no tiene).</summary>
    /// <param name="peticion">Licencia, tipo, DNI y fecha de nacimiento del titular.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Enviada: a qué email, oculto en parte.</response>
    /// <response code="400">Faltan datos.</response>
    /// <response code="403">Los datos no coinciden con los de esa licencia.</response>
    /// <response code="409">La licencia no tiene email (<c>motivo</c>: <c>sin-email</c>).</response>
    /// <response code="429">Demasiadas peticiones, intentos fallidos o envíos para esa licencia.</response>
    /// <response code="503">No se ha podido mandar el correo.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ClaveEnviadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ClaveEnviadaDto>> Solicitar([FromBody] SolicitudClaveDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.SolicitarAsync(peticion, ct);
        if (r.Estado == EstadoSolicitudClave.Enviada)
        {
            return Ok(r.Valor);
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoSolicitudClave.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoSolicitudClave.NoCoincide => (StatusCodes.Status403Forbidden, "No coincide"),
            EstadoSolicitudClave.SinEmail => (StatusCodes.Status409Conflict, "Sin email"),
            EstadoSolicitudClave.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status503ServiceUnavailable, "No enviada"),
        };
        var problema = Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
        if (r.Motivo is { } motivo && problema is ObjectResult { Value: ProblemDetails pd })
        {
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }
}
