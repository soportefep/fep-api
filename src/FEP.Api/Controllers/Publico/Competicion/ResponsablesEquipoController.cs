using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Firma de las autorizaciones y certificado del capitán/a y de los coach de un equipo y de los jueces-árbitros de un
/// torneo por equipos. Antes Camp_Equipos_Firmar_Capitan/Coach/Arbitros_Acceso.asp, sus páginas de firma y sus PDF de
/// gestion/ (que daban el certificado con el DNI a cualquiera). El capitán/a entra con el código del equipo; el coach y el
/// juez-árbitro, con la clave personal de su licencia. Por POST (ni el código ni la clave van en la dirección), sin caché.
/// </summary>
[Route(RutasApi.Publico + "/competicion/responsables")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ResponsablesEquipoController(ResponsablesEquipo casoDeUso) : PublicoControllerBase
{
    /// <summary>El capitán/a de un equipo: nombre, torneo, si ha firmado y si aún se puede firmar.</summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe ese equipo.</response>
    [HttpGet("capitan/{id:int}")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<ActionResult<AutorizacionesResponsableDto>> Capitan(int id, CancellationToken ct) => ConsultarAsync(RolResponsable.Capitan, id, 0, ct);

    /// <summary>Un coach de un equipo: nombre, torneo, si ha firmado y si aún se puede firmar.</summary>
    /// <param name="id">Equipo inscrito (<c>IdEquipo</c>).</param>
    /// <param name="hueco">Cuál de los coach del equipo (1 a 5).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe ese equipo o no tiene ese coach.</response>
    [HttpGet("coach/{id:int}/{hueco:int}")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<ActionResult<AutorizacionesResponsableDto>> Coach(int id, int hueco, CancellationToken ct) => ConsultarAsync(RolResponsable.Coach, id, hueco, ct);

    /// <summary>Un juez-árbitro asignado a un torneo: nombre, torneo, si ha firmado y si aún se puede firmar.</summary>
    /// <param name="id">Asignación del juez-árbitro al torneo (<c>IdJuez</c>, el de la ficha del torneo).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe esa asignación.</response>
    [HttpGet("arbitros/{id:int}")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<ActionResult<AutorizacionesResponsableDto>> Arbitro(int id, CancellationToken ct) => ConsultarAsync(RolResponsable.Arbitro, id, 0, ct);

    /// <summary>El coach de una pareja: nombre, torneo, si ha firmado y si aún se puede firmar.</summary>
    /// <param name="id">Inscripción de una pareja en la que es coach (<c>IdInsc</c>, el de los inscritos del torneo).</param>
    /// <param name="puesto">Si es el primer coach de la pareja (1, si no se dice) o el segundo (2, torneos de menores).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="404">No existe esa inscripción o no tiene ese coach.</response>
    [HttpGet("coach-pareja/{id:int}")]
    [HttpGet("coach-pareja/{id:int}/{puesto:int}")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<ActionResult<AutorizacionesResponsableDto>> CoachPareja(int id, CancellationToken ct, int puesto = 1) => ConsultarAsync(RolResponsable.CoachPareja, id, puesto, ct);

    /// <summary>
    /// Firma las autorizaciones del coach de una pareja con la clave personal de su licencia de técnico. Queda firmado en
    /// todas las parejas del torneo de las que es coach.
    /// </summary>
    /// <param name="id">Inscripción de una pareja en la que es coach.</param>
    /// <param name="puesto">Si es el primer coach de la pareja (1, si no se dice) o el segundo (2, torneos de menores).</param>
    /// <param name="firma">Clave y respuestas a las cláusulas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta aceptar la protección de datos o responder a la cesión de imágenes.</response>
    /// <response code="403">La clave no es la de su licencia de técnico.</response>
    /// <response code="404">No existe esa inscripción o no tiene coach.</response>
    /// <response code="409">Fuera de plazo (<c>motivo</c>: <c>plazo-cerrado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("coach-pareja/{id:int}/firma")]
    [HttpPost("coach-pareja/{id:int}/{puesto:int}/firma")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AutorizacionesResponsableDto>> FirmarCoachPareja(int id, [FromBody] FirmaResponsableDto firma, CancellationToken ct, int puesto = 1) =>
        Respuesta(await casoDeUso.FirmarAsync(RolResponsable.CoachPareja, id, puesto, firma, ct));

    /// <summary>Firma las autorizaciones del capitán/a con el código del equipo.</summary>
    /// <param name="id">Equipo inscrito.</param>
    /// <param name="firma">Código del equipo y respuestas a las cláusulas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código, aceptar la protección de datos o responder a la cesión de imágenes.</response>
    /// <response code="403">El código no es el del equipo.</response>
    /// <response code="404">No existe ese equipo.</response>
    /// <response code="409">Fuera de plazo (<c>motivo</c>: <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados para ese equipo.</response>
    [HttpPost("capitan/{id:int}/firma")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AutorizacionesResponsableDto>> FirmarCapitan(int id, [FromBody] FirmaResponsableDto firma, CancellationToken ct) =>
        Respuesta(await casoDeUso.FirmarAsync(RolResponsable.Capitan, id, 0, firma, ct));

    /// <summary>
    /// Firma las autorizaciones de un coach con la clave personal de su licencia de técnico. Queda firmado en todos los
    /// equipos del torneo donde es coach.
    /// </summary>
    /// <param name="id">Equipo inscrito.</param>
    /// <param name="hueco">Cuál de los coach del equipo (1 a 5).</param>
    /// <param name="firma">Clave y respuestas a las cláusulas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta aceptar la protección de datos o responder a la cesión de imágenes.</response>
    /// <response code="403">La clave no es la de su licencia de técnico.</response>
    /// <response code="404">No existe ese equipo o no tiene ese coach.</response>
    /// <response code="409">Fuera de plazo (<c>motivo</c>: <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("coach/{id:int}/{hueco:int}/firma")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AutorizacionesResponsableDto>> FirmarCoach(int id, int hueco, [FromBody] FirmaResponsableDto firma, CancellationToken ct) =>
        Respuesta(await casoDeUso.FirmarAsync(RolResponsable.Coach, id, hueco, firma, ct));

    /// <summary>Firma las autorizaciones de un juez-árbitro con la clave personal de su licencia de juez-árbitro.</summary>
    /// <param name="id">Asignación del juez-árbitro al torneo (<c>IdJuez</c>).</param>
    /// <param name="firma">Clave y respuestas a las cláusulas.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta aceptar la protección de datos o responder a la cesión de imágenes.</response>
    /// <response code="403">La clave no es la de su licencia de juez-árbitro.</response>
    /// <response code="404">No existe esa asignación.</response>
    /// <response code="409">Fuera de plazo (<c>motivo</c>: <c>inscripcion-abierta</c> o <c>plazo-cerrado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("arbitros/{id:int}/firma")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(AutorizacionesResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AutorizacionesResponsableDto>> FirmarArbitro(int id, [FromBody] FirmaResponsableDto firma, CancellationToken ct) =>
        Respuesta(await casoDeUso.FirmarAsync(RolResponsable.Arbitro, id, 0, firma, ct));

    /// <summary>Datos del certificado del capitán/a (con su DNI): con el código del equipo, firmado y con el torneo sorteado.</summary>
    /// <param name="id">Equipo inscrito.</param>
    /// <param name="peticion">Código del equipo (en <c>clave</c>).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="400">Falta el código.</response>
    /// <response code="403">El código no es el del equipo.</response>
    /// <response code="404">No existe ese equipo.</response>
    /// <response code="409">Aún no (<c>motivo</c>: <c>inscripcion-abierta</c>, <c>sin-firmar</c>, <c>plazo-firma-cerrado</c>, <c>sin-sorteo</c> o <c>cancelado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiados códigos equivocados.</response>
    [HttpPost("capitan/{id:int}/certificado")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoResponsableDto>> CertificadoCapitan(int id, [FromBody] ClaveCertificadoDto peticion, CancellationToken ct) =>
        Respuesta(await casoDeUso.CertificadoAsync(RolResponsable.Capitan, id, 0, peticion?.Clave, ct));

    /// <summary>Datos del certificado de un coach (con su DNI y su licencia de técnico): con su clave, firmado y con el torneo sorteado.</summary>
    /// <param name="id">Equipo inscrito.</param>
    /// <param name="hueco">Cuál de los coach del equipo (1 a 5).</param>
    /// <param name="peticion">Clave personal de su licencia de técnico.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="403">La clave no es la de su licencia de técnico.</response>
    /// <response code="404">No existe ese equipo o no tiene ese coach.</response>
    /// <response code="409">Aún no (<c>motivo</c>: <c>inscripcion-abierta</c>, <c>sin-firmar</c>, <c>plazo-firma-cerrado</c>, <c>sin-sorteo</c> o <c>cancelado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("coach/{id:int}/{hueco:int}/certificado")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoResponsableDto>> CertificadoCoach(int id, int hueco, [FromBody] ClaveCertificadoDto peticion, CancellationToken ct) =>
        Respuesta(await casoDeUso.CertificadoAsync(RolResponsable.Coach, id, hueco, peticion?.Clave, ct));

    /// <summary>Datos del certificado del coach de una pareja (con su DNI y su licencia de técnico): con su clave, firmado y con el torneo sorteado.</summary>
    /// <param name="id">Inscripción de una pareja en la que es coach.</param>
    /// <param name="puesto">Si es el primer coach de la pareja (1, si no se dice) o el segundo (2, torneos de menores).</param>
    /// <param name="peticion">Clave personal de su licencia de técnico.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="403">La clave no es la de su licencia de técnico.</response>
    /// <response code="404">No existe esa inscripción o no tiene coach.</response>
    /// <response code="409">Aún no (<c>motivo</c>: <c>inscripcion-abierta</c>, <c>sin-firmar</c>, <c>plazo-firma-cerrado</c>, <c>sin-sorteo</c> o <c>cancelado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("coach-pareja/{id:int}/certificado")]
    [HttpPost("coach-pareja/{id:int}/{puesto:int}/certificado")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoResponsableDto>> CertificadoCoachPareja(int id, [FromBody] ClaveCertificadoDto peticion, CancellationToken ct, int puesto = 1) =>
        Respuesta(await casoDeUso.CertificadoAsync(RolResponsable.CoachPareja, id, puesto, peticion?.Clave, ct));

    /// <summary>Datos del certificado de un juez-árbitro (con su DNI y su licencia): con su clave, firmado y con el torneo sorteado.</summary>
    /// <param name="id">Asignación del juez-árbitro al torneo (<c>IdJuez</c>).</param>
    /// <param name="peticion">Clave personal de su licencia de juez-árbitro.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="403">La clave no es la de su licencia de juez-árbitro.</response>
    /// <response code="404">No existe esa asignación.</response>
    /// <response code="409">Aún no (<c>motivo</c>: <c>inscripcion-abierta</c>, <c>sin-firmar</c>, <c>plazo-firma-cerrado</c>, <c>sin-sorteo</c> o <c>cancelado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("arbitros/{id:int}/certificado")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoResponsableDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoResponsableDto>> CertificadoArbitro(int id, [FromBody] ClaveCertificadoDto peticion, CancellationToken ct) =>
        Respuesta(await casoDeUso.CertificadoAsync(RolResponsable.Arbitro, id, 0, peticion?.Clave, ct));

    private async Task<ActionResult<AutorizacionesResponsableDto>> ConsultarAsync(RolResponsable rol, int id, int hueco, CancellationToken ct) =>
        await casoDeUso.ConsultarAsync(rol, id, hueco, ct) is { } dto
            ? Ok(dto)
            : Problem(detail: "No lo encontramos: entra desde el enlace de la ficha del torneo.", statusCode: StatusCodes.Status404NotFound, title: "No encontrado");

    private ActionResult<T> Respuesta<T>(RespuestaResponsable<T> r) where T : class
    {
        if (r.Estado == EstadoFirma.Ok)
        {
            return Ok(r.Valor);
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoFirma.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoFirma.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoFirma.ClaveIncorrecta => (StatusCodes.Status403Forbidden, "Clave incorrecta"),
            EstadoFirma.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
        if (r.Motivo is { } motivo && problema is ObjectResult { Value: ProblemDetails pd })
        {
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }
}
