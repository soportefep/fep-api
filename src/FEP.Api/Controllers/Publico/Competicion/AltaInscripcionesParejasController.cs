using FEP.Api.Infraestructura.Cache;
using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Inscripción de una pareja en un torneo con pago por Redsys. Antes Camp_Parejas.asp (formulario), Camp_Parejas_intro.asp
/// (alta), Camp_Parejas_TPV.asp (pago), Camp_Parejas_TPV_Pago.asp (notificación) y Camp_Parejas_TPV_OK.asp (vuelta). La
/// inscripción no cuenta hasta que Redsys confirma el pago con la firma del comercio. Sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/inscripciones/parejas")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AltaInscripcionesParejasController(AltaInscripcionPareja casoDeUso, IOutputCacheStore cache) : PublicoControllerBase
{
    /// <summary>Formulario de inscripción del torneo: si se puede inscribir aquí, cuotas, años de nacimiento y textos.</summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o no es visible.</response>
    [HttpGet("torneos/{idTorneo:int}/formulario")]
    [ProducesResponseType(typeof(FormularioInscripcionParejaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FormularioInscripcionParejaDto>> Formulario(int idTorneo, CancellationToken ct) =>
        await casoDeUso.FormularioAsync(idTorneo, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "No hay ningún torneo con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// De quién es una licencia, para verlo al escribirla en el formulario. Solo con la inscripción del torneo abierta.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="licencia">Número de licencia.</param>
    /// <param name="tecnico">Es la licencia de técnico del coach; si no, la de un jugador/a.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o su inscripción no está abierta.</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpGet("torneos/{idTorneo:int}/licencias/{licencia:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [ProducesResponseType(typeof(NombreLicenciaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<NombreLicenciaDto>> Nombre(int idTorneo, int licencia, [FromQuery] bool tecnico, CancellationToken ct) =>
        await casoDeUso.NombreAsync(idTorneo, licencia, tecnico, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "No hay ningún torneo con la inscripción abierta con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Comprueba la pareja (licencias del año, DNI y fecha de nacimiento de la ficha, restricciones del torneo) y guarda la
    /// inscripción pendiente de pago. Devuelve lo que hay que mandar a Redsys para pagarla.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="peticion">Los jugadores, el coach y las observaciones.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Guardada, pendiente de pago (en silla y en las categorías de 0 €, ya hecha: sin <c>pago</c> ni código).</response>
    /// <response code="400">Faltan datos o algún jugador/a no cumple (el detalle dice qué).</response>
    /// <response code="404">No existe el torneo.</response>
    /// <response code="409">No se puede inscribir aquí ahora (<c>motivo</c>: <c>cancelado</c>, <c>cerrada</c>, <c>liga</c>, <c>web-actual</c>, <c>sin-claves</c> o <c>sin-pago</c>).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("torneos/{idTorneo:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(InscripcionParejaCreadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<InscripcionParejaCreadaDto>> Inscribir(int idTorneo, [FromBody] InscribirParejaDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.InscribirAsync(idTorneo, peticion, ct);
        if (r is { Estado: EstadoAltaInscripcion.Creada, Valor: { } dto })
        {
            if (dto.Pago is null)   // silla o 0 €: ya cuenta, así que cambia la lista de inscritos
            {
                await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);
            }

            return StatusCode(StatusCodes.Status201Created, dto);
        }

        return FalloAlta(r);
    }

    /// <summary>
    /// Parejas que están en la lista y aún no han pagado, mientras se puede pagar: las de los torneos «especiales» de menores
    /// (los TyC Premium) y las que ha inscrito su federación en la Copa por parejas. Vacía en los demás torneos.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o no es visible.</response>
    [HttpGet("torneos/{idTorneo:int}/pendientes")]
    [ProducesResponseType(typeof(IReadOnlyList<InscripcionPendienteDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<InscripcionPendienteDto>>> Pendientes(int idTorneo, CancellationToken ct) =>
        await casoDeUso.PendientesAsync(idTorneo, ct) is { } lista
            ? Ok(lista)
            : Problem(detail: "No hay ningún torneo con ese número.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    /// <summary>
    /// Pago de una de esas parejas (antes Pagar-Inscripcion.asp de la web del circuito). Devuelve lo que hay que mandar a
    /// Redsys; la inscripción cuenta cuando Redsys confirma el pago.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="id">Inscripción (<c>IdInsc</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Pago preparado.</response>
    /// <response code="404">Esa inscripción no está pendiente de pago en ese torneo.</response>
    /// <response code="409">No se puede pagar por la web (<c>motivo</c>: <c>cancelado</c>, <c>cerrada</c>, <c>sin-pago</c>, <c>web-actual</c> o <c>llamar</c>).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("torneos/{idTorneo:int}/pendientes/{id:int}/pago")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [ProducesResponseType(typeof(InscripcionParejaCreadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<InscripcionParejaCreadaDto>> PagarPendiente(int idTorneo, int id, CancellationToken ct)
    {
        var r = await casoDeUso.PagarPendienteAsync(idTorneo, id, ct);
        return r is { Estado: EstadoAltaInscripcion.Creada, Valor: { } dto } ? StatusCode(StatusCodes.Status201Created, dto) : FalloAlta(r);
    }

    /// <summary>
    /// Copa por parejas: prepara el pago de una pareja que inscribió su federación, con el código del email. Se puede repetir;
    /// la inscripción cuenta cuando Redsys confirma el pago.
    /// </summary>
    /// <param name="idTorneo">Torneo (<c>IdPrueba</c>).</param>
    /// <param name="peticion">El código de la inscripción.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Pago preparado.</response>
    /// <response code="404">No hay ninguna inscripción pendiente con ese código en ese torneo.</response>
    /// <response code="409">No se puede pagar (<c>motivo</c>: <c>pagada</c>, <c>ya-inscrito</c>, <c>revision</c>, <c>cancelado</c>, <c>cerrada</c>, <c>web-actual</c> o <c>sin-pago</c>).</response>
    /// <response code="429">Demasiadas peticiones.</response>
    [HttpPost("torneos/{idTorneo:int}/pago")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(InscripcionParejaCreadaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<InscripcionParejaCreadaDto>> PagarConCodigo(int idTorneo, [FromBody] PagarInscripcionParejaDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.PagarConCodigoAsync(idTorneo, peticion?.Codigo, ct);
        return r is { Estado: EstadoAltaInscripcion.Creada, Valor: { } dto } ? StatusCode(StatusCodes.Status201Created, dto) : FalloAlta(r);
    }

    private ObjectResult FalloAlta(RespuestaAltaInscripcion r)
    {
        var (codigo, titulo) = r.Estado switch
        {
            EstadoAltaInscripcion.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoAltaInscripcion.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
        if (r.Motivo is { } motivo && problema is ObjectResult { Value: ProblemDetails pd })
        {
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }

    /// <summary>
    /// Vuelta del pago: la web manda la respuesta firmada que Redsys añade a la dirección de vuelta. Si el pago está
    /// autorizado, da de alta la inscripción y (la primera vez) manda el resguardo por email. Se puede repetir.
    /// </summary>
    /// <param name="peticion">Los <c>Ds_SignatureVersion</c>, <c>Ds_MerchantParameters</c> y <c>Ds_Signature</c> de Redsys.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Sin firma de Redsys o con una firma que no es la del comercio.</response>
    /// <response code="404">No hay ninguna inscripción con ese pedido.</response>
    [HttpPost("pago/confirmacion")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(PagoInscripcionParejaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PagoInscripcionParejaDto>> Confirmar([FromBody] ConfirmarPagoInscripcionDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.ConfirmarPagoAsync(peticion, ct);
        await QuitarInscritosDeCacheAsync(r, ct);
        return r switch
        {
            { Estado: EstadoPagoInscripcion.Valida, Valor: { } dto } => Ok(dto),
            { Estado: EstadoPagoInscripcion.NoExiste } => Problem(detail: "No hay ninguna inscripción con ese pago.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado"),
            _ => Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos"),
        };
    }

    /// <summary>
    /// Notificación de Redsys (la «URL de notificación» del comercio, servidor a servidor, formulario). Solo da por pagada la
    /// inscripción si la firma es la del comercio y el pago está autorizado por su importe.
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
        await QuitarInscritosDeCacheAsync(r, ct);
        return r.Estado == EstadoPagoInscripcion.FirmaIncorrecta
            ? Problem(detail: "La respuesta del pago no es válida.", statusCode: StatusCodes.Status400BadRequest, title: "Datos incorrectos")
            : Ok();
    }

    /// <summary>Que la lista de inscritos enseñe ya la pareja pagada, no dentro de unos minutos.</summary>
    private async Task QuitarInscritosDeCacheAsync(RespuestaPagoInscripcion r, CancellationToken ct)
    {
        if (r.Valor is { Pagada: true })
        {
            await cache.EvictByTagAsync(PoliticasCache.Inscritos, ct);
        }
    }
}
