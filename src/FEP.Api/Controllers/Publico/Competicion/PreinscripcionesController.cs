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
/// Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp), que se paga con tarjeta o por transferencia. La FEP manda la
/// clave del club a mano, como hasta ahora. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/torneos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class PreinscripcionesController(
    PreinscripcionClub casoDeUso, IOutputCacheStore cache, ILogger<PreinscripcionesController> registro) : PublicoControllerBase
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
    /// (<see cref="PreinscribirClubDto"/>), <c>autorizacion</c> con la autorización del club firmada y sellada, en PDF
    /// (5 MB como mucho) y, si paga por transferencia, <c>justificante</c> (PDF, JPG o PNG, 5 MB). Manda un email al
    /// responsable con copia al buzón de competición. Un club puede preinscribirse más de una vez: cada una es otra solicitud.
    /// </summary>
    /// <param name="id">Identificador del torneo (<c>IdPrueba</c>).</param>
    /// <param name="datos">La preinscripción, en JSON.</param>
    /// <param name="autorizacion">La autorización del club en PDF.</param>
    /// <param name="justificante">El justificante de la transferencia (solo con <c>formaPago</c> <c>T</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Hecha: número, importe y dónde pagar.</response>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="404">No existe el torneo, no es visible o no es por clubes.</response>
    /// <response code="409">Plazo cerrado (<c>cerrada</c>), torneo cancelado (<c>cancelado</c>) o sin preinscripción (<c>sin-preinscripcion</c>).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    /// <response code="503">Ha fallado al guardarse: se avisa por email a la federación (<c>fallo</c>).</response>
    [HttpPost("{id:int}/preinscripcion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit((2 * PreinscripcionClub.MaximoPdf) + (512 * 1024))]
    [RequestFormLimits(MultipartBodyLengthLimit = (2 * PreinscripcionClub.MaximoPdf) + (512 * 1024))]
    [ProducesResponseType(typeof(PreinscripcionHechaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Preinscribir(
        int id, [FromForm] string? datos, IFormFile? autorizacion, IFormFile? justificante, CancellationToken ct)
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

        var r = await casoDeUso.PreinscribirAsync(id, peticion, await LeerAsync(autorizacion, ct), await LeerAsync(justificante, ct), ct);
        if (r.Estado == EstadoPreinscripcion.Hecha)
        {
            await cache.EvictByTagAsync(PoliticasCache.Preinscritos, CancellationToken.None);   // que salga ya en la lista
        }

        if (r.Estado == EstadoPreinscripcion.Fallo)
        {
            NoGuardada(registro, r.Error, id, r.Referencia);
        }

        return r.Estado switch
        {
            EstadoPreinscripcion.Fallo => Problema(StatusCodes.Status503ServiceUnavailable, "No se ha podido guardar", r.Mensaje, r.Motivo),
            EstadoPreinscripcion.Hecha => StatusCode(StatusCodes.Status201Created, r.Valor),
            EstadoPreinscripcion.NoExiste => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            EstadoPreinscripcion.DatosIncorrectos => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
            _ => Conflicto(r.Mensaje, r.Motivo),
        };
    }

    /// <summary>El fichero subido; si es demasiado grande, uno de ceros que pasa del máximo, para que lo diga el caso de uso.</summary>
    internal static async Task<byte[]?> LeerAsync(IFormFile? fichero, CancellationToken ct)
    {
        if (fichero is not { Length: > 0 })
        {
            return null;
        }

        if (fichero.Length > PreinscripcionClub.MaximoPdf)
        {
            return new byte[PreinscripcionClub.MaximoPdf + 1];
        }

        using var memoria = new MemoryStream();
        await fichero.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }

    private ObjectResult Conflicto(string? mensaje, string? motivo) =>
        Problema(StatusCodes.Status409Conflict, "No se puede preinscribir", mensaje, motivo);

    private ObjectResult Problema(int estado, string titulo, string? mensaje, string? motivo)
    {
        var problema = ProblemDetailsFactory.CreateProblemDetails(HttpContext, estado, titulo, detail: mensaje);
        problema.Extensions["motivo"] = motivo;
        return new ObjectResult(problema) { StatusCode = estado };
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "No se ha podido guardar una preinscripción del torneo {Torneo} (referencia {Referencia})")]
    private static partial void NoGuardada(ILogger logger, Exception? ex, int torneo, string? referencia);
}
