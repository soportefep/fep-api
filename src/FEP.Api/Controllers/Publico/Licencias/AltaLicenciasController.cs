using System.Text.Json;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using FEP.Contracts.Competicion;
using FEP.Contracts.Licencias;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Licencias;

/// <summary>
/// Licencias que se piden y pagan en la web: alta de la licencia de jugador de La Rioja y renovación con el número de licencia y la clave personal
/// (antes Licencias_TuLicencia.asp y Licencias_RenovarJugador.asp). Las de silla las tramita cada
/// federación autonómica. Con tarjeta, el pago va por Redsys y se confirma con la firma del comercio. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/licencias")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AltaLicenciasController(AltaLicencias casoDeUso) : PublicoControllerBase
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>La licencia de jugador y si se puede renovar en la web (con la clave personal).</summary>
    /// <param name="peticion">Licencia y clave personal.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Faltan la licencia o la clave.</response>
    /// <response code="401">La licencia o la clave no son correctas.</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("renovacion/consulta")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(LicenciaRenovableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LicenciaRenovableDto>> Consultar([FromBody] AccesoLicenciaDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.ConsultarAsync(peticion, ct);
        return r.Estado == EstadoAltaLicencia.Hecha && r.Valor is { } dto ? Ok(dto) : Fallo(r.Estado, r.Mensaje);
    }

    /// <summary>
    /// Renueva la licencia de jugador (<c>multipart/form-data</c>): <c>datos</c> en JSON (<see cref="RenovarLicenciaDto"/>) y,
    /// con transferencia, <c>justificante</c> (PDF, JPG o PNG, 5 MB como mucho). Con tarjeta devuelve el formulario de Redsys.
    /// </summary>
    /// <param name="datos">Licencia, clave y forma de pago, en JSON.</param>
    /// <param name="justificante">Justificante de la transferencia.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Pedida: importe y, con tarjeta, el formulario de pago.</response>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="401">La licencia o la clave no son correctas.</response>
    /// <response code="409">No se puede renovar en la web (ya renovada, la gestiona su federación, sin tarifa o sin pasarela).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("renovacion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AltaLicencias.MaximoJustificante + 512 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = AltaLicencias.MaximoJustificante + 512 * 1024)]
    [ProducesResponseType(typeof(LicenciaPedidaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Renovar([FromForm] string? datos, IFormFile? justificante, CancellationToken ct)
    {
        RenovarLicenciaDto? peticion;
        try
        {
            peticion = string.IsNullOrWhiteSpace(datos) ? null : JsonSerializer.Deserialize<RenovarLicenciaDto>(datos, Json);
        }
        catch (JsonException)
        {
            peticion = null;
        }

        var archivo = await LeerAsync(justificante, ct);
        var r = await casoDeUso.RenovarAsync(peticion, archivo, ct);
        return r.Estado == EstadoAltaLicencia.Hecha ? StatusCode(StatusCodes.Status201Created, r.Valor) : Fallo(r.Estado, r.Mensaje).Result!;
    }

    /// <summary>El formulario de alta de la licencia de jugador de La Rioja: temporada, tarifas, clubes y formas de pago.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("alta/formulario")]
    [ProducesResponseType(typeof(FormularioAltaLicenciaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FormularioAltaLicenciaDto>> FormularioAlta(CancellationToken ct) => Ok(await casoDeUso.FormularioAltaAsync(ct));

    /// <summary>
    /// Alta de la licencia de jugador de La Rioja: con tarjeta devuelve el formulario de Redsys; por transferencia hay que
    /// adjuntar el justificante (PDF, JPG o PNG, 5 MB como mucho).
    /// </summary>
    /// <param name="datos">Datos de la persona, club y forma de pago, en JSON.</param>
    /// <param name="justificante">Justificante de la transferencia.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Pedida: número de licencia, importe y, con tarjeta, el formulario de pago.</response>
    /// <response code="400">Faltan datos, no valen o no coinciden con los de la federación.</response>
    /// <response code="409">No se puede dar de alta en la web (ya ha tenido licencia, sin tarifa, sin forma de pago o fuera de plazo).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("alta")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(AltaLicencias.MaximoJustificante + 512 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = AltaLicencias.MaximoJustificante + 512 * 1024)]
    [ProducesResponseType(typeof(LicenciaPedidaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Alta([FromForm] string? datos, IFormFile? justificante, CancellationToken ct)
    {
        AltaLicenciaJugadorDto? peticion;
        try
        {
            peticion = string.IsNullOrWhiteSpace(datos) ? null : JsonSerializer.Deserialize<AltaLicenciaJugadorDto>(datos, Json);
        }
        catch (JsonException)
        {
            peticion = null;
        }

        var r = await casoDeUso.AltaAsync(peticion, await LeerAsync(justificante, ct), ct);
        return r.Estado == EstadoAltaLicencia.Hecha ? StatusCode(StatusCodes.Status201Created, r.Valor) : Fallo(r.Estado, r.Mensaje).Result!;
    }

    /// <summary>Alta y renovación de los clubes de La Rioja: temporada, precio y clubes que ya constan.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("clubes/formulario")]
    [ProducesResponseType(typeof(FormularioClubDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<FormularioClubDto>> FormularioClub(CancellationToken ct) => Ok(await casoDeUso.FormularioClubAsync(ct));

    /// <summary>Renovación anual de un club de La Rioja que ya consta. Devuelve el formulario de pago de Redsys.</summary>
    /// <param name="peticion">Datos del club y persona de contacto.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Guardado y pendiente de pago.</response>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="409">Ya está renovado, o aún no se puede pedir.</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("clubes/renovacion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ClubPedidoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> RenovarClub([FromBody] RenovarClubDto peticion, CancellationToken ct) =>
        RespuestaDeClub(await casoDeUso.RenovarClubAsync(peticion, ct));

    /// <summary>Alta de un club de La Rioja que no consta. Devuelve el formulario de pago de Redsys.</summary>
    /// <param name="peticion">Datos del club y persona de contacto.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Guardado y pendiente de pago.</response>
    /// <response code="400">Faltan datos o no valen.</response>
    /// <response code="409">Ya consta ese club, o aún no se puede pedir.</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("clubes/alta")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(ClubPedidoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> AltaClub([FromBody] AltaClubDto peticion, CancellationToken ct) =>
        RespuestaDeClub(await casoDeUso.AltaClubAsync(peticion, ct));

    /// <summary>
    /// Respuesta de Redsys que trae la web al volver del pago (los <c>Ds_*</c> de la URL): si la firma es la del comercio y está
    /// autorizado por su importe, da la licencia por pagada. Se puede repetir.
    /// </summary>
    /// <param name="peticion">Los <c>Ds_SignatureVersion</c>, <c>Ds_MerchantParameters</c> y <c>Ds_Signature</c> de Redsys.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    /// <response code="404">No hay ninguna licencia con ese pedido.</response>
    [HttpPost("pagos/confirmacion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PagoLicenciaHechoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagoLicenciaHechoDto>> Confirmar([FromBody] ConfirmarPagoInscripcionDto peticion, CancellationToken ct) =>
        await casoDeUso.ConfirmarPagoAsync(peticion, ct) switch
        {
            { Estado: EstadoPagoInscripcion.Valida, Valor: { } dto } => Ok(dto),
            { Estado: EstadoPagoInscripcion.NoExiste } => Problem(detail: "No hay ninguna licencia ni club con ese pedido.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            _ => Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
        };

    /// <summary>
    /// Notificación de Redsys (la «URL de notificación» del comercio, servidor a servidor, formulario). Solo da por pagada la
    /// licencia si la firma es la del comercio y el pago está autorizado por su importe.
    /// </summary>
    /// <param name="version">Ds_SignatureVersion.</param>
    /// <param name="parametros">Ds_MerchantParameters.</param>
    /// <param name="firma">Ds_Signature.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Recibida.</response>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    [HttpPost("pagos/notificacion")]
    [Consumes("application/x-www-form-urlencoded")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Notificacion(
        [FromForm(Name = "Ds_SignatureVersion")] string? version, [FromForm(Name = "Ds_MerchantParameters")] string? parametros,
        [FromForm(Name = "Ds_Signature")] string? firma, CancellationToken ct)
    {
        var r = await casoDeUso.ConfirmarPagoAsync(new ConfirmarPagoInscripcionDto(version, parametros, firma), ct);
        return r.Estado == EstadoPagoInscripcion.FirmaIncorrecta
            ? Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos")
            : Ok();
    }

    private IActionResult RespuestaDeClub(RespuestaClub r) =>
        r.Estado == EstadoAltaLicencia.Hecha ? StatusCode(StatusCodes.Status201Created, r.Valor) : Fallo(r.Estado, r.Mensaje).Result!;

    private static async Task<byte[]?> LeerAsync(IFormFile? justificante, CancellationToken ct)
    {
        if (justificante is not { Length: > 0 })
        {
            return null;
        }

        if (justificante.Length > AltaLicencias.MaximoJustificante)
        {
            return new byte[AltaLicencias.MaximoJustificante + 1];   // que el caso de uso diga que es demasiado grande
        }

        using var memoria = new MemoryStream();
        await justificante.CopyToAsync(memoria, ct);
        return memoria.ToArray();
    }

    private ActionResult<LicenciaRenovableDto> Fallo(EstadoAltaLicencia estado, string? mensaje) => estado switch
    {
        EstadoAltaLicencia.ClaveIncorrecta => Problem(detail: mensaje, statusCode: StatusCodes.Status401Unauthorized, title: "Acceso incorrecto"),
        EstadoAltaLicencia.NoExiste => Problem(detail: mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
        EstadoAltaLicencia.DatosIncorrectos => Problem(detail: mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
        _ => Problem(detail: mensaje, statusCode: StatusCodes.Status409Conflict, title: "No se puede pedir"),
    };
}
