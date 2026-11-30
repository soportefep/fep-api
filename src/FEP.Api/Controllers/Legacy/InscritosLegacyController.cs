using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Inscritos de un torneo en la API antigua: Inscritos, Listado_Insc, Listado_Eliminados y Coach_Autorizados, con el
/// MISMO orden de comprobación y los mismos estados (códigos o textos). Ver docs/api-antigua/competicion-cuadros.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class InscritosLegacyController(
    InscritosLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<InscritosLegacyController> registro)
    : LegacyControllerBase
{
    private async Task<string> Limpio(string nombre, CancellationToken ct) => LimpiarAsp.Texto(await ParametroAsync(nombre, ct), VarianteLimpiar.A);

    /// <summary>Parejas inscritas en una categoría y un género (o en una categoría de liga), por puntos.</summary>
    [AcceptVerbs("GET", "POST", Route = "Inscritos")]
    public async Task<ActionResult<RespuestaInscritosLegacy>> Inscritos(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Inscritos", ct) is null)
        {
            return Ok(InscritosLegacy.InscritosError("001"));
        }

        var id = await Limpio("id", ct);
        var categoria = await Limpio("Categoria", ct);
        var genero = await Limpio("Genero", ct);
        return id.Length == 0 || categoria.Length == 0 || genero.Length == 0
            ? Ok(InscritosLegacy.InscritosError("002"))
            : Responder(await casoDeUso.InscritosAsync(id, categoria, genero, ct));
    }

    /// <summary>
    /// Inscritos de un torneo CON DATOS PERSONALES de los jugadores (DNI, teléfono, email, fecha de nacimiento), como
    /// hoy: decisión pendiente. Categoría y género opcionales.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Listado_Insc")]
    public async Task<ActionResult<ListadoInscritosLegacy>> ListadoInscritos(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Listado_Insc", ct) is not { } federacion)
        {
            return Ok(new ListadoInscritosLegacy("001", []));
        }

        var id = await Limpio("id", ct);
        return id.Length == 0
            ? Ok(new ListadoInscritosLegacy("002", []))
            : Responder(await casoDeUso.ListadoAsync(id, await Limpio("Categoria", ct), await Limpio("Genero", ct), federacion, ct));
    }

    /// <summary>Inscripciones borradas de un torneo (estados en texto).</summary>
    [AcceptVerbs("GET", "POST", Route = "Listado_Eliminados")]
    public async Task<ActionResult<EliminadosLegacy>> ListadoEliminados(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Listado_Eliminados", ct) is null)
        {
            return Ok(InscritosLegacy.EliminadosError(InscritosLegacy.EliminadosCredenciales));
        }

        var id = await Limpio("idtorneo", ct);
        return id.Length == 0
            ? Ok(InscritosLegacy.EliminadosError(InscritosLegacy.EliminadosSinTorneo))
            : Responder(await casoDeUso.EliminadosAsync(id, ct));
    }

    /// <summary>Técnicos (coach) acreditados en un torneo (estados en texto).</summary>
    [AcceptVerbs("GET", "POST", Route = "Coach_Autorizados")]
    public async Task<ActionResult<CoachAutorizadosLegacy>> CoachAutorizados(CancellationToken ct)
    {
        if (await FederacionAsync(credenciales, registro, "Coach_Autorizados", ct) is null)
        {
            return Ok(InscritosLegacy.CoachError(InscritosLegacy.CoachCredenciales));
        }

        var id = await Limpio("idtorneo", ct);
        return id.Length == 0
            ? Ok(InscritosLegacy.CoachError(InscritosLegacy.CoachSinTorneo))
            : Responder(await casoDeUso.CoachesAsync(id, ct));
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
