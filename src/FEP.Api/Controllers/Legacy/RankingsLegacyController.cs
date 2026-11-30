using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Operaciones de rankings de la API antigua: RankingFed, CategoriasRanking, RankingFinal, RankingTorneo,
/// RankingHistorial, Ranking_FEP y FCP_Rnk_FEP. Cada una comprueba parámetros y credenciales en el MISMO orden que su
/// .asp (no siempre el mismo) y responde sus mismos estados. Ver docs/api-antigua/rankings.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class RankingsLegacyController(
    RankingsLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<RankingsLegacyController> registro)
    : LegacyControllerBase
{
    private const string Fallo = RankingsLegacy.CredencialesIncorrectas;
    private const string Falta = RankingsLegacy.FaltaParametro;

    private async Task<string> Limpio(string nombre, CancellationToken ct) => RankingsLegacy.Parametro(await ParametroAsync(nombre, ct));

    private async Task<bool> Autorizado(string operacion, CancellationToken ct) =>
        await FederacionAsync(credenciales, registro, operacion, ct) is not null;

    /// <summary>Rankings de una federación. Como el ASP, la federación se comprueba antes que las credenciales.</summary>
    [AcceptVerbs("GET", "POST", Route = "RankingFed")]
    public async Task<ActionResult<RankingFedLegacy>> RankingFed(CancellationToken ct)
    {
        var federacion = await Limpio("federacion", ct);
        if (federacion.Length == 0)
        {
            return Ok(RankingsLegacy.FedSinDatos(Falta));   // hoy, error 500 (llama a una función que no existe)
        }

        if (!await Autorizado("RankingFed", ct))
        {
            return Ok(RankingsLegacy.FedSinDatos(Fallo));
        }

        return Responder(await casoDeUso.FedAsync(federacion, ct));
    }

    /// <summary>Rankings en los que aparece un jugador.</summary>
    [AcceptVerbs("GET", "POST", Route = "CategoriasRanking")]
    public async Task<ActionResult<CategoriasRankingLegacy>> CategoriasRanking(CancellationToken ct)
    {
        if (!await Autorizado("CategoriasRanking", ct))
        {
            return Ok(RankingsLegacy.CategoriasSinDatos(Fallo));
        }

        var licencia = await Limpio("licjugador", ct);
        return licencia.Length == 0
            ? Ok(RankingsLegacy.CategoriasSinDatos(Falta))
            : Responder(await casoDeUso.CategoriasAsync(licencia, ct));
    }

    /// <summary>Clasificación de un ranking (incluye el DNI, como hoy).</summary>
    [AcceptVerbs("GET", "POST", Route = "RankingFinal")]
    public async Task<ActionResult<RankingFinalLegacy>> RankingFinal(CancellationToken ct)
    {
        if (!await Autorizado("RankingFinal", ct))
        {
            return Ok(RankingsLegacy.FinalSinDatos(Fallo));
        }

        var numRanking = await Limpio("NumRanking", ct);
        var federacion = await Limpio("Federacion", ct);
        return numRanking.Length == 0 || federacion.Length == 0
            ? Ok(RankingsLegacy.FinalSinDatos(Falta))
            : Responder(await casoDeUso.FinalAsync(numRanking, federacion, await ParametroAsync("provincia", ct), ct));
    }

    /// <summary>Puntos que dio un torneo en un ranking.</summary>
    [AcceptVerbs("GET", "POST", Route = "RankingTorneo")]
    public async Task<ActionResult<RankingTorneoLegacy>> RankingTorneo(CancellationToken ct)
    {
        if (!await Autorizado("RankingTorneo", ct))
        {
            return Ok(RankingsLegacy.TorneoSinDatos(Fallo));
        }

        var numRanking = await Limpio("NumRanking", ct);
        var federacion = await Limpio("Federacion", ct);
        return numRanking.Length == 0 || federacion.Length == 0
            ? Ok(RankingsLegacy.TorneoSinDatos(Falta))
            : Responder(await casoDeUso.TorneoAsync(numRanking, federacion, await ParametroAsync("idtorneo", ct), ct));
    }

    /// <summary>Torneos de un jugador en un ranking y cuáles suman (estados en texto, como hoy).</summary>
    [AcceptVerbs("GET", "POST", Route = "RankingHistorial")]
    public async Task<ActionResult<RankingHistorialLegacy>> RankingHistorial(CancellationToken ct)
    {
        if (!await Autorizado("RankingHistorial", ct))
        {
            return Ok(RankingsLegacy.HistorialSinDatos(RankingsLegacy.HistorialCredenciales));
        }

        var licencia = await Limpio("licjugador", ct);
        if (licencia.Length == 0)
        {
            return Ok(RankingsLegacy.HistorialSinDatos(RankingsLegacy.HistorialSinLicencia));
        }

        var numRanking = await Limpio("NumRanking", ct);
        return numRanking.Length == 0
            ? Ok(RankingsLegacy.HistorialSinDatos(RankingsLegacy.HistorialSinRanking))
            : Responder(await casoDeUso.HistorialAsync(licencia, numRanking, ct));
    }

    /// <summary>
    /// Clasificación de un ranking de la FEP. Como el ASP: Org_id vacío → 001, ranking vacío → 003 y después las
    /// credenciales → 001; los errores van como <c>{"resultado":"…","data":[]}</c>.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Ranking_FEP")]
    [ProducesResponseType(typeof(RankingFepLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> RankingFep(CancellationToken ct)
    {
        if ((await Limpio("Org_id", ct)).Length == 0)
        {
            return Ok(RankingsLegacy.FepError(Fallo));
        }

        var ranking = await Limpio("ranking", ct);
        if (ranking.Length == 0)
        {
            return Ok(RankingsLegacy.FepError(RankingsLegacy.FepSinRanking));
        }

        if (!await Autorizado("Ranking_FEP", ct))
        {
            return Ok(RankingsLegacy.FepError(Fallo));
        }

        return Responder(await casoDeUso.FepAsync(ranking, ct)).Result!;
    }

    /// <summary>
    /// Ranking único de la FEP por categoría de edad (para la FCP). Correcto: un array de jugadores; error o sin datos:
    /// <c>{"result":"…", "RnkUnico": []}</c>. Como el ASP, género y categoría se comprueban antes que las credenciales.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "FCP_Rnk_FEP")]
    [ProducesResponseType(typeof(IReadOnlyList<PuestoUnicoLegacy>), StatusCodes.Status200OK)]
    public async Task<ActionResult> RankingUnico(CancellationToken ct)
    {
        var genero = await Limpio("genero", ct);
        if (genero.Length == 0)
        {
            return Ok(RankingsLegacy.UnicoError(RankingsLegacy.UnicoSinGenero));
        }

        var categoria = await Limpio("cat", ct);
        if (categoria.Length == 0)
        {
            return Ok(RankingsLegacy.UnicoError(RankingsLegacy.UnicoSinCategoria));   // hoy, error 500
        }

        if (!await Autorizado("FCP_Rnk_FEP", ct))
        {
            return Ok(RankingsLegacy.UnicoError(RankingsLegacy.UnicoCredenciales));
        }

        return Responder(await casoDeUso.UnicoAsync(genero, categoria, ct)).Result!;
    }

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
