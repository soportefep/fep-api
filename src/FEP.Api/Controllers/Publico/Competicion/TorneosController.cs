using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Comun;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>Torneos de cada federación.</summary>
[Route(RutasApi.Publico + "/competicion/torneos")]
public sealed class TorneosController(ConsultarTorneos casoDeUso) : PublicoControllerBase
{
    /// <summary>Torneos visibles de una federación y una temporada (paginado), el de inscripción más lejana primero.</summary>
    /// <param name="federacion">Federación organizadora (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="temporada">Año de la temporada.</param>
    /// <param name="modalidad">Modalidad exacta (sin distinguir mayúsculas).</param>
    /// <param name="tipo">Tipo de torneo exacto (PAREJAS, EQUIPOS…).</param>
    /// <param name="liga">Solo ligas por equipos (si no, se excluyen).</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Torneos por página (1–100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PaginaDto<TorneoResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<TorneoResumenDto>>> Listar(
        [FromQuery] int federacion, [FromQuery] int temporada, [FromQuery] string? modalidad, [FromQuery] string? tipo,
        [FromQuery] bool liga = false, [FromQuery] int pagina = 1, [FromQuery] int limite = 50, CancellationToken ct = default)
    {
        var resultado = await casoDeUso.TorneosAsync(federacion, temporada, modalidad, tipo, liga, pagina, limite, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
