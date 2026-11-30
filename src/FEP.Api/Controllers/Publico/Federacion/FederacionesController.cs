using FEP.Application.Federacion;
using FEP.Contracts.Federacion;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Federacion;

/// <summary>Federaciones: la FEP (0) y las autonómicas.</summary>
[Route(RutasApi.Publico + "/federacion/federaciones")]
public sealed class FederacionesController(ConsultarFederaciones casoDeUso) : PublicoControllerBase
{
    /// <summary>Federaciones, por identificador.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<FederacionDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<FederacionDto>>> Get(CancellationToken ct) => Ok(await casoDeUso.FederacionesAsync(ct));
}
