using FEP.Application.Clubes;
using FEP.Application.Comun;
using FEP.Contracts.Clubes;
using FEP.Contracts.Comun;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Clubes;

/// <summary>Clubes federados: búsqueda, cercanos a un punto, localidades y ficha.</summary>
[Route(RutasApi.Publico + "/clubes")]
public sealed class ClubesController(ConsultarClubes casoDeUso) : PublicoControllerBase
{
    /// <summary>Busca clubes activos (paginado, por nombre).</summary>
    /// <param name="federacion">Federación autonómica (1–99).</param>
    /// <param name="provincia">Provincia (1–99).</param>
    /// <param name="localidad">Localidad exacta (sin distinguir mayúsculas ni tildes).</param>
    /// <param name="texto">Texto contenido en el nombre del club (sin distinguir mayúsculas ni tildes).</param>
    /// <param name="renovados">Solo los clubes con la afiliación del año en curso renovada (los «clubes federados» de la web).</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Clubes por página (1–100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(PaginaDto<ClubResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<ClubResumenDto>>> Buscar(
        [FromQuery] int? federacion, [FromQuery] int? provincia, [FromQuery] string? localidad, [FromQuery] string? texto,
        [FromQuery] int pagina = 1, [FromQuery] int limite = 50, [FromQuery] bool renovados = false, CancellationToken ct = default) =>
        Responder(await casoDeUso.BuscarAsync(federacion, provincia, localidad, texto, pagina, limite, ct, renovados));

    /// <summary>Clubes activos a menos de <paramref name="radioKm"/> km de un punto, por distancia.</summary>
    /// <param name="latitud">Latitud del punto (grados decimales).</param>
    /// <param name="longitud">Longitud del punto (grados decimales).</param>
    /// <param name="radioKm">Radio en km (como mucho 200).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("cercanos")]
    [ProducesResponseType(typeof(IReadOnlyList<ClubCercanoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<ClubCercanoDto>>> Cercanos(
        [FromQuery] decimal latitud, [FromQuery] decimal longitud, [FromQuery] decimal radioKm, CancellationToken ct) =>
        Responder(await casoDeUso.CercanosAsync(latitud, longitud, radioKm, ct));

    /// <summary>Localidades con clubes activos en una provincia.</summary>
    /// <param name="provincia">Provincia (1–99).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("localidades")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<string>>> Localidades([FromQuery] int provincia, CancellationToken ct) =>
        Responder(await casoDeUso.LocalidadesAsync(provincia, ct));

    /// <summary>Ficha de un club activo.</summary>
    /// <param name="id">Código del club (p. ej. 0280001).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ClubDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<ClubDetalleDto>> Detalle(string id, CancellationToken ct)
    {
        var resultado = await casoDeUso.DetalleAsync(id, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return resultado.Valor is { } club ? Ok(club) : NotFound();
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
