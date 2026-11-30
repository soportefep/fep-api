using FEP.Application.Federacion;
using FEP.Contracts.Federacion;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Federacion;

/// <summary>Federaciones: la FEP (0) y las autonómicas.</summary>
[Route(RutasApi.Publico + "/federacion/federaciones")]
public sealed class FederacionesController(ConsultarFederaciones casoDeUso, ConsultarDatosFederacion datos) : PublicoControllerBase
{
    /// <summary>Federaciones, por identificador.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FederacionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FederacionDto>>> Get(CancellationToken ct) => Ok(await casoDeUso.FederacionesAsync(ct));

    /// <summary>Ficha de una federación: presidencia, dirección, contacto, web y bandera.</summary>
    /// <param name="id">0 = FEP, 1–99 = autonómicas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(FederacionDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FederacionDetalleDto>> Ficha(int id, CancellationToken ct) =>
        await datos.FichaAsync(id, ct) is { } ficha ? Ok(ficha) : NotFound();

    /// <summary>
    /// Estadísticas del año de una federación (0 = toda España): licencias de jugador (y puesto), técnico y juez-árbitro,
    /// clubes federados, género, edades y evolución por año.
    /// </summary>
    /// <param name="id">0 = FEP, 1–99 = autonómicas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id:int}/estadisticas")]
    [ProducesResponseType(typeof(EstadisticasFederacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EstadisticasFederacionDto>> Estadisticas(int id, CancellationToken ct) =>
        await datos.EstadisticasAsync(id, ct) is { } estadisticas ? Ok(estadisticas) : NotFound();
}
