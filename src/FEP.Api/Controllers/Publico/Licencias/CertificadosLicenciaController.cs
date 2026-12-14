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
/// Solicitud de certificados (de licencia, resultados, ranking, sanciones u otros) con pago por Redsys. Antes
/// Certificados.asp (formulario), Certificado_Intro.asp (alta), Certificado_TPV.asp (pago), Certificado_Pago.asp
/// (notificación) y Certificado_OK.asp (vuelta). Solo cuenta como pagada con la respuesta firmada de Redsys. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/licencias/certificados")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CertificadosLicenciaController(SolicitudCertificado casoDeUso) : PublicoControllerBase
{
    /// <summary>Tipos de certificado y de solicitante, años que se pueden pedir, precios y si se puede pedir aquí.</summary>
    [HttpGet("formulario")]
    [ProducesResponseType(typeof(FormularioCertificadosDto), StatusCodes.Status200OK)]
    public ActionResult<FormularioCertificadosDto> Formulario() => Ok(casoDeUso.Formulario());

    /// <summary>
    /// Comprueba la solicitud (tipo, persona por su licencia o club, tutor/a si es menor, contacto), calcula el precio
    /// (federado o no este año) y la guarda pendiente de pago. Devuelve el nombre de quien lo pide y lo que hay que mandar a Redsys.
    /// </summary>
    /// <param name="peticion">La solicitud.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Guardada, pendiente de pago.</response>
    /// <response code="400">Faltan datos o no son válidos (el detalle dice qué).</response>
    /// <response code="409">No se puede pedir aquí ahora (pasarela sin configurar).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoSolicitadoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoSolicitadoDto>> Solicitar([FromBody] SolicitarCertificadoDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.SolicitarAsync(peticion, ct);
        return r switch
        {
            { Estado: EstadoSolicitudCertificado.Creada, Valor: { } dto } => StatusCode(StatusCodes.Status201Created, dto),
            { Estado: EstadoSolicitudCertificado.DatosIncorrectos } => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
            _ => Problem(detail: r.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "No disponible"),
        };
    }

    /// <summary>
    /// Vuelta del pago: la web manda la respuesta firmada que Redsys añade a la dirección de vuelta. Si el pago está
    /// autorizado, la solicitud queda pagada y (la primera vez) se avisa por email. Se puede repetir.
    /// </summary>
    /// <param name="peticion">Los <c>Ds_SignatureVersion</c>, <c>Ds_MerchantParameters</c> y <c>Ds_Signature</c> de Redsys.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    /// <response code="404">No hay ninguna solicitud con ese pedido.</response>
    [HttpPost("pago/confirmacion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PagoCertificadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagoCertificadoDto>> Confirmar([FromBody] ConfirmarPagoInscripcionDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.ConfirmarPagoAsync(peticion, ct);
        return r switch
        {
            { Estado: EstadoPagoInscripcion.Valida, Valor: { } dto } => Ok(dto),
            { Estado: EstadoPagoInscripcion.NoExiste } => Problem(detail: "No hay ninguna solicitud de certificado con ese pago.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            _ => Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
        };
    }

    /// <summary>
    /// Notificación de Redsys (servidor a servidor, formulario). Solo da por pagada la solicitud si la firma es la del
    /// comercio y el pago está autorizado por su importe.
    /// </summary>
    /// <param name="version">Ds_SignatureVersion.</param>
    /// <param name="parametros">Ds_MerchantParameters.</param>
    /// <param name="firma">Ds_Signature.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Recibida.</response>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    [HttpPost("pago/notificacion")]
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
}
