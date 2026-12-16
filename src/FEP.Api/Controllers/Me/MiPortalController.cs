using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.MiPortal;
using FEP.Contracts.MiPortal;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Me;

/// <summary>
/// Mi Portal de la persona con sesión: ficha, licencias, carné, competición y los cambios que puede hacer ella misma. La
/// ficha sale del token (<c>sub</c>), nunca de la URL.
/// </summary>
[Route(RutasApi.Me)]
[Microsoft.AspNetCore.Authorization.Authorize(Policy = FEP.Api.Seguridad.Politicas.Federado)]
public sealed class MiPortalController(MiPortal casoDeUso, IUsuarioActual usuario) : MeControllerBase
{
    private int? IdFicha => int.TryParse(usuario.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : null;

    /// <summary>Ficha, contacto, licencias y sanciones.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("perfil")]
    [ProducesResponseType(typeof(PerfilDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PerfilDto>> Perfil(CancellationToken ct) =>
        IdFicha is { } id && await casoDeUso.PerfilAsync(id, ct) is { } p ? Ok(p) : NoEncontrada();

    /// <summary>Inscripciones con plazo abierto, torneos en juego, pruebas nacionales abiertas para la persona e historial.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("competicion")]
    [ProducesResponseType(typeof(CompeticionPortalDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CompeticionPortalDto>> Competicion(CancellationToken ct) =>
        IdFicha is { } id && await casoDeUso.CompeticionAsync(id, ct) is { } c ? Ok(c) : NoEncontrada();

    /// <summary>Carné virtual en PDF de una licencia vigente.</summary>
    /// <param name="tipo">J jugador, S silla, T técnico o A árbitro.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    /// <response code="200">El carné.</response>
    /// <response code="404">No tiene esa licencia vigente este año.</response>
    [HttpGet("carnet/{tipo}")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<IActionResult> Carnet(string tipo, CancellationToken ct)
    {
        if (tipo is not ("J" or "S" or "T" or "A" or "j" or "s" or "t" or "a") || IdFicha is not { } id
            || await casoDeUso.CarnetAsync(id, tipo, ct) is not { } carnet)
        {
            return Problem(detail: "No tienes esa licencia vigente esta temporada.", statusCode: StatusCodes.Status404NotFound, title: "Sin carné");
        }
        return File(carnet.Pdf, "application/pdf", carnet.Nombre);
    }

    /// <summary>Cambia el contacto (si su federación no lo gestiona) y las comunicaciones.</summary>
    /// <param name="cambio">Datos nuevos.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpPut("contacto")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Contacto([FromBody] CambioContactoDto cambio, CancellationToken ct) =>
        Responder(IdFicha is { } id ? await casoDeUso.CambiarContactoAsync(id, cambio, ct) : new(EstadoCambio.NoEncontrado));

    /// <summary>Cambia la clave personal.</summary>
    /// <param name="cambio">Clave actual y nueva.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpPut("clave")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Clave([FromBody] CambioClaveDto cambio, CancellationToken ct) =>
        Responder(IdFicha is { } id ? await casoDeUso.CambiarClaveAsync(id, cambio, ct) : new(EstadoCambio.NoEncontrado));

    /// <summary>Cambia el club de competición nacional de la licencia de jugador de este año.</summary>
    /// <param name="cambio">Club nuevo.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpPut("club-nacional")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> ClubNacional([FromBody] CambioClubNacionalDto cambio, CancellationToken ct) =>
        Responder(IdFicha is { } id ? await casoDeUso.CambiarClubNacionalAsync(id, cambio, ct) : new(EstadoCambio.NoEncontrado));

    private IActionResult Responder(ResultadoCambio r)
    {
        switch (r.Estado)
        {
            case EstadoCambio.Hecho:
                return NoContent();
            case EstadoCambio.Invalido:
                ModelState.AddModelError(r.Campo ?? "", r.Mensaje ?? "Dato no válido.");
                return ValidationProblem(ModelState);
            case EstadoCambio.NoPermitido:
                var p = Problem(detail: r.Mensaje, statusCode: StatusCodes.Status403Forbidden, title: "No permitido");
                if (p is ObjectResult { Value: ProblemDetails pd } && r.Campo is { } campo)
                {
                    pd.Extensions["campo"] = campo;
                }
                return p;
            default:
                return NoEncontrada();
        }
    }

    private ObjectResult NoEncontrada() =>
        Problem(detail: "No encontramos tu ficha.", statusCode: StatusCodes.Status404NotFound, title: "Sin ficha");
}
