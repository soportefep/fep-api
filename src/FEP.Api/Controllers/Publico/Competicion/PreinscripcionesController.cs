using System.Text.Json;
using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Preinscripción de un club en un torneo por equipos (antes Camp_Equipos_InscPrevia.asp, Camp_Equipos_AltaClubAA.asp,
/// Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp). El pago se hace en la pasarela de la web actual y la FEP
/// manda la clave del club a mano, como hasta ahora. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/torneos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PreinscripcionesController(PreinscripcionClub casoDeUso, IOutputCacheStore cache) : PublicoControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// El formulario de preinscripción: plazo, clubes que pueden preinscribirse y categorías con su cuota y el máximo de
    /// equipos por club. Sin los datos de los clubes (solo id y nombre).
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo, no es visible o no es por clubes.</response>
    [HttpGet("{id:int}/preinscripcion")]
    [ProducesResponseType(typeof(PreinscripcionTorneoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PreinscripcionTorneoDto>> Formulario(int id, CancellationToken ct) =>
        await casoDeUso.FormularioAsync(id, ct) is { } dto ? Ok(dto) : Problem(detail: "No hay ningún torneo por equipos con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Preinscribe un club (<c>multipart/form-data</c>): <c>datos</c> con la preinscripción en JSON
    /// (<see cref="PreinscribirClubDto"/>) y <c>autorizacion</c> con la autorización del club firmada y sellada, en PDF
    /// (5 MB como mucho). Manda un email al responsable con copia al buzón de competición.
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="datos">La preinscripción, en JSON.</param>
    /// <param name="autorizacion">La autorización del club en PDF.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Hecha: número, importe y dónde pagar.</response>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="404">No existe el torneo, no es visible o no es por clubes.</response>
    /// <response code="409">Plazo cerrado (<c>cerrada</c>), sin preinscripción (<c>sin-preinscripcion</c>) o el club ya está preinscrito (<c>ya-preinscrito</c>).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("{id:int}/preinscripcion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PreinscripcionClub.MaximoPdf + 512 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = PreinscripcionClub.MaximoPdf + 512 * 1024)]
    [ProducesResponseType(typeof(PreinscripcionHechaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Preinscribir(int id, [FromForm] string? datos, IFormFile? autorizacion, CancellationToken ct)
    {
        PreinscribirClubDto? peticion;
        try
        {
            peticion = string.IsNullOrWhiteSpace(datos) ? null : JsonSerializer.Deserialize<PreinscribirClubDto>(datos, Json);
        }
        catch (JsonException)
        {
            peticion = null;
        }

        byte[]? pdf = null;
        if (autorizacion is { Length: > 0 and <= PreinscripcionClub.MaximoPdf })
        {
            using var memoria = new MemoryStream();
            await autorizacion.CopyToAsync(memoria, ct);
            pdf = memoria.ToArray();
        }
        else if (autorizacion is { Length: > PreinscripcionClub.MaximoPdf })
        {
            pdf = new byte[PreinscripcionClub.MaximoPdf + 1];   // que el caso de uso diga que es demasiado grande
        }

        var r = await casoDeUso.PreinscribirAsync(id, peticion, pdf, ct);
        if (r.Estado == EstadoPreinscripcion.Hecha)
        {
            await cache.EvictByTagAsync(PoliticasCache.Preinscritos, CancellationToken.None);   // que salga ya en la lista
        }

        return r.Estado switch
        {
            EstadoPreinscripcion.Hecha => StatusCode(StatusCodes.Status201Created, r.Valor),
            EstadoPreinscripcion.NoExiste => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            EstadoPreinscripcion.DatosIncorrectos => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
            _ => Conflicto(r.Mensaje, r.Motivo),
        };
    }

    private ObjectResult Conflicto(string? mensaje, string? motivo)
    {
        var problema = ProblemDetailsFactory.CreateProblemDetails(HttpContext, StatusCodes.Status409Conflict, "No se puede preinscribir", detail: mensaje);
        problema.Extensions["motivo"] = motivo;
        return new ObjectResult(problema) { StatusCode = StatusCodes.Status409Conflict };
    }
}
