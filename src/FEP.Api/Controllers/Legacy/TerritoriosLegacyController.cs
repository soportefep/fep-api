using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Operaciones de territorios de la API antigua: <c>provincias</c>, <c>comunidades</c>, <c>paises</c>,
/// <c>federaciones</c> y <c>Historico</c> (copia de <c>paises</c>). Ver docs/api-antigua/territorios.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class TerritoriosLegacyController(
    TerritoriosLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<TerritoriosLegacyController> registro)
    : LegacyControllerBase
{
    private const string Fallo = TerritoriosLegacy.CredencialesIncorrectas;

    /// <summary>Provincias (todas o de la comunidad indicada en <c>comunidad</c>).</summary>
    [AcceptVerbs("GET", "POST", Route = "provincias")]
    public async Task<ActionResult<ProvinciasLegacy>> Provincias(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "provincias", ct) is null)
        {
            return Ok(new ProvinciasLegacy(Fallo, []));
        }

        var resultado = await casoDeUso.ProvinciasAsync(await ParametroAsync("comunidad", ct), ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }

    /// <summary>Comunidades autónomas.</summary>
    [AcceptVerbs("GET", "POST", Route = "comunidades")]
    public async Task<ActionResult<ComunidadesLegacy>> Comunidades(CancellationToken ct) =>
        await FederacionAsync(credenciales, registro, "comunidades", ct) is null
            ? Ok(new ComunidadesLegacy(Fallo, []))
            : Ok(await casoDeUso.ComunidadesAsync(ct));

    /// <summary>Países.</summary>
    [AcceptVerbs("GET", "POST", Route = "paises")]
    public async Task<ActionResult<PaisesLegacy>> Paises(CancellationToken ct) =>
        await FederacionAsync(credenciales, registro, "paises", ct) is null
            ? Ok(new PaisesLegacy(Fallo, []))
            : Ok(await casoDeUso.PaisesAsync(ct));

    /// <summary>Copia de <c>paises</c> que existe en la API antigua (se mantiene por compatibilidad).</summary>
    [AcceptVerbs("GET", "POST", Route = "Historico")]
    public async Task<ActionResult<PaisesLegacy>> Historico(CancellationToken ct) =>
        await FederacionAsync(credenciales, registro, "Historico", ct) is null
            ? Ok(new PaisesLegacy(Fallo, []))
            : Ok(await casoDeUso.PaisesAsync(ct));

    /// <summary>Federaciones (la lista se llama «comunidades», como en la API antigua).</summary>
    [AcceptVerbs("GET", "POST", Route = "federaciones")]
    public async Task<ActionResult<FederacionesLegacy>> Federaciones(CancellationToken ct) =>
        await FederacionAsync(credenciales, registro, "federaciones", ct) is null
            ? Ok(new FederacionesLegacy(Fallo, []))
            : Ok(await casoDeUso.FederacionesAsync(ct));
}
