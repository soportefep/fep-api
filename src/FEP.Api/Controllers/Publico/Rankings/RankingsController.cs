using FEP.Application.Comun;
using FEP.Application.Rankings;
using FEP.Contracts.Comun;
using FEP.Contracts.Rankings;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Rankings;

/// <summary>
/// Rankings: los de cada federación, su clasificación, los puntos de cada torneo y el historial de un jugador.
/// Cuelga de <c>/api/v1/competicion/rankings</c>, la ruta que ya publicaba la web nueva; los segmentos numéricos
/// (federación, ranking) no chocan con las claves de texto de las páginas de rankings (<c>absoluto</c>, <c>menores</c>…).
/// </summary>
[Route(RutasApi.Publico + "/competicion/rankings")]
public sealed class RankingsController(ConsultarRankings casoDeUso) : PublicoControllerBase
{
    /// <summary>Rankings visibles de una federación, por modalidad y categoría.</summary>
    /// <param name="federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("tipos")]
    [ProducesResponseType(typeof(IReadOnlyList<RankingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<RankingDto>>> Tipos([FromQuery] int federacion, CancellationToken ct) =>
        Responder(await casoDeUso.RankingsAsync(federacion, ct));

    /// <summary>Rankings en los que aparece un jugador.</summary>
    /// <param name="licencia">Nº de licencia del jugador.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("jugadores/{licencia:int}")]
    [ProducesResponseType(typeof(IReadOnlyList<RankingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<RankingDto>>> DeJugador(int licencia, CancellationToken ct) =>
        Responder(await casoDeUso.RankingsDeJugadorAsync(licencia, ct));

    /// <summary>Buscar jugador en todos los rankings de una federación a la vez, con su puesto en cada uno.</summary>
    /// <param name="federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="texto">Palabras del nombre (3 letras o más, hasta 5 palabras, sin distinguir mayúsculas ni tildes).</param>
    /// <param name="licencia">Nº de licencia (en lugar del nombre).</param>
    /// <param name="limite">Jugadores como máximo por ranking (1–200).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{federacion:int}/buscar")]
    [ProducesResponseType(typeof(IReadOnlyList<BusquedaRankingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<BusquedaRankingDto>>> Buscar(
        int federacion, [FromQuery] string? texto = null, [FromQuery] int? licencia = null, [FromQuery] int limite = 50,
        CancellationToken ct = default) =>
        Responder(await casoDeUso.BuscarAsync(federacion, texto, licencia, limite, ct));

    /// <summary>Clasificación de un ranking (paginada), opcionalmente de una provincia.</summary>
    /// <param name="federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="tipo">Número del ranking.</param>
    /// <param name="provincia">Provincia (1–99): la del club del jugador (en Canarias, la de su ficha).</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Puestos por página (1–200).</param>
    /// <param name="texto">Buscar jugador: solo los que tienen en el nombre todas estas palabras (3 letras o más, sin distinguir mayúsculas ni tildes). Cada uno conserva su puesto.</param>
    /// <param name="licencia">Buscar por número de licencia: solo ese jugador, con su puesto.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{federacion:int}/{tipo:int}")]
    [ProducesResponseType(typeof(PaginaDto<PuestoRankingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<PuestoRankingDto>>> Clasificacion(
        int federacion, int tipo, [FromQuery] int? provincia, [FromQuery] int pagina = 1, [FromQuery] int limite = 100,
        [FromQuery] string? texto = null, [FromQuery] int? licencia = null, CancellationToken ct = default) =>
        Responder(await casoDeUso.ClasificacionAsync(federacion, tipo, provincia, pagina, limite, ct, texto, licencia));

    /// <summary>Puntos que dio un torneo en un ranking, de más a menos.</summary>
    /// <param name="federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="tipo">Número del ranking.</param>
    /// <param name="idTorneo">Identificador del torneo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{federacion:int}/{tipo:int}/torneos/{idTorneo:int}")]
    [ProducesResponseType(typeof(IReadOnlyList<PuntosTorneoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<PuntosTorneoDto>>> PuntosTorneo(int federacion, int tipo, int idTorneo, CancellationToken ct) =>
        Responder(await casoDeUso.PuntosTorneoAsync(federacion, tipo, idTorneo, ct));

    /// <summary>Torneos de un jugador en un ranking (el más reciente primero) y cuáles entran en su average.</summary>
    /// <param name="federacion">Federación (0 = FEP, 1–22 autonómicas).</param>
    /// <param name="tipo">Número del ranking.</param>
    /// <param name="licencia">Nº de licencia del jugador.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{federacion:int}/{tipo:int}/jugadores/{licencia:int}")]
    [ProducesResponseType(typeof(IReadOnlyList<ResultadoRankingDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<ResultadoRankingDto>>> Historial(int federacion, int tipo, int licencia, CancellationToken ct) =>
        Responder(await casoDeUso.HistorialAsync(federacion, tipo, licencia, ct));

    private ActionResult<T> Responder<T>(Resultado<T> resultado)
    {
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
