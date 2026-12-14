using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Pago con tarjeta (Redsys) de los torneos por equipos: la preinscripción del club (antes Camp_Equipos_TPV.asp, _Pago y
/// _Ok) y la cuota de cada equipo (antes Camp_Liga_TPV.asp, Camp_Liga_TPV_Pago.asp y Camp_Copa_TPV_Pago.asp / _OK). Solo
/// cuenta como pagado lo que Redsys confirma con la firma del comercio y por el importe pedido. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/equipos/pagos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PagosEquiposController(PagoEquipos casoDeUso) : PublicoControllerBase
{
    /// <summary>
    /// Prepara el pago de la preinscripción de un club (su <c>Precio</c>) con un pedido nuevo: lo que hay que mandar a Redsys.
    /// </summary>
    /// <param name="id">Preinscripción (<c>IdAcceso</c>, el <c>?Id=</c> de Camp_Equipos_TPV.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe esa preinscripción.</response>
    /// <response code="409">Ya está pagada (<c>motivo</c> <c>ya-pagado</c>) o no se puede pagar con tarjeta (<c>no-disponible</c>).</response>
    [HttpPost("preinscripciones/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [ProducesResponseType(typeof(PagoEquiposDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PagoEquiposDto>> PagarPreinscripcion(int id, CancellationToken ct) =>
        Resultado(await casoDeUso.PagarPreinscripcionAsync(id, ct));

    /// <summary>
    /// Prepara el pago de la cuota de un equipo (la de su categoría en el desglose del torneo) con un pedido nuevo.
    /// </summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>, el <c>?Idequipo=</c> de Camp_Liga_TPV.asp).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe ese equipo.</response>
    /// <response code="409">Ya está pagada (<c>motivo</c> <c>ya-pagado</c>) o no se puede pagar con tarjeta (<c>no-disponible</c>).</response>
    [HttpPost("equipos/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [ProducesResponseType(typeof(PagoEquiposDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PagoEquiposDto>> PagarEquipo(int id, CancellationToken ct) =>
        Resultado(await casoDeUso.PagarEquipoAsync(id, ct));

    /// <summary>
    /// Vuelta del pago: la web manda la respuesta firmada que Redsys añade a la dirección de vuelta. Si el pago está
    /// autorizado por su importe, lo da por pagado. Se puede repetir.
    /// </summary>
    /// <param name="peticion">Los <c>Ds_SignatureVersion</c>, <c>Ds_MerchantParameters</c> y <c>Ds_Signature</c> de Redsys.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    /// <response code="404">No hay ninguna preinscripción ni equipo con ese pedido.</response>
    [HttpPost("confirmacion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PagoEquiposHechoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagoEquiposHechoDto>> Confirmar([FromBody] ConfirmarPagoInscripcionDto peticion, CancellationToken ct) =>
        await casoDeUso.ConfirmarPagoAsync(peticion, ct) switch
        {
            { Estado: EstadoPagoInscripcion.Valida, Valor: { } dto } => Ok(dto),
            { Estado: EstadoPagoInscripcion.NoExiste } => Problem(detail: "No hay ningún pago de equipos con ese pedido.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            _ => Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
        };

    /// <summary>
    /// Notificación de Redsys (la «URL de notificación» del comercio, servidor a servidor, formulario). Solo da por pagado si
    /// la firma es la del comercio y el pago está autorizado por su importe.
    /// </summary>
    /// <param name="version">Ds_SignatureVersion.</param>
    /// <param name="parametros">Ds_MerchantParameters.</param>
    /// <param name="firma">Ds_Signature.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Recibida.</response>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    [HttpPost("notificacion")]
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

    private ActionResult<PagoEquiposDto> Resultado(RespuestaPagoEquipos r)
    {
        switch (r.Estado)
        {
            case EstadoPagoEquipos.Listo:
                return StatusCode(StatusCodes.Status201Created, r.Valor);
            case EstadoPagoEquipos.NoExiste:
                return Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado");
            default:
                var problema = Problem(detail: r.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "No se puede pagar");
                if (problema is ObjectResult { Value: ProblemDetails pd })
                {
                    pd.Extensions["motivo"] = r.Estado == EstadoPagoEquipos.YaPagado ? "ya-pagado" : "no-disponible";
                }

                return problema;
        }
    }
}
