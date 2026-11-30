using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Ligas por equipos en la API antigua (lectura): Ligas_Listado, Ligas_Info, Ligas_Categorias, Ligas_Clasificacion,
/// Ligas_DetalleEquipo, Ligas_Documentos y Equipos_Listado, con el MISMO orden de comprobación y los mismos estados.
/// Donde el ASP pretendía responder «Seleccionado la liga» con credenciales malas y acababa en error 500, aquí se responde.
/// Ligas_DatosEquipo devuelve la clave de cualquier equipo, como hoy (decisión del 30/11/2026). No se reproduce
/// Ligas_ControlAcceso (comprobación de la clave del equipo con inyección SQL). Ver docs/api-antigua/ligas.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class LigasLegacyController(
    LigasLegacy casoDeUso, ICredencialesLegacy credenciales, IConfiguration configuracion, ILogger<LigasLegacyController> registro)
    : LegacyControllerBase
{
    private const string Fallo = "001";

    private async Task<string> Limpio(string nombre, CancellationToken ct) => LimpiarAsp.Texto(await ParametroAsync(nombre, ct), VarianteLimpiar.A);

    private async Task<bool> Autorizado(string operacion, CancellationToken ct) => await FederacionAsync(credenciales, registro, operacion, ct) is not null;

    /// <summary>Equipos de un grupo de una liga (por defecto, el primer grupo).</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_Listado")]
    public async Task<ActionResult<EquiposGrupoLegacy>> LigasListado(CancellationToken ct) =>
        !await Autorizado("Ligas_Listado", ct)
            ? Ok(LigasLegacy.EquiposGrupoError(LigasLegacy.SeleccionadoLaLiga))
            : Responder(await casoDeUso.EquiposGrupoAsync(await Limpio("Liga", ct), await Limpio("grupo", ct), ct));

    /// <summary>Información de inscripción de una liga.</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_Info")]
    public async Task<ActionResult<InfoLigaLegacy>> LigasInfo(CancellationToken ct) =>
        !await Autorizado("Ligas_Info", ct)
            ? Ok(new InfoLigaLegacy(LigasLegacy.SeleccionadoLaLiga, string.Empty))
            : Responder(await casoDeUso.InfoAsync(await Limpio("Liga", ct), ct));

    /// <summary>Grupos visibles de una liga. Como el ASP, la liga se comprueba antes que las credenciales.</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_Categorias")]
    [ProducesResponseType(typeof(GruposLigaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasCategorias(CancellationToken ct)
    {
        var liga = await Limpio("liga", ct);
        if (liga.Length == 0)
        {
            return Ok(LigasLegacy.GruposError("Selecciona la liga"));
        }

        if (!await Autorizado("Ligas_Categorias", ct))
        {
            return Ok(LigasLegacy.GruposError(Fallo));
        }

        var conFase = LigasLegacy.EsIntegradorConFase(await Limpio("Org_id", ct), configuracion["Legacy:OrgIdGruposConFase"]);
        return Responder(await casoDeUso.GruposAsync(liga, conFase, ct)).Result!;
    }

    /// <summary>Clasificación de un grupo de una liga (por defecto, el primer grupo).</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_Clasificacion")]
    public async Task<ActionResult<ClasificacionLigaLegacy>> LigasClasificacion(CancellationToken ct) =>
        !await Autorizado("Ligas_Clasificacion", ct)
            ? Ok(LigasLegacy.ClasificacionError(LigasLegacy.SeleccionadoLaLiga))
            : Responder(await casoDeUso.ClasificacionAsync(await Limpio("Liga", ct), await Limpio("grupo", ct), ct));

    /// <summary>Ficha pública de un equipo y sus jugadores. Como el ASP: liga, equipo y después credenciales.</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_DetalleEquipo")]
    [ProducesResponseType(typeof(DetalleEquipoLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasDetalleEquipo(CancellationToken ct)
    {
        var liga = await Limpio("liga", ct);
        var equipo = await Limpio("IdEquipo", ct);
        if (liga.Length == 0)
        {
            return Ok(LigasLegacy.EquipoError("Selecciona la liga"));
        }

        if (equipo.Length == 0)
        {
            return Ok(LigasLegacy.EquipoError("Selecciona un equipo"));
        }

        return !await Autorizado("Ligas_DetalleEquipo", ct)
            ? Ok(LigasLegacy.EquipoError(Fallo))
            : Responder(await casoDeUso.DetalleEquipoAsync(liga, equipo, ct)).Result!;
    }

    /// <summary>
    /// Ficha completa de un equipo CON el contacto del capitán y la clave del equipo, como hoy (decisión del 30/11/2026).
    /// Como el ASP: liga, equipo y después credenciales.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_DatosEquipo")]
    [ProducesResponseType(typeof(DatosEquipoLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasDatosEquipo(CancellationToken ct)
    {
        var liga = await Limpio("liga", ct);
        var equipo = await Limpio("IdEquipo", ct);
        if (liga.Length == 0)
        {
            return Ok(LigasLegacy.EquipoError("Selecciona la liga"));
        }

        if (equipo.Length == 0)
        {
            return Ok(LigasLegacy.EquipoError("Selecciona un equipo"));
        }

        return !await Autorizado("Ligas_DatosEquipo", ct)
            ? Ok(LigasLegacy.EquipoError(Fallo))
            : Responder(await casoDeUso.DatosEquipoAsync(liga, equipo, ct)).Result!;
    }

    /// <summary>Documentos de una liga.</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_Documentos")]
    public async Task<ActionResult<DocumentosLigaLegacy>> LigasDocumentos(CancellationToken ct) =>
        !await Autorizado("Ligas_Documentos", ct)
            ? Ok(LigasLegacy.DocumentosError(LigasLegacy.SeleccionadoLaLiga))
            : Responder(await casoDeUso.DocumentosAsync(await Limpio("Liga", ct), ct));

    /// <summary>
    /// Equipos de un torneo CON el contacto del capitán y el DNI, teléfono y email de los jugadores, como hoy (decisión
    /// pendiente). Como el ASP, el torneo se comprueba antes que las credenciales.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Equipos_Listado")]
    [ProducesResponseType(typeof(EquiposTorneoLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> EquiposListado(CancellationToken ct)
    {
        var torneo = await Limpio("IdTorneo", ct);
        if (torneo.Length == 0)
        {
            return Ok(LigasLegacy.EquipoError("Selecciona un torneo"));
        }

        return !await Autorizado("Equipos_Listado", ct)
            ? Ok(LigasLegacy.EquipoError(Fallo))
            : Responder(await casoDeUso.EquiposTorneoAsync(torneo, ct)).Result!;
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
