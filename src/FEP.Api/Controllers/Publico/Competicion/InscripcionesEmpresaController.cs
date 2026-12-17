using System.Text.Json;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Inscripción de una empresa en un torneo de empresas (antes Empr_Equipos.asp, Empr_Equipos_IntroPrevia, _Jugadores,
/// _IntroJug, _Intro, Empr_Parejas_* y Empr_Equipos_Resumen.asp). El pago con tarjeta se hace en la página pago-equipos de
/// la web (<c>POST competicion/equipos/pagos/empresas/{idAcceso}</c>). Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/torneos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InscripcionesEmpresaController(InscripcionEmpresa casoDeUso) : PublicoControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>El formulario de inscripción de empresas: plazo, modalidades, precios y si se puede pagar con tarjeta.</summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No hay ningún torneo de empresas con ese número.</response>
    [HttpGet("{id:int}/empresas")]
    [ProducesResponseType(typeof(FormularioEmpresaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FormularioEmpresaDto>> Formulario(int id, CancellationToken ct) =>
        await casoDeUso.FormularioAsync(id, ct) is { } dto ? Ok(dto)
            : Problem(detail: "No hay ningún torneo de empresas con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Inscribe una empresa (<c>multipart/form-data</c>): <c>datos</c> con la inscripción en JSON
    /// (<see cref="InscribirEmpresaDto"/>) y, si paga por transferencia, <c>justificante</c> (PDF, JPG o PNG, 5 MB como
    /// mucho). Manda el resguardo con el número de inscripción al responsable.
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="datos">La inscripción, en JSON.</param>
    /// <param name="justificante">Justificante de la transferencia.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Hecha: número de inscripción, importe y dónde pagar.</response>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="404">No hay ningún torneo de empresas con ese número.</response>
    /// <response code="409">Inscripción cerrada.</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("{id:int}/empresas")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(InscripcionEmpresa.MaximoJustificante + 512 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = InscripcionEmpresa.MaximoJustificante + 512 * 1024)]
    [ProducesResponseType(typeof(InscripcionEmpresaHechaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Inscribir(int id, [FromForm] string? datos, IFormFile? justificante, CancellationToken ct)
    {
        InscribirEmpresaDto? peticion;
        try
        {
            peticion = string.IsNullOrWhiteSpace(datos) ? null : JsonSerializer.Deserialize<InscribirEmpresaDto>(datos, Json);
        }
        catch (JsonException)
        {
            peticion = null;
        }

        byte[]? archivo = null;
        if (justificante is { Length: > 0 and <= InscripcionEmpresa.MaximoJustificante })
        {
            using var memoria = new MemoryStream();
            await justificante.CopyToAsync(memoria, ct);
            archivo = memoria.ToArray();
        }
        else if (justificante is { Length: > InscripcionEmpresa.MaximoJustificante })
        {
            archivo = new byte[InscripcionEmpresa.MaximoJustificante + 1];   // que el caso de uso diga que es demasiado grande
        }

        var r = await casoDeUso.InscribirAsync(id, peticion, archivo, justificante?.FileName, ct);
        return r.Estado switch
        {
            EstadoInscripcionEmpresa.Hecha => StatusCode(StatusCodes.Status201Created, r.Valor),
            EstadoInscripcionEmpresa.NoExiste => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            EstadoInscripcionEmpresa.DatosIncorrectos => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
            _ => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "Inscripción cerrada"),
        };
    }
}
