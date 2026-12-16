using FEP.Api.Seguridad;
using FEP.Application.Comun;
using FEP.Application.MiPortal;
using FEP.Contracts.MiClub;
using FEP.Contracts.MiPortal;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Me;

/// <summary>
/// Mi Club del club con sesión: su ficha, los datos que cambia él mismo, su clave y los torneos por equipos en los que
/// tiene equipos (con la clave de cada equipo). El club sale del token (claim <c>club</c>), nunca de la URL.
/// </summary>
[Route(RutasApi.Me + "/club")]
[Authorize(Policy = Politicas.ClubSesion)]
public sealed class MiClubController(FEP.Application.MiClub.MiClub casoDeUso, IUsuarioActual usuario) : MeControllerBase
{
    private string? IdClub => usuario.IdClub is { Length: > 0 and <= 20 } id && id.All(char.IsAsciiDigit) ? id : null;

    /// <summary>Ficha del club.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(FichaClubDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FichaClubDto>> Ficha(CancellationToken ct) =>
        IdClub is { } id && await casoDeUso.FichaAsync(id, ct) is { } f ? Ok(f) : NoEncontrado();

    /// <summary>Torneos por equipos con equipos del club: equipos, capitán, entrenadores, jugadores y clave de cada equipo.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("torneos")]
    [ProducesResponseType(typeof(IReadOnlyList<TorneoClubDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<TorneoClubDto>>> Torneos(CancellationToken ct) =>
        IdClub is { } id && await casoDeUso.TorneosAsync(id, ct) is { } t ? Ok(t) : NoEncontrado();

    /// <summary>Cambia los datos del club (no los bancarios, la baja, la renovación, la provincia ni los fiscales).</summary>
    /// <param name="datos">Datos nuevos.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpPut("datos")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Datos([FromBody] DatosClubDto datos, CancellationToken ct) =>
        Responder(IdClub is { } id ? await casoDeUso.CambiarDatosAsync(id, datos, ct) : new(EstadoCambio.NoEncontrado));

    /// <summary>Cambia la clave del club (también vale para el censo y la asamblea).</summary>
    /// <param name="cambio">Clave actual y nueva.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpPut("clave")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Clave([FromBody] CambioClaveDto cambio, CancellationToken ct) =>
        Responder(IdClub is { } id ? await casoDeUso.CambiarClaveAsync(id, cambio, ct) : new(EstadoCambio.NoEncontrado));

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
                return NoEncontrado();
        }
    }

    private ObjectResult NoEncontrado() =>
        Problem(detail: "No encontramos el club.", statusCode: StatusCodes.Status404NotFound, title: "Sin club");
}
