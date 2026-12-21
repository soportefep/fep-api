using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Excel con los posibles clasificados de la Copa (antes Camp_Equipos_Copa_Excell.asp y Camp_Equipos_Copa_Mandar.asp): la
/// federación lo manda con su clave y lo recibe competición por email. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/equipos/copa/{idTorneo:int}/excel")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ExcelCopaController(ExcelCopa casoDeUso) : PublicoControllerBase
{
    /// <summary>La Copa y si todavía se puede mandar el Excel.</summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe, no es visible o no es de la Copa.</response>
    [HttpGet]
    [ProducesResponseType(typeof(ExcelCopaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExcelCopaDto>> Formulario(int idTorneo, CancellationToken ct) =>
        await casoDeUso.FormularioAsync(idTorneo, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "No hay ninguna Copa con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Manda el Excel (<c>multipart/form-data</c>): la clave de la federación en la Copa y el Excel (.xlsx o .xls, 5 MB como
    /// mucho). Lo recibe competición, con copia a la federación.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="clave">Clave de la federación para esta Copa.</param>
    /// <param name="excel">El Excel con los posibles clasificados.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Enviado a competición.</response>
    /// <response code="400">La clave no es la de ninguna federación de la Copa (<c>motivo</c> = <c>clave</c>) o el Excel no vale.</response>
    /// <response code="404">No existe, no es visible o no es de la Copa.</response>
    /// <response code="409">El plazo de inscripción está cerrado (<c>inscripcion-cerrada</c>).</response>
    /// <response code="503">No se ha podido mandar el email.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(ExcelCopa.MaximoExcel + (512 * 1024))]
    [RequestFormLimits(MultipartBodyLengthLimit = ExcelCopa.MaximoExcel + (512 * 1024))]
    [ProducesResponseType(typeof(ExcelCopaEnviadoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Mandar(int idTorneo, [FromForm] string? clave, IFormFile? excel, CancellationToken ct)
    {
        var r = await casoDeUso.MandarAsync(idTorneo, clave, excel?.FileName, await PreinscripcionesController.LeerAsync(excel, ct), ct);
        return r.Estado switch
        {
            EstadoPreinscripcion.Hecha => StatusCode(StatusCodes.Status201Created, r.Valor),
            EstadoPreinscripcion.NoExiste => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            EstadoPreinscripcion.DatosIncorrectos => Problema(StatusCodes.Status400BadRequest, "Datos incorrectos", r.Mensaje, r.Motivo),
            EstadoPreinscripcion.Fallo => Problema(StatusCodes.Status503ServiceUnavailable, "No se ha podido mandar", r.Mensaje, r.Motivo),
            _ => Problema(StatusCodes.Status409Conflict, "No se puede mandar", r.Mensaje, r.Motivo),
        };
    }

    private ObjectResult Problema(int estado, string titulo, string? mensaje, string? motivo)
    {
        var problema = ProblemDetailsFactory.CreateProblemDetails(HttpContext, estado, titulo, detail: mensaje);
        if (motivo is not null)
        {
            problema.Extensions["motivo"] = motivo;
        }

        return new ObjectResult(problema) { StatusCode = estado };
    }
}
