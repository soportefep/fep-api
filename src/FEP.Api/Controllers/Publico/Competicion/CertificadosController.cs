using FEP.Api.Infraestructura.Limites;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Competicion;

/// <summary>
/// Certificados de participación de los torneos por equipos y por parejas (antes Camp_Equipos_Certificado_Acceso.asp y
/// gestion/Certificado_Torneo_Equipos_PDF.asp). Devuelven datos personales (DNI): solo con la clave personal de la
/// licencia, por POST (la clave nunca en la dirección), sin caché y con el límite de búsquedas sensibles por IP más un
/// máximo de claves equivocadas por licencia.
/// </summary>
[Route(RutasApi.Publico + "/competicion/certificados")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CertificadosController(CertificadoParticipacion casoDeUso) : PublicoControllerBase
{
    /// <summary>
    /// Datos del certificado de participación de un jugador inscrito en un torneo por equipos (nombre, DNI, licencia,
    /// torneo, temporada, lugar y fechas). Solo con la clave personal de su licencia, cuando ha cerrado la inscripción y
    /// el jugador ha firmado la aceptación.
    /// </summary>
    /// <param name="id">Jugador inscrito (<c>IdTJ</c>, el <c>?Id=</c> de la web antigua).</param>
    /// <param name="peticion">Clave personal de la licencia.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="403">La clave no es la de su licencia.</response>
    /// <response code="404">No existe ese jugador inscrito.</response>
    /// <response code="409">Aún no se puede (<c>motivo</c>: <c>inscripcion-abierta</c>, <c>sin-firmar</c>, <c>plazo-firma-cerrado</c>, <c>sin-sorteo</c> o <c>cancelado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("equipos/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoParticipacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoParticipacionDto>> Equipos(int id, [FromBody] ClaveCertificadoDto peticion, CancellationToken ct) =>
        Respuesta(await casoDeUso.ObtenerAsync(id, peticion?.Clave, ct));

    /// <summary>
    /// Datos del certificado de participación de uno de los dos jugadores de una pareja inscrita (antes
    /// Camp_Parejas_DescargarCertificado.asp). El jugador da su número de licencia y su clave personal; las mismas reglas
    /// que en equipos (inscripción cerrada y cláusulas de la inscripción firmadas a tiempo).
    /// </summary>
    /// <param name="id">Pareja inscrita (<c>IdInsc</c>, el <c>?idinscripcion=</c> de la web antigua).</param>
    /// <param name="peticion">Licencia y clave personal del jugador.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="403">La licencia no es de esa pareja o la clave no es la suya.</response>
    /// <response code="404">No existe esa pareja inscrita.</response>
    /// <response code="409">Aún no se puede (<c>motivo</c>: <c>inscripcion-abierta</c>, <c>sin-firmar</c>, <c>plazo-firma-cerrado</c>, <c>sin-sorteo</c> o <c>cancelado</c>).</response>
    /// <response code="429">Demasiadas peticiones, o demasiadas claves equivocadas para esa licencia.</response>
    [HttpPost("parejas/{id:int}")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(CertificadoParticipacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CertificadoParticipacionDto>> Parejas(int id, [FromBody] ClaveCertificadoParejaDto peticion, CancellationToken ct) =>
        Respuesta(await casoDeUso.ObtenerParejaAsync(id, peticion?.Licencia, peticion?.Clave, ct));

    private ActionResult<CertificadoParticipacionDto> Respuesta(RespuestaCertificado r)
    {
        if (r.Estado == EstadoCertificado.Ok)
        {
            return Ok(r.Valor);
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoCertificado.NoExiste => (StatusCodes.Status404NotFound, "No encontrado"),
            EstadoCertificado.ClaveIncorrecta => (StatusCodes.Status403Forbidden, "Clave incorrecta"),
            EstadoCertificado.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status409Conflict, "No disponible"),
        };
        var problema = Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
        if (r.Motivo is { } motivo && problema is ObjectResult { Value: ProblemDetails pd })
        {
            // inscripcion-abierta o sin-firmar: la web enlaza la firma de las autorizaciones si faltan.
            pd.Extensions["motivo"] = motivo;
        }
        return problema;
    }
}
