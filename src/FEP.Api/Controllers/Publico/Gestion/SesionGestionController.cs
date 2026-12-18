using FEP.Api.Infraestructura.Limites;
using FEP.Api.Seguridad;
using FEP.Application.Gestion;
using FEP.Contracts.Gestion;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.RateLimiting;

namespace FEP.Api.Controllers.Publico.Gestion;

/// <summary>
/// Inicio de sesión de la gestión (FEP.Gestion), provisional hasta FEP.Identity, en dos pasos: usuario y clave del SFEP y
/// un código de 6 cifras que llega al correo del usuario. Devuelve un token para <c>/api/v1/gestion</c> que guarda el
/// servidor de FEP.Gestion, nunca el navegador.
/// </summary>
[Route(RutasApi.Publico + "/sesion-gestion")]
[OutputCache(NoStore = true)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SesionGestionController(SesionGestion casoDeUso, EmisorSesionPortal emisor) : PublicoControllerBase
{
    /// <summary>Primer paso: usuario y clave del SFEP. Si son buenos, manda el código al correo del usuario.</summary>
    /// <param name="peticion">Usuario y clave.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">Código mandado.</response>
    /// <response code="400">Faltan datos.</response>
    /// <response code="401">El usuario o la clave no son correctos, o el usuario no puede entrar en la gestión nueva.</response>
    /// <response code="429">Demasiados intentos fallidos.</response>
    /// <response code="503">La gestión no está configurada en este servidor o no se puede mandar el correo.</response>
    [HttpPost]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(RetoSesionGestionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<RetoSesionGestionDto>> Iniciar([FromBody] InicioSesionGestionDto peticion, CancellationToken ct)
    {
        if (!emisor.Activa)
        {
            return NoDisponible();
        }
        var r = await casoDeUso.IniciarAsync(peticion, ct);
        return r is { Estado: EstadoSesionGestion.Correcto, Reto: { } reto } ? Ok(reto) : Fallo(r.Estado, r.Mensaje);
    }

    /// <summary>Segundo paso: el código que ha llegado por correo. Abre la sesión.</summary>
    /// <param name="peticion">Reto del primer paso y código.</param>
    /// <response code="200">Sesión abierta.</response>
    /// <response code="400">Faltan datos.</response>
    /// <response code="401">El código no es correcto o ha caducado.</response>
    /// <response code="429">Demasiados códigos equivocados: hay que volver a empezar.</response>
    /// <response code="503">La gestión no está configurada en este servidor.</response>
    [HttpPost("codigo")]
    [EnableRateLimiting(PoliticasLimite.BusquedaSensible)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(SesionGestionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public ActionResult<SesionGestionDto> Codigo([FromBody] CodigoSesionGestionDto peticion)
    {
        if (!emisor.Activa)
        {
            return NoDisponible();
        }
        var r = casoDeUso.Confirmar(peticion);
        if (r is not { Estado: EstadoSesionGestion.Correcto, Usuario: { } u, Permisos: { } permisos })
        {
            return Fallo(r.Estado, r.Mensaje);
        }
        var (token, caduca) = emisor.EmitirGestion(u, permisos);
        return Ok(new SesionGestionDto(token, caduca, u.Nombre, u.IdUsuario, u.Federacion, WebsNoticias.DeFederacion(u.Federacion), permisos));
    }

    private ObjectResult NoDisponible() =>
        Problem(detail: "La gestión no está disponible ahora mismo.", statusCode: StatusCodes.Status503ServiceUnavailable, title: "No disponible");

    private ObjectResult Fallo(EstadoSesionGestion estado, string? mensaje)
    {
        var (codigo, titulo) = estado switch
        {
            EstadoSesionGestion.DatosIncorrectos => (StatusCodes.Status400BadRequest, "Datos incorrectos"),
            EstadoSesionGestion.Bloqueado => (StatusCodes.Status429TooManyRequests, "Demasiados intentos"),
            EstadoSesionGestion.NoDisponible => (StatusCodes.Status503ServiceUnavailable, "No disponible"),
            _ => (StatusCodes.Status401Unauthorized, "No coincide"),
        };
        return Problem(detail: mensaje, statusCode: codigo, title: titulo);
    }
}
