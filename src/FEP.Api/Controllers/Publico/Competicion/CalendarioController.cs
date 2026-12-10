using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>Calendario de competiciones de cada federación (Calendario.asp de la web antigua).</summary>
[Route(RutasApi.Publico + "/competicion/calendario")]
public sealed class CalendarioController(ConsultarCalendario casoDeUso) : PublicoControllerBase
{
    /// <summary>
    /// Pruebas visibles de una federación y un año, por fecha; para la FEP, también los ficheros del calendario.
    /// </summary>
    /// <param name="federacion">Federación (0 = FEP, por defecto; 1–99 autonómicas).</param>
    /// <param name="anio">Año; sin él, el más reciente con pruebas de esa federación.</param>
    /// <param name="categoria">Categoría del calendario (ver <c>/categorias</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(CalendarioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CalendarioDto>> Get(int federacion = 0, int? anio = null, int? categoria = null, CancellationToken ct = default) =>
        Responder(await casoDeUso.CalendarioAsync(federacion, anio, categoria, ct));

    /// <summary>Años con pruebas visibles de una federación, del más reciente al más antiguo.</summary>
    /// <param name="federacion">Federación (0 = FEP, por defecto).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("anios")]
    [ProducesResponseType(typeof(IReadOnlyList<int>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<int>>> Anios(int federacion = 0, CancellationToken ct = default) =>
        Responder(await casoDeUso.AniosAsync(federacion, ct));

    /// <summary>Categorías del calendario.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("categorias")]
    [ProducesResponseType(typeof(IReadOnlyList<CategoriaCalendarioDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CategoriaCalendarioDto>>> Categorias(CancellationToken ct) =>
        Ok(await casoDeUso.CategoriasAsync(ct));

    private ActionResult<T> Responder<T>(Resultado<T> resultado)
    {
        if (resultado.EsValido)
        {
            return Ok(resultado.Valor);
        }

        ModelState.AddModelError(resultado.Error!.Campo, resultado.Error.Mensaje);
        return ValidationProblem(ModelState);
    }
}
