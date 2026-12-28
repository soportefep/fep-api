using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Eliminar la inscripción de una pareja hasta el cierre de la inscripción, con el código de inscripción que se le mandó
/// por email. Antes Camp_Parejas_ModInscripcion.asp + Camp_Parejas_ModInscripcionOK.asp. En menores, con el mismo código también
/// se cambian los coach (antes Torneo_CambiarInscripcion.asp de la web del circuito). En silla, en inclusivo y en los torneos de 0 € no hay código: se elimina llamando a la FEP. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/inscripciones/parejas")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscripcionesParejasController(EliminacionInscripcion casoDeUso, IOutputCacheStore cache) : PublicoControllerBase
{
    /// <summary>Una pareja inscrita: torneo, sus dos jugadores y si aún se puede eliminar.</summary>
    /// <param name="id">Pareja inscrita (<c>IdInsc</c>, el <c>?id=</c> de Camp_Parejas_ModInscripcion.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe esa pareja inscrita o ya se eliminó.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(InscripcionParejaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InscripcionParejaDto>> Pareja(int id, CancellationToken ct) =>
        await casoDeUso.ParejaAsync(id, ct) is { } dto ? Ok(dto) : Problem(detail: "No hay ninguna pareja inscrita con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Elimina la inscripción de la pareja con su código de inscripción. En SFEP pasa a las parejas eliminadas, para la
    /// devolución. Para cambiar de pareja, se elimina y se vuelve a inscribir.
    /// </summary>
    /// <param name="id">Pareja inscrita (<c>IdInsc</c>).</param>
    /// <param name="peticion">El código de inscripción.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="204">Eliminada.</response>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de esta pareja.</response>
    /// <response code="404">No existe esa pareja inscrita o ya se eliminó.</response>
    /// <response code="409">Ya ha cerrado la inscripción (<c>motivo</c>: <c>inscripcion-cerrada</c>), o es de silla, inclusivo o de 0 € y hay que llamar a la FEP (<c>llamar-fep</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para esta pareja.</response>
    [HttpPost("{id:int}/eliminar")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Eliminar(int id, [FromBody] EliminarInscripcionDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.EliminarAsync(id, peticion, ct);
        if (r.Estado == EstadoEliminacion.Eliminada)
        {
            // Que la lista de inscritos deje de enseñarla ya, no dentro de unos minutos.
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);
            return NoContent();
        }
        return Fallo(r);
    }

    /// <summary>Torneos de menores: cambia los coach de la pareja con su código de inscripción. El que se deja vacío se quita.</summary>
    /// <param name="id">Pareja inscrita (<c>IdInsc</c>).</param>
    /// <param name="peticion">El código de inscripción y las licencias de técnico.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="204">Cambiados.</response>
    /// <response code="400">Falta el código, una licencia no es de un técnico/a renovado/a este año, o el torneo no es de menores.</response>
    /// <response code="403">El código no es el de esta pareja.</response>
    /// <response code="404">No existe esa pareja inscrita o ya se eliminó.</response>
    /// <response code="409">Ya ha cerrado la inscripción (<c>motivo</c>: <c>inscripcion-cerrada</c>), o es de silla, inclusivo o de 0 € y hay que llamar a la FEP (<c>llamar-fep</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para esta pareja.</response>
    [HttpPost("{id:int}/coach")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> CambiarCoach(int id, [FromBody] CambiarCoachDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.CambiarCoachAsync(id, peticion, ct);
        if (r.Estado == EstadoEliminacion.Cambiada)
        {
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);   // la lista de coach va con la de inscritos
            return NoContent();
        }
        return Fallo(r);
    }

    private ObjectResult Fallo(RespuestaEliminacion r)
    {
        var (codigo, titulo) = r.Estado switch
        {
            EstadoEliminacion.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoEliminacion.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoEliminacion.CodigoIncorrecto => (StatusCodes.Status403Forbidden, "Código incorrecto"),
            EstadoEliminacion.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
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
