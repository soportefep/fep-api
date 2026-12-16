using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Pago con tarjeta (Redsys) de los torneos por equipos: la preinscripción del club (antes Camp_Equipos_TPV.asp, _Pago y
/// _Ok) y la cuota de cada equipo (antes Camp_Liga_TPV.asp, Camp_Liga_TPV_Pago.asp y Camp_Copa_TPV_Pago.asp / _OK) y varios equipos de
/// una federación en la Copa con un solo pedido (antes Copa_AbonoFed.asp y Copa_AbonoFed_TPV.asp). Solo
/// cuenta como pagado lo que Redsys confirma con la firma del comercio y por el importe pedido. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/equipos/pagos")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PagosEquiposController(PagoEquipos casoDeUso, IOutputCacheStore cache) : PublicoControllerBase
{
    /// <summary>
    /// Prepara el pago con tarjeta de la inscripción de una empresa en un torneo de empresas (su precio más el IVA) con un
    /// pedido nuevo, como Empr_Equipos_Resumen.asp.
    /// </summary>
    /// <param name="id">Inscripción de la empresa (<c>IdAcceso</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe esa inscripción de empresa.</response>
    /// <response code="409">Ya está pagada (<c>motivo</c> <c>ya-pagado</c>) o no se puede pagar con tarjeta (<c>no-disponible</c>).</response>
    [HttpPost("empresas/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [ProducesResponseType(typeof(PagoEquiposDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PagoEquiposDto>> PagarEmpresa(int id, CancellationToken ct) =>
        Resultado(await casoDeUso.PagarEmpresaAsync(id, ct));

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
    /// Pago de varios equipos de una federación en la Copa (antes Copa_AbonoFed.asp): las federaciones con equipos aceptados
    /// y, con <paramref name="federacion"/>, sus equipos con la cuota y si ya están pagados.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="federacion">Federación elegida (<c>IdFederacion</c>), opcional.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o no tiene equipos de federaciones (no es de la Copa).</response>
    [HttpGet("copa/{idTorneo:int}")]
    [ProducesResponseType(typeof(PagoCopaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagoCopaDto>> Copa(int idTorneo, [FromQuery] int? federacion, CancellationToken ct) =>
        await casoDeUso.CopaAsync(idTorneo, federacion, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "Este torneo no tiene pago de equipos por federación.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Prepara con un pedido nuevo el pago con tarjeta de los equipos marcados de una federación en la Copa (la suma de sus
    /// cuotas), como Copa_AbonoFed_TPV.asp.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="peticion">La federación y los equipos marcados.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Sin federación o sin equipos, o equipos que no son de esa federación.</response>
    /// <response code="404">No existe el torneo o no es de la Copa.</response>
    /// <response code="409">Alguno ya está pagado (<c>motivo</c> <c>ya-pagado</c>) o no se puede pagar con tarjeta (<c>no-disponible</c>).</response>
    [HttpPost("copa/{idTorneo:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PagoEquiposDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PagoEquiposDto>> PagarCopa(int idTorneo, [FromBody] PagarCopaDto peticion, CancellationToken ct) =>
        Resultado(await casoDeUso.PagarCopaAsync(idTorneo, peticion, ct));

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
        await ConfirmarYRefrescarAsync(peticion, ct) switch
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
        var r = await ConfirmarYRefrescarAsync(new ConfirmarPagoInscripcionDto(version, parametros, firma), ct);
        return r.Estado == EstadoPagoInscripcion.FirmaIncorrecta
            ? Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos")
            : Ok();
    }

    /// <summary>Confirma el pago y, si es el de una preinscripción, la lista de clubes deja ya de ofrecer pagarla.</summary>
    private async Task<RespuestaConfirmacionEquipos> ConfirmarYRefrescarAsync(ConfirmarPagoInscripcionDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.ConfirmarPagoAsync(peticion, ct);
        if (r.Valor is { Pagado: true, Tipo: PagoEquipos.Preinscripcion })
        {
            await cache.EvictByTagAsync(PoliticasCache.Preinscritos, CancellationToken.None);
        }

        return r;
    }

    private ActionResult<PagoEquiposDto> Resultado(RespuestaPagoEquipos r)
    {
        switch (r.Estado)
        {
            case EstadoPagoEquipos.Listo:
                return StatusCode(StatusCodes.Status201Created, r.Valor);
            case EstadoPagoEquipos.NoExiste:
                return Problem(detail: r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado");
            case EstadoPagoEquipos.DatosIncorrectos:
                return Problem(detail: r.Mensaje, statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos");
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
