using FEP.Api.Infraestructura.Limites;
using FEP.Api.Seguridad;
using FEP.Application.MiClub;
using FEP.Application.MiPortal;
using FEP.Contracts.MiClub;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.MiClub;

/// <summary>
/// Inicio de sesión de Mi Club: código del club y su clave (la del censo y la asamblea). Devuelve un token de vida corta
/// para <c>/api/v1/me/club</c> que guarda el servidor de la web, nunca el navegador.
/// </summary>
[Route(RutasApi.Publico + "/sesion-club")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SesionClubController(InicioSesionClub casoDeUso, EmisorSesionPortal emisor) : PublicoControllerBase
{
    /// <summary>Abre una sesión de Mi Club.</summary>
    /// <param name="peticion">Código del club (con o sin ceros delante) y su clave.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Sesión abierta.</response>
    /// <response code="400">Faltan datos.</response>
    /// <response code="401">El código o la clave no son correctos.</response>
    /// <response code="429">Demasiados intentos fallidos para ese club o desde esa IP.</response>
    /// <response code="503">Mi Club no está configurado en este servidor.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(SesionClubDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<SesionClubDto>> Iniciar([FromBody] InicioSesionClubDto peticion, CancellationToken ct)
    {
        if (!emisor.Activa)
        {
            return Problem(detail: "Mi Club no está disponible ahora mismo.", statusCode: StatusCodes.Status503ServiceUnavailable, title: "No disponible");
        }

        var r = await casoDeUso.IniciarAsync(peticion, ct);
        if (r is { Estado: EstadoInicioSesion.Correcto, Club: { } club })
        {
            var (token, caduca) = emisor.EmitirClub(club);
            return Ok(new SesionClubDto(token, caduca, club.Nombre, club.IdClub));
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
