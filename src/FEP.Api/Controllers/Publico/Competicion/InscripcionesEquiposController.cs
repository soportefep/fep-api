using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Eliminar un equipo inscrito hasta el cierre de la inscripción, con el código del equipo que se mandó por email al
/// responsable del club y al capitán/a. Antes Camp_Equipos_ModificarEquipo.asp + Camp_Equipos_Equipo_Intro.asp
/// (<c>accion=eliminar</c>). Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/inscripciones/equipos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscripcionesEquiposController(EliminacionEquipo casoDeUso, IOutputCacheStore cache) : PublicoControllerBase
{
    /// <summary>Un equipo inscrito: torneo, nombre, capitán/a, jugadores y si aún se puede eliminar.</summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>, el <c>?Idequipo=</c> de Camp_Equipos_ModificarEquipo.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(InscripcionEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InscripcionEquipoDto>> Equipo(int id, CancellationToken ct) =>
        await casoDeUso.EquipoAsync(id, ct) is { } dto ? Ok(dto) : Problem(detail: "No hay ningún equipo inscrito con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Elimina el equipo y sus jugadores con el código del equipo. En SFEP pasa a los equipos eliminados. En la Copa no se
    /// puede (409, <c>motivo</c> <c>copa</c>).
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código del equipo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="204">Eliminado.</response>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">Ya ha cerrado la inscripción (<c>motivo</c>: <c>inscripcion-cerrada</c>) o es de la Copa (<c>copa</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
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
            // Que la lista de equipos inscritos deje de enseñarlo ya, no dentro de unos minutos.
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);
            return NoContent();
        }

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
