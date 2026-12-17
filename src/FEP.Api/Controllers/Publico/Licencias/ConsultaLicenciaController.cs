using FEP.Api.Infraestructura.Limites;
using FEP.Application.Licencias;
using FEP.Contracts.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Licencias;

/// <summary>
/// «Consultar tu licencia» con el número de licencia y la clave personal (antes Licencias_TuLicencia.asp y
/// Licencias_TuLicenciaOk.asp). La clave va en el cuerpo de cada petición y nunca se devuelve. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/licencias/consulta")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConsultaLicenciaController(ConsultaLicencia casoDeUso) : PublicoControllerBase
{
    /// <summary>La ficha de la persona: datos, licencias, carné, sanciones y torneos.</summary>
    /// <param name="peticion">Licencia (de jugador, técnico, juez-árbitro o silla) y clave personal.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Faltan la licencia o la clave.</response>
    /// <response code="401">La licencia o la clave no son correctas.</response>
    /// <response code="429">Demasiadas peticiones o demasiadas claves equivocadas.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(FichaLicenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<FichaLicenciaDto>> Consultar([FromBody] AccesoLicenciaDto peticion, CancellationToken ct) =>
        Responder(await casoDeUso.ConsultarAsync(peticion, ct));

    /// <summary>Cambia la clave personal, el envío de comunicaciones o el club de competición nacional. Devuelve la ficha como queda.</summary>
    /// <param name="peticion">Licencia, clave actual y lo que se cambia; lo que va a <c>null</c> no se toca.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="401">La licencia o la clave no son correctas.</response>
    /// <response code="409">El club de competición nacional no se puede cambiar.</response>
    /// <response code="429">Demasiadas peticiones o demasiadas claves equivocadas.</response>
    [HttpPost("cambios")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(FichaLicenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<FichaLicenciaDto>> Cambiar([FromBody] CambiarFichaLicenciaDto peticion, CancellationToken ct) =>
        Responder(await casoDeUso.CambiarAsync(peticion, ct));

    private ActionResult<FichaLicenciaDto> Responder(RespuestaConsultaLicencia r) => r.Estado switch
    {
        EstadoConsultaLicencia.Hecha => Ok(r.Valor),
        EstadoConsultaLicencia.ClaveIncorrecta => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status401Unauthorized, title: "Acceso incorrecto"),
        EstadoConsultaLicencia.NoSePuede => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "No se puede cambiar"),
        EstadoConsultaLicencia.Bloqueada => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status429TooManyRequests, title: "Demasiados intentos"),
        _ => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
    };
}
