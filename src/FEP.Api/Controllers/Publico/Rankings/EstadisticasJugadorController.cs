using FEP.Application.Rankings;
using FEP.Contracts.Rankings;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Rankings;

/// <summary>
/// Estadísticas de un jugador (antes <c>Estadisticas.asp?id=</c> de la web actual), junto a sus rankings en
/// <c>/api/v1/competicion/rankings/jugadores/{licencia}</c>. Sin datos personales: ni DNI ni fecha de nacimiento.
/// </summary>
[Route(RutasApi.Publico + "/competicion/rankings/jugadores")]
public sealed class EstadisticasJugadorController(ConsultarEstadisticasJugador casoDeUso) : PublicoControllerBase
{
    /// <summary>
    /// Ficha deportiva, partidos, sets y juegos del último año en el ranking único, última pareja, mejor resultado,
    /// evolución en el ranking único (12 últimas actualizaciones) y campeonatos por equipos de un jugador.
    /// </summary>
    /// <param name="licencia">Nº de licencia del jugador.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{licencia:int}/estadisticas")]
    [ProducesResponseType(typeof(EstadisticasJugadorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<EstadisticasJugadorDto>> Estadisticas(int licencia, CancellationToken ct)
    {
        var resultado = await casoDeUso.EstadisticasAsync(licencia, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return resultado.Valor is { } estadisticas ? Ok(estadisticas) : NotFound();
    }
}
