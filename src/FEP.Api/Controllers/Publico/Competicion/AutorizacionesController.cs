using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Firma de las autorizaciones de la inscripción (protección de datos y cesión de imágenes), que hacen falta para el
/// certificado de participación. Antes Camp_Equipos_Firmar_Acceso.asp (equipos) y Camp_Parejas_AccesoClausulas.asp +
/// Aceptar_Clausulas.asp (parejas). Se firma con la clave personal de la licencia, por POST, hasta 24 horas antes del
/// inicio del torneo. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/autorizaciones")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AutorizacionesController(AutorizacionesInscripcion casoDeUso) : PublicoControllerBase
{
    /// <summary>Un jugador de un equipo inscrito: torneo, equipo, si ha firmado y si aún se puede firmar.</summary>
    /// <param name="id">Jugador inscrito (<c>IdTJ</c>, el <c>?Id=</c> de Camp_Equipos_Firmar_Acceso.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe ese jugador inscrito.</response>
    [HttpGet("equipos/{id:int}")]
    [ProducesResponseType(typeof(AutorizacionesInscripcionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AutorizacionesInscripcionDto>> Equipo(int id, CancellationToken ct) =>
        await casoDeUso.EquipoAsync(id, ct) is { } dto ? Ok(dto) : Problem(detail: "No hay ningún jugador inscrito con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>Una pareja inscrita: torneo, sus dos jugadores, si han firmado y si aún se puede firmar.</summary>
    /// <param name="id">Pareja inscrita (<c>IdInsc</c>, el <c>?idinscripcion=</c> de Camp_Parejas_AccesoClausulas.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe esa pareja inscrita.</response>
    [HttpGet("parejas/{id:int}")]
    [ProducesResponseType(typeof(AutorizacionesInscripcionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AutorizacionesInscripcionDto>> Pareja(int id, CancellationToken ct) =>
        await casoDeUso.ParejaAsync(id, ct) is { } dto ? Ok(dto) : Problem(detail: "No hay ninguna pareja inscrita con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Firma las autorizaciones de un jugador de un equipo con la clave personal de su licencia. En los torneos de
    /// menores, con el nombre y el DNI del padre, la madre o el tutor legal.
    /// </summary>
    /// <param name="id">Jugador inscrito (<c>IdTJ</c>).</param>
    /// <param name="firma">Clave, respuestas a las cláusulas y, en menores, el tutor.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta aceptar la protección de datos, responder a la cesión de imágenes o el tutor.</response>
    /// <response code="403">La clave no es la de su licencia.</response>
    /// <response code="404">No existe ese jugador inscrito.</response>
    /// <response code="409">Fuera de plazo (<c>motivo</c>: <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("equipos/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AutorizacionesInscripcionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AutorizacionesInscripcionDto>> FirmarEquipo(int id, [FromBody] FirmaAutorizacionesDto firma, CancellationToken ct) =>
        Respuesta(await casoDeUso.FirmarEquipoAsync(id, firma, ct));

    /// <summary>
    /// Firma las cláusulas de uno de los dos jugadores de una pareja: el de la licencia que se indica, con su clave
    /// personal.
    /// </summary>
    /// <param name="id">Pareja inscrita (<c>IdInsc</c>).</param>
    /// <param name="firma">Licencia y clave del jugador y sus respuestas a las cláusulas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta aceptar la protección de datos o responder a la cesión de imágenes.</response>
    /// <response code="403">La licencia no es de la pareja o la clave no es la suya.</response>
    /// <response code="404">No existe esa pareja inscrita.</response>
    /// <response code="409">Fuera de plazo (<c>motivo</c>: <c>plazo-cerrado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("parejas/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AutorizacionesInscripcionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AutorizacionesInscripcionDto>> FirmarPareja(int id, [FromBody] FirmaAutorizacionesDto firma, CancellationToken ct) =>
        Respuesta(await casoDeUso.FirmarParejaAsync(id, firma, ct));

    private ActionResult<AutorizacionesInscripcionDto> Respuesta(RespuestaFirma r)
    {
        if (r.Estado == EstadoFirma.Ok)
        {
            return Ok(r.Valor);
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoFirma.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoFirma.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoFirma.ClaveIncorrecta => (StatusCodes.Status403Forbidden, "Clave incorrecta"),
            EstadoFirma.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
        if (r.Motivo is { } motivo && problema is ObjectResult { Value: ProblemDetails pd })
        {
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }
}
