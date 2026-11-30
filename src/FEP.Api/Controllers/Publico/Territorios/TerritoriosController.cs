using FEP.Application.Territorios;
using FEP.Contracts.Territorios;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Territorios;

/// <summary>Datos geográficos de referencia: países, comunidades autónomas y provincias.</summary>
[Route(RutasApi.Publico + "/territorios")]
public sealed class TerritoriosController(ConsultarTerritorios casoDeUso) : PublicoControllerBase
{
    /// <summary>Países, por identificador.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("paises")]
    [ProducesResponseType(typeof(IReadOnlyList<PaisDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PaisDto>>> Paises(CancellationToken ct) => Ok(await casoDeUso.PaisesAsync(ct));

    /// <summary>Comunidades autónomas, por identificador.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("comunidades")]
    [ProducesResponseType(typeof(IReadOnlyList<ComunidadDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ComunidadDto>>> Comunidades(CancellationToken ct) => Ok(await casoDeUso.ComunidadesAsync(ct));

    /// <summary>Provincias, de una comunidad o de todas.</summary>
    /// <param name="comunidad">Comunidad autónoma (1–99). Si se omite, todas las provincias.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("provincias")]
    [ProducesResponseType(typeof(IReadOnlyList<ProvinciaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<ProvinciaDto>>> Provincias([FromQuery] int? comunidad, CancellationToken ct)
    {
        var resultado = await casoDeUso.ProvinciasAsync(comunidad, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
