using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Operaciones de clubes de la API antigua: Clubes_Fed, Clubes_Listado, Clubes_Cercanos, Clubes_Localidades y
/// Datos_Club. Ver docs/api-antigua/clubes.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class ClubesLegacyController(
    ClubesLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<ClubesLegacyController> registro)
    : LegacyControllerBase
{
    private const string Fallo = ClubesLegacy.CredencialesIncorrectas;

    /// <summary>Clubes de una federación, paginados.</summary>
    [AcceptVerbs("GET", "POST", Route = "Clubes_Fed")]
    public async Task<ActionResult<ClubesFedLegacy>> ClubesFed(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Clubes_Fed", ct) is null)
        {
            return Ok(ClubesLegacy.FedSinDatos(Fallo));
        }

        return Responder(await casoDeUso.FedAsync(
            await ParametroAsync("Fed", ct), await ParametroAsync("Busqueda", ct), await ParametroAsync("limit", ct),
            await ParametroAsync("page", ct), await ParametroAsync("orderBy", ct), await ParametroAsync("orderDirection", ct), ct));
    }

    /// <summary>Clubes por provincia y localidad.</summary>
    [AcceptVerbs("GET", "POST", Route = "Clubes_Listado")]
    public async Task<ActionResult<ClubesListadoLegacy>> ClubesListado(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Clubes_Listado", ct) is null)
        {
            return Ok(ClubesLegacy.ListadoSinDatos(Fallo));
        }

        return Responder(await casoDeUso.ListadoAsync(await ParametroAsync("provincia", ct), await ParametroAsync("localidad", ct), ct));
    }

    /// <summary>Clubes a menos de Radio km de un punto.</summary>
    [AcceptVerbs("GET", "POST", Route = "Clubes_Cercanos")]
    public async Task<ActionResult<ClubesCercanosLegacy>> ClubesCercanos(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Clubes_Cercanos", ct) is null)
        {
            return Ok(ClubesLegacy.CercanosSinDatos(Fallo));
        }

        return Responder(await casoDeUso.CercanosAsync(
            await ParametroAsync("Latitud", ct), await ParametroAsync("Longitud", ct), await ParametroAsync("Radio", ct), ct));
    }

    /// <summary>Localidades con clubes de una provincia.</summary>
    [AcceptVerbs("GET", "POST", Route = "Clubes_Localidades")]
    public async Task<ActionResult<LocalidadesLegacy>> ClubesLocalidades(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Clubes_Localidades", ct) is null)
        {
            return Ok(ClubesLegacy.LocalidadesSinDatos(Fallo));
        }

        return Responder(await casoDeUso.LocalidadesAsync(await ParametroAsync("provincia", ct), ct));
    }

    /// <summary>Ficha de un club. Como en club.asp, el idclub se comprueba antes que las credenciales.</summary>
    [AcceptVerbs("GET", "POST", Route = "Datos_Club")]
    public async Task<ActionResult<DatosClubLegacy>> DatosClub(CancellationToken ct)
    {
        var idClub = ClubesLegacy.IdClubLimpio(await ParametroAsync("idclub", ct));
        if (idClub.Length == 0)
        {
            return Ok(ClubesLegacy.DatosClubSinDatos("002"));
        }

        if (await FederacionAsync(credenciales, registro, "Datos_Club", ct) is null)
        {
            return Ok(ClubesLegacy.DatosClubSinDatos(Fallo));
        }

        return Ok(await casoDeUso.DatosClubAsync(idClub, ct));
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
