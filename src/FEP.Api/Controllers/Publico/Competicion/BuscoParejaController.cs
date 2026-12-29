using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// «Busco pareja» de los torneos de menores (antes Busco-Pareja, Contactar-BuscoPareja y Acceso-BuscoPareja de la web
/// de menores): lista pública, alta, contacto por correo (sin publicar el contacto) y cambios o baja con la clave
/// personal de la licencia. Sin caché: la lista cambia con cada alta. Las escrituras tienen su propio límite por IP.
/// </summary>
[Route(RutasApi.Publico + "/competicion/torneos/{idTorneo:int}/busco-pareja")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BuscoParejaController(BuscoPareja casoDeUso) : PublicoControllerBase
{
    /// <summary>
    /// Jugadores que buscan pareja en el torneo (género, categoría, licencia, nombre, lado, provincia y observaciones;
    /// nunca el email), si se admiten altas (<c>abierto</c>: torneo de menores con la inscripción abierta) y las
    /// opciones del formulario.
    /// </summary>
    /// <param name="idTorneo">Torneo (IdPrueba).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe el torneo o no es visible.</response>
    [HttpGet]
    [ProducesResponseType(typeof(BuscoParejaTorneoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BuscoParejaTorneoDto>> Lista(int idTorneo, CancellationToken ct) =>
        Responder(await casoDeUso.ListaAsync(idTorneo, ct));

    /// <summary>Alta en la lista. Pide la clave personal de la licencia (la de «Solicita tu clave»).</summary>
    /// <param name="idTorneo">Torneo (IdPrueba).</param>
    /// <param name="alta">Licencia, clave, categoría, lado, provincia, email y observaciones (públicas).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="201">Alta hecha: el jugador tal como sale en la lista.</response>
    /// <response code="400">Falta un dato o no es válido.</response>
    /// <response code="403">La clave no es la de esa licencia.</response>
    /// <response code="404">No existe el torneo.</response>
    /// <response code="409">El torneo no es de menores o la inscripción está cerrada, o la licencia ya está en la lista o inscrita en el torneo.</response>
    /// <response code="429">Demasiadas peticiones seguidas.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BuscoPareja)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(JugadorBuscoParejaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<JugadorBuscoParejaDto>> Alta(int idTorneo, [FromBody] AltaBuscoParejaDto alta, CancellationToken ct)
    {
        var r = await casoDeUso.AltaAsync(idTorneo, alta, ct);
        return r.Estado == EstadoBuscoPareja.Ok ? StatusCode(StatusCodes.Status201Created, r.Valor) : Responder(r);
    }

    /// <summary>Datos de un alta (con su email) para modificarla. Solo con la clave personal de su licencia.</summary>
    /// <param name="idTorneo">Torneo (IdPrueba).</param>
    /// <param name="id">Alta.</param>
    /// <param name="peticion">Clave personal.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="403">La clave no es la de esa licencia.</response>
    /// <response code="404">No existe el alta en ese torneo.</response>
    /// <response code="409">El alta ya no está en la lista (inscrito o baja).</response>
    [HttpPost("{id:int}/acceso")]
    [EnableRateLimiting(PoliticasLimite.BuscoPareja)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AltaBuscoParejaDatosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AltaBuscoParejaDatosDto>> Acceso(int idTorneo, int id, [FromBody] ClaveBuscoParejaDto peticion, CancellationToken ct) =>
        Responder(await casoDeUso.AccesoAsync(idTorneo, id, peticion?.Clave, ct));

    /// <summary>Cambia categoría, lado, provincia, email y observaciones de un alta (con la clave personal).</summary>
    /// <param name="idTorneo">Torneo (IdPrueba).</param>
    /// <param name="id">Alta.</param>
    /// <param name="cambio">Clave y datos nuevos.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta un dato o no es válido.</response>
    /// <response code="403">La clave no es la de esa licencia.</response>
    /// <response code="404">No existe el alta en ese torneo.</response>
    /// <response code="409">El alta ya no está en la lista.</response>
    [HttpPut("{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BuscoPareja)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AltaBuscoParejaDatosDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AltaBuscoParejaDatosDto>> Modificar(int idTorneo, int id, [FromBody] ModificarBuscoParejaDto cambio, CancellationToken ct) =>
        Responder(await casoDeUso.ModificarAsync(idTorneo, id, cambio, ct));

    /// <summary>Saca un alta de la lista (con la clave personal).</summary>
    /// <param name="idTorneo">Torneo (IdPrueba).</param>
    /// <param name="id">Alta.</param>
    /// <param name="peticion">Clave personal.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="204">Baja hecha.</response>
    /// <response code="403">La clave no es la de esa licencia.</response>
    /// <response code="404">No existe el alta en ese torneo.</response>
    /// <response code="409">El alta ya no está en la lista.</response>
    [HttpPost("{id:int}/baja")]
    [EnableRateLimiting(PoliticasLimite.BuscoPareja)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Baja(int idTorneo, int id, [FromBody] ClaveBuscoParejaDto peticion, CancellationToken ct)
    {
        var r = await casoDeUso.BajaAsync(idTorneo, id, peticion?.Clave, ct);
        return r.Estado == EstadoBuscoPareja.Ok ? NoContent() : Responder(r).Result!;
    }

    /// <summary>
    /// Manda al jugador un correo con la licencia, el nombre, el email y el mensaje de quien contacta (no se publican);
    /// la respuesta le llega directamente. Como mucho un contacto al día a la misma persona, 10 al día por licencia o
    /// email y 30 al día a un mismo jugador.
    /// </summary>
    /// <param name="idTorneo">Torneo (IdPrueba).</param>
    /// <param name="id">Alta del jugador con quien se quiere contactar.</param>
    /// <param name="contacto">Licencia, su clave personal, email y mensaje de quien contacta (y el campo trampa <c>web</c>, vacío).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="202">Correo enviado.</response>
    /// <response code="400">Falta un dato o no es válido.</response>
    /// <response code="403">La clave no es la de la licencia de quien contacta.</response>
    /// <response code="404">No existe el alta en ese torneo.</response>
    /// <response code="409">El jugador ya no busca pareja o la inscripción está cerrada.</response>
    /// <response code="429">Demasiados contactos (por minuto desde la IP, o en 24 horas) o claves equivocadas.</response>
    /// <response code="503">No se ha podido enviar el correo.</response>
    [HttpPost("{id:int}/contacto")]
    [EnableRateLimiting(PoliticasLimite.BuscoPareja)]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Contactar(int idTorneo, int id, [FromBody] ContactoBuscoParejaDto contacto, CancellationToken ct)
    {
        var r = await casoDeUso.ContactarAsync(idTorneo, id, contacto, ct);
        return r.Estado == EstadoBuscoPareja.Ok ? Accepted() : Responder(r).Result!;
    }

    private ActionResult<T> Responder<T>(RespuestaBuscoPareja<T> r)
    {
        if (r.Estado == EstadoBuscoPareja.Ok)
        {
            return Ok(r.Valor);
        }

        if (r.Estado == EstadoBuscoPareja.Invalido && r.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoBuscoPareja.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoBuscoPareja.ClaveIncorrecta => (StatusCodes.Status403Forbidden, "Clave incorrecta"),
            EstadoBuscoPareja.Limite => (StatusCodes.Status429TooManyRequests, "Demasiados contactos"),
            EstadoBuscoPareja.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            EstadoBuscoPareja.CorreoNoDisponible => (StatusCodes.Status503ServiceUnavailable, "Correo no disponible"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        return Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
    }
}
