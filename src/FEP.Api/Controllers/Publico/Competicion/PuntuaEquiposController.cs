using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Elegir qué jugadores/as puntúan en un equipo, con el código del equipo, hasta la fecha límite del torneo
/// (<c>FechaFijarPuntua</c>). Antes Camp_Equipos_Puntua.asp y Camp_Equipos_Puntua_Ok.asp. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/equipos/puntua")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PuntuaEquiposController(PuntuaEquipo casoDeUso) : PublicoControllerBase
{
    /// <summary>Hasta cuándo se puede elegir quién puntúa en los equipos de un torneo.</summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o no es visible.</response>
    [HttpGet("torneo/{idTorneo:int}")]
    [ProducesResponseType(typeof(PlazoPuntuaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<PlazoPuntuaDto>> Plazo(int idTorneo, CancellationToken ct) =>
        await casoDeUso.PlazoAsync(idTorneo, ct) is { } plazo ? Ok(plazo) : NotFound();

    /// <summary>Los jugadores/as del equipo y quiénes puntúan, con el código del equipo.</summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código del equipo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PuntuaEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PuntuaEquipoDto>> Consultar(int id, [FromBody] EliminarInscripcionDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.ConsultarAsync(id, peticion?.Codigo, ct);
        return r is { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto } ? Ok(dto) : Fallo(r.Estado, r.Mensaje, r.Motivo);
    }

    /// <summary>Guarda quién puntúa (de los que se pueden cambiar) y devuelve cómo queda el equipo.</summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="peticion">El código y las licencias marcadas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código, alguna licencia no se puede cambiar o no puntúan los que tienen que puntuar.</response>
    /// <response code="403">El código no es el de este equipo.</response>
    /// <response code="404">No existe ese equipo inscrito o ya se eliminó.</response>
    /// <response code="409">Ya no se puede (<c>motivo</c>: <c>plazo-cerrado</c>, <c>sin-plazo</c> o <c>fijados</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para este equipo.</response>
    [HttpPost("{id:int}/guardar")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PuntuaEquipoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<PuntuaEquipoDto>> Guardar(int id, [FromBody] GuardarPuntuaDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.GuardarAsync(id, peticion, ct);
        return r is { Estado: EstadoAccesoEquipo.Correcto, Valor: { } dto } ? Ok(dto) : Fallo(r.Estado, r.Mensaje, r.Motivo);
    }

    private ObjectResult Fallo(EstadoAccesoEquipo estado, string? mensaje, string? motivo)
    {
        var (codigo, titulo) = estado switch
        {
            EstadoAccesoEquipo.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoAccesoEquipo.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoAccesoEquipo.CodigoIncorrecto => (StatusCodes.Status403Forbidden, "Código incorrecto"),
            EstadoAccesoEquipo.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = (ObjectResult)Problem(detail: mensaje, statusCode: codigo, title: titulo);
        if (motivo is not null && problema.Value is ProblemDetails pd)
        {
            pd.Extensions["motivo"] = motivo;
        }

        return problema;
    }
}
