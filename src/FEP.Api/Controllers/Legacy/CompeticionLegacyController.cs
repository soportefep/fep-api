using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Operaciones de competición de la API antigua: Calendario, Listado_Torneos, Categorias_Torneo y
/// TorneosFinalizadosJugador. Cada una comprueba credenciales y parámetros en el MISMO orden que su .asp y con su
/// variante de <c>limpiar()</c>. Ver docs/api-antigua/competicion.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class CompeticionLegacyController(
    CompeticionLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<CompeticionLegacyController> registro)
    : LegacyControllerBase
{
    private const string Fallo = CompeticionLegacy.CredencialesIncorrectas;

    private async Task<string> Limpio(string nombre, VarianteLimpiar variante, CancellationToken ct) =>
        LimpiarAsp.Texto(await ParametroAsync(nombre, ct), variante);

    /// <summary>Calendario de una federación y un año (opcionalmente de una categoría).</summary>
    [AcceptVerbs("GET", "POST", Route = "Calendario")]
    public async Task<ActionResult<CalendarioLegacy>> Calendario(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Calendario", ct) is null)
        {
            return Ok(CompeticionLegacy.CalendarioError(Fallo));
        }

        var anyo = await Limpio("anyo", VarianteLimpiar.A, ct);
        if (anyo.Length == 0)
        {
            return Ok(CompeticionLegacy.CalendarioError("002"));
        }

        var fed = await Limpio("Fed", VarianteLimpiar.A, ct);
        if (fed.Length == 0)
        {
            return Ok(CompeticionLegacy.CalendarioError("003"));
        }

        return Responder(await casoDeUso.CalendarioAsync(anyo, fed, await Limpio("cat", VarianteLimpiar.A, ct), ct));
    }

    /// <summary>Torneos visibles de una federación (por defecto, la de las credenciales) y una temporada.</summary>
    [AcceptVerbs("GET", "POST", Route = "Listado_Torneos")]
    public async Task<ActionResult<ListadoTorneosLegacy>> ListadoTorneos(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Listado_Torneos", ct) is not { } federacion)
        {
            return Ok(CompeticionLegacy.TorneosError(Fallo));
        }

        return Responder(await casoDeUso.TorneosAsync(
            await Limpio("Fed", VarianteLimpiar.F, ct), federacion, await Limpio("temporada", VarianteLimpiar.F, ct),
            await Limpio("modalidad", VarianteLimpiar.F, ct), await Limpio("tipo", VarianteLimpiar.F, ct), ct));
    }

    /// <summary>Categorías de un torneo en las que encajan por año de nacimiento una o dos licencias.</summary>
    [AcceptVerbs("GET", "POST", Route = "Categorias_Torneo")]
    public async Task<ActionResult<CategoriasTorneoLegacy>> CategoriasTorneo(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Categorias_Torneo", ct) is null)
        {
            return Ok(CompeticionLegacy.CategoriasError(Fallo));
        }

        var id = await Limpio("id", VarianteLimpiar.A, ct);
        if (id.Length == 0)
        {
            return Ok(CompeticionLegacy.CategoriasError("002"));
        }

        var jug1 = await Limpio("Jug1_lic", VarianteLimpiar.A, ct);
        if (jug1.Length == 0)
        {
            return Ok(CompeticionLegacy.CategoriasError("003"));
        }

        return Responder(await casoDeUso.CategoriasAsync(id, jug1, await Limpio("Jug2_lic", VarianteLimpiar.A, ct), ct));
    }

    /// <summary>Torneos de parejas terminados de la federación del jugador y de la FEP, paginados (no filtra por jugador).</summary>
    [AcceptVerbs("GET", "POST", Route = "TorneosFinalizadosJugador")]
    public async Task<ActionResult<TorneosFinalizadosLegacy>> TorneosFinalizadosJugador(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "TorneosFinalizadosJugador", ct) is null)
        {
            return Ok(CompeticionLegacy.FinalizadosError(Fallo));
        }

        var licencia = await Limpio("licjugador", VarianteLimpiar.A, ct);
        var limit = await Limpio("limit", VarianteLimpiar.A, ct);
        var page = await Limpio("page", VarianteLimpiar.A, ct);
        return licencia.Length == 0 ? Ok(CompeticionLegacy.FinalizadosError("0021"))
            : limit.Length == 0 ? Ok(CompeticionLegacy.FinalizadosError("0022"))
            : page.Length == 0 ? Ok(CompeticionLegacy.FinalizadosError("0023"))
            : Responder(await casoDeUso.FinalizadosAsync(licencia, limit, page, ct));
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
