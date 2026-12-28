using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Inscripción en los torneos del circuito inclusivo, de una persona cada vez y sin pago. Antes Camp_Parejas_Inclusivo.asp
/// (formulario) y Camp_Parejas_Inclusivo_intro.asp (alta). Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/inscripciones/inclusivo")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscripcionInclusivaController(InscripcionInclusiva casoDeUso, IOutputCacheStore cache) : PublicoControllerBase
{
    /// <summary>Formulario del torneo: si se puede inscribir ahora, los textos y las comunidades autónomas.</summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o no es visible.</response>
    [HttpGet("torneos/{idTorneo:int}/formulario")]
    [ProducesResponseType(typeof(FormularioInclusivoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FormularioInclusivoDto>> Formulario(int idTorneo, CancellationToken ct) =>
        await casoDeUso.FormularioAsync(idTorneo, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "No hay ningún torneo con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>De quién es una licencia de jugador/a, para verlo al escribirla. Solo con la inscripción del torneo abierta.</summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="licencia">Número de licencia.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o su inscripción no está abierta.</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpGet("torneos/{idTorneo:int}/licencias/{licencia:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [ProducesResponseType(typeof(NombreLicenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<NombreLicenciaDto>> Nombre(int idTorneo, int licencia, CancellationToken ct) =>
        await casoDeUso.NombreAsync(idTorneo, licencia, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "No hay ningún torneo con la inscripción abierta con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Inscribe a una persona, «en silla» o «federado/a». Cuenta desde ese momento: no se paga. A quien va en silla y no está
    /// en la FEP se le crean la ficha y una licencia pendiente de tramitar.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="peticion">Los datos de la persona.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Inscrita. Sin código: se elimina llamando a la FEP.</response>
    /// <response code="400">Faltan datos o no cumple (el detalle dice qué).</response>
    /// <response code="404">No existe el torneo.</response>
    /// <response code="409">No se puede inscribir ahora (<c>motivo</c>: <c>cancelado</c>, <c>cerrada</c> o <c>no-inclusivo</c>).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("torneos/{idTorneo:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(InscripcionInclusivaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<InscripcionInclusivaDto>> Inscribir(int idTorneo, [FromBody] InscribirInclusivoDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.InscribirAsync(idTorneo, peticion, ct);
        if (r is { Estado: EstadoAltaInscripcion.Creada, Valor: { } dto })
        {
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);   // que salga ya en los inscritos
            return StatusCode(StatusCodes.Status201Created, dto);
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoAltaInscripcion.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoAltaInscripcion.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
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
