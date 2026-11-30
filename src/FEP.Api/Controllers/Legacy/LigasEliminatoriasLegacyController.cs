using FEP.Application.Comun;
using FEP.Application.Integraciones;
using FEP.Contracts.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Legacy;

/// <summary>
/// Calendario, eliminatorias y actas de las ligas por equipos en la API antigua (lectura): Ligas_Calendario,
/// Ligas_DetalleEliminatoria, Ligas_EquiposEliminatoria, Ligas_ActaEliminatoria y Ligas_AccesoActa, con el MISMO orden
/// de comprobación y los mismos estados. Los errores de Ligas_Calendario, que hoy siempre acaban en 500, responden lo que
/// el ASP pretendía. Ver docs/api-antigua/ligas.md.
/// </summary>
[Route(RutasApi.Legacy)]
public sealed class LigasEliminatoriasLegacyController(
    EliminatoriasLigaLegacy casoDeUso, ICredencialesLegacy credenciales, ILogger<LigasEliminatoriasLegacyController> registro)
    : LegacyControllerBase
{
    private const string Fallo = "001";
    private const string FalloAutentificacion = "Error de autentificación";

    private async Task<string> Limpio(string nombre, CancellationToken ct) => LimpiarAsp.Texto(await ParametroAsync(nombre, ct), VarianteLimpiar.A);

    private async Task<bool> Autorizado(string operacion, CancellationToken ct) => await FederacionAsync(credenciales, registro, operacion, ct) is not null;

    /// <summary>
    /// Calendario de una jornada de un grupo (por defecto, el primer grupo y la próxima jornada). Como el ASP: liga y
    /// después credenciales; la jornada pedida se lee sin limpiar.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_Calendario")]
    [ProducesResponseType(typeof(CalendarioLigaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasCalendario(CancellationToken ct)
    {
        var liga = await Limpio("liga", ct);
        var grupo = await Limpio("grupo", ct);
        var jornada = await Limpio("jornada", ct);
        if (liga.Length == 0)
        {
            return Ok(EliminatoriasLigaLegacy.CalendarioError("Selecciona la liga", grupo, jornada));
        }

        if (!await Autorizado("Ligas_Calendario", ct))
        {
            return Ok(EliminatoriasLigaLegacy.CalendarioError(Fallo, grupo, jornada));
        }

        var cruda = await ParametroAsync("jornada", ct) ?? string.Empty;
        return Responder(await casoDeUso.CalendarioAsync(liga, grupo, jornada, cruda, ct));
    }

    /// <summary>Detalle de una eliminatoria. Como el ASP: liga, jornada, partido, grupo y después credenciales.</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_DetalleEliminatoria")]
    [ProducesResponseType(typeof(DetalleEliminatoriaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasDetalleEliminatoria(CancellationToken ct)
    {
        var (liga, jornada, partido, grupo) = (await Limpio("liga", ct), await Limpio("jornada", ct), await Limpio("partido", ct), await Limpio("Grupo", ct));
        if (await ErrorEliminatoria(liga, jornada, partido, grupo, "Ligas_DetalleEliminatoria", ct) is { } error)
        {
            return Ok(error);
        }

        return Responder(await casoDeUso.DetalleAsync(liga, jornada, partido, grupo, ct));
    }

    /// <summary>Los dos equipos de una eliminatoria. Mismas comprobaciones que el detalle.</summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_EquiposEliminatoria")]
    [ProducesResponseType(typeof(EquiposEliminatoriaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasEquiposEliminatoria(CancellationToken ct)
    {
        var (liga, jornada, partido, grupo) = (await Limpio("liga", ct), await Limpio("jornada", ct), await Limpio("partido", ct), await Limpio("Grupo", ct));
        if (await ErrorEliminatoria(liga, jornada, partido, grupo, "Ligas_EquiposEliminatoria", ct) is { } error)
        {
            return Ok(error);
        }

        return Responder(await casoDeUso.EquiposAsync(liga, jornada, partido, grupo, ct));
    }

    private async Task<EquipoLigaErrorLegacy?> ErrorEliminatoria(string liga, string jornada, string partido, string grupo, string operacion, CancellationToken ct)
    {
        var estado = liga.Length == 0 ? "Selecciona la liga"
            : jornada.Length == 0 ? "Selecciona una Jornada"
            : partido.Length == 0 ? "Selecciona una Eliminatoria"
            : grupo.Length == 0 ? "Selecciona un grupo"
            : !await Autorizado(operacion, ct) ? FalloAutentificacion
            : null;
        return estado is null ? null : LigasLegacy.EquipoError(estado);
    }

    /// <summary>
    /// Acta de una eliminatoria. Como el ASP: liga, equipo, grupo, jornada, partido y después credenciales («001»).
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_ActaEliminatoria")]
    [ProducesResponseType(typeof(ActaEliminatoriaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasActaEliminatoria(CancellationToken ct)
    {
        var liga = await Limpio("liga", ct);
        var equipo = await Limpio("IdEquipo", ct);
        var grupo = await Limpio("Grupo", ct);
        var partido = await Limpio("Partido", ct);
        var jornada = await Limpio("Jornada", ct);
        var estado = liga.Length == 0 ? "Selecciona la liga"
            : equipo.Length == 0 ? "Selecciona un equipo"
            : grupo.Length == 0 ? "Selecciona una categoría"
            : jornada.Length == 0 ? "Selecciona una Jornada"
            : partido.Length == 0 ? "Selecciona un Partido"
            : !await Autorizado("Ligas_ActaEliminatoria", ct) ? Fallo
            : null;
        return estado is not null
            ? Ok(new ActaEliminatoriaErrorLegacy(estado))
            : Responder(await casoDeUso.ActaAsync(liga, equipo, grupo, jornada, partido, ct));
    }

    /// <summary>
    /// Los dos equipos de una eliminatoria (clave «result»). Como el ASP, las credenciales se comprueban ANTES que los
    /// parámetros y gana el primer error.
    /// </summary>
    [AcceptVerbs("GET", "POST", Route = "Ligas_AccesoActa")]
    [ProducesResponseType(typeof(AccesoActaLegacy), StatusCodes.Status200OK)]
    public async Task<ActionResult> LigasAccesoActa(CancellationToken ct)
    {
        var autorizado = await Autorizado("Ligas_AccesoActa", ct);
        var (liga, jornada, partido, grupo) = (await Limpio("Liga", ct), await Limpio("Jornada", ct), await Limpio("Partido", ct), await Limpio("Grupo", ct));
        var estado = !autorizado ? "Error de Autentificación"
            : liga.Length == 0 ? "Selecciona la Liga"
            : jornada.Length == 0 ? "Selecciona una Jornada"
            : partido.Length == 0 ? "Selecciona un número de Partido"
            : grupo.Length == 0 ? "Selecciona una categoría"
            : null;
        return estado is not null
            ? Ok(EliminatoriasLigaLegacy.AccesoActaError(estado))
            : Responder(await casoDeUso.AccesoActaAsync(liga, jornada, partido, grupo, ct));
    }

    private ActionResult Responder<T>(Resultado<T> resultado)
    {
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
