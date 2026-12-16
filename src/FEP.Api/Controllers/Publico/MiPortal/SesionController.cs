using FEP.Api.Infraestructura.Limites;
using FEP.Api.Seguridad;
using FEP.Application.MiPortal;
using FEP.Contracts.MiPortal;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.MiPortal;

/// <summary>
/// Inicio de sesión de Mi Portal (antes Consulta_Tu_Licencia): número de licencia y clave personal. Devuelve un token de
/// vida corta para <c>/api/v1/me</c> que guarda el servidor de la web, nunca el navegador.
/// </summary>
[Route(RutasApi.Publico + "/sesion")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SesionController(InicioSesion casoDeUso, EmisorSesionPortal emisor) : PublicoControllerBase
{
    /// <summary>Abre una sesión de Mi Portal.</summary>
    /// <param name="peticion">Licencia (de jugador, silla, técnico o árbitro) y clave personal.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Sesión abierta.</response>
    /// <response code="400">Faltan datos.</response>
    /// <response code="401">La licencia o la clave no son correctas.</response>
    /// <response code="429">Demasiados intentos fallidos para esa licencia o desde esa IP.</response>
    /// <response code="503">Mi Portal no está configurado en este servidor.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(SesionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SesionDto>> Iniciar([FromBody] InicioSesionDto peticion, CancellationToken ct)
    {
        if (!emisor.Activa)
        {
            return Problem(detail: "Mi Portal no está disponible ahora mismo.", statusCode: StatusCodes.Status503ServiceUnavailable, title: "No disponible");
        }

        var r = await casoDeUso.IniciarAsync(peticion, ct);
        if (r is { Estado: EstadoInicioSesion.Correcto, Federado: { } f })
        {
            var (token, caduca) = emisor.Emitir(f);
            return Ok(new SesionDto(token, caduca, f.Nombre, f.Licencia, f.Tipo.ToString()));
        }

        var (codigo, titulo) = r.Estado switch
        {
            EstadoInicioSesion.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoInicioSesion.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            _ => (StatusCodes.Status401Unauthorized, "No coincide"),
        };
        return Problem(detail: r.Mensaje, statusCode: codigo, title: titulo);
    }
}
