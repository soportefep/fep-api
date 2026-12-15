using FEP.Api.Infraestructura.Limites;
using FEP.Application.Federacion;
using FEP.Contracts.Federacion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Federacion;

/// <summary>
/// «Portal de atención al federado/a» (antes Portal-del-Federado): consultas, propuestas o proyectos de los federados,
/// que la FEP recibe por correo. No se guardan en la BD.
/// </summary>
[Route(RutasApi.Publico + "/federacion/portal-federado")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PortalFederadoController(ConsultaFederado casoDeUso) : PublicoControllerBase
{
    /// <summary>Manda la consulta a la FEP, que responde al email que se da.</summary>
    /// <param name="consulta">Nombre, email, teléfono (opcional), asunto, consulta y aceptación de la privacidad.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="202">Enviada.</response>
    /// <response code="400">Faltan datos o no son válidos (<c>errors</c> dice el campo).</response>
    /// <response code="429">Demasiadas peticiones o consultas desde ese email.</response>
    /// <response code="503">No se ha podido mandar el correo.</response>
    [HttpPost("consultas")]
    [EnableRateLimiting(PoliticasLimite.Consultas)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Enviar([FromBody] ConsultaFederadoDto consulta, CancellationToken ct)
    {
        var r = await casoDeUso.EnviarAsync(consulta, ct);
        switch (r.Estado)
        {
            case EstadoConsultaFederado.Enviada:
                return Accepted();
            case EstadoConsultaFederado.DatosIncorrectos:
                ModelState.AddModelError(r.Campo ?? "consulta", r.Mensaje ?? "Datos incorrectos.");
                return ValidationProblem(ModelState);
            case EstadoConsultaFederado.Bloqueado:
                return Problem(detail: r.Mensaje, statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiadas consultas");
            default:
                return Problem(detail: r.Mensaje, statusCode: StatusCodes.Status503ServiceUnavailable, title: "No enviada");
        }
    }
}
