using FEP.Api.Infraestructura.Limites;
using FEP.Application.Licencias;
using FEP.Contracts.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Licencias;

/// <summary>
/// «Busca tu licencia» (Licencias_Buscar de la web actual): número de licencia de una persona por su nombre o su fecha
/// de nacimiento. Búsqueda sensible: límite de peticiones por minuto propio y sin caché.
/// </summary>
[Route(RutasApi.Publico + "/licencias")]
[EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class LicenciasController(BuscarLicencias casoDeUso) : PublicoControllerBase
{
    /// <summary>
    /// Licencias que encajan con el nombre o la fecha de nacimiento (al menos uno), por apellidos. Devuelve solo
    /// número, nombre y apellidos, y como mucho 50; si había más, <c>hayMas</c> = true.
    /// </summary>
    /// <param name="tipo">jugador, tecnico, arbitro o silla.</param>
    /// <param name="federacion">Federación de la licencia (1–99). Obligatoria para jugador y silla; en el resto no se usa.</param>
    /// <param name="texto">Palabras del nombre o los apellidos (todas deben aparecer; al menos 3 letras si no hay fecha).</param>
    /// <param name="nacimiento">Fecha de nacimiento (AAAA-MM-DD).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Tipo desconocido, falta la federación, o no hay texto suficiente ni fecha.</response>
    /// <response code="429">Demasiadas búsquedas seguidas desde la misma dirección.</response>
    [HttpGet]
    [ProducesResponseType(typeof(BusquedaLicenciasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<BusquedaLicenciasDto>> Buscar(
        [FromQuery] string? tipo, [FromQuery] int? federacion, [FromQuery] string? texto, [FromQuery] DateOnly? nacimiento,
        CancellationToken ct)
    {
        var resultado = await casoDeUso.BuscarAsync(tipo, federacion, texto, nacimiento, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
