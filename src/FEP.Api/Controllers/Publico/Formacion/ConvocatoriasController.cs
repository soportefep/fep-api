using FEP.Application.Formacion;
using FEP.Contracts.Formacion;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Formacion;

/// <summary>Convocatorias de formación (técnicos, FOCO y jueces árbitros).</summary>
[Route(RutasApi.Publico + "/formacion/convocatorias")]
public sealed class ConvocatoriasController(ObtenerConvocatoriasAbiertas casoDeUso) : PublicoControllerBase
{
    /// <summary>Convocatorias con la inscripción abierta, ordenadas por fecha tope de inscripción.</summary>
    /// <param name="categoria">
    /// <c>monitor</c> (ParcialN1, Monitor, EntrenadorN2, EntrenadorN3, FC), <c>foco</c> o <c>juez</c>.
    /// Si se omite, devuelve las de los tres grupos.
    /// </param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ConvocatoriaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<ConvocatoriaDto>>> Get([FromQuery] string? categoria, CancellationToken ct)
    {
        var resultado = await casoDeUso.EjecutarAsync(categoria, ct);
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
