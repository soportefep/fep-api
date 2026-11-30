using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Contenidos;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Contenidos;

/// <summary>
/// Contenidos de la web (lote 1: portada y marco común). Sustituyen a index.asp y a sus includes (cabecera, barra
/// lateral y pie). HTML saneado en el servidor; URLs absolutas. Ver docs/web-antigua/contenidos.md.
/// </summary>
[Route(RutasApi.Publico + "/contenidos")]
public sealed class ContenidosController(ConsultarContenidos casoDeUso) : PublicoControllerBase
{
    /// <summary>Todo lo que pinta la portada y el marco común de la web, en una llamada.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("portada")]
    [ProducesResponseType(typeof(PortadaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PortadaDto>> Portada(CancellationToken ct) => Ok(await casoDeUso.PortadaAsync(ct));

    /// <summary>Noticias destacadas de la portada, por su orden.</summary>
    /// <param name="limite">Cuántas (1–50; por defecto 6, como la portada).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("noticias/destacadas")]
    [ProducesResponseType(typeof(IReadOnlyList<NoticiaDestacadaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<NoticiaDestacadaDto>>> NoticiasDestacadas([FromQuery] int? limite, CancellationToken ct) =>
        Responder(await casoDeUso.NoticiasDestacadasAsync(limite, ct));

    /// <summary>Banners de un tipo, por su orden.</summary>
    /// <param name="tipo"><c>interes</c> (pie), <c>destacado</c> (barra lateral) o <c>evento</c> (portada).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("banners")]
    [ProducesResponseType(typeof(IReadOnlyList<BannerDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<BannerDto>>> Banners([FromQuery] string? tipo, CancellationToken ct) =>
        Responder(await casoDeUso.BannersAsync(tipo, ct));

    /// <summary>Avisos de la web, del más reciente al más antiguo.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("avisos")]
    [ProducesResponseType(typeof(IReadOnlyList<AvisoDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AvisoDto>>> Avisos(CancellationToken ct) => Ok(await casoDeUso.AvisosAsync(ct));

    /// <summary>Patrocinadores y colaboradores de la FEP, por su orden.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("patrocinadores")]
    [ProducesResponseType(typeof(IReadOnlyList<PatrocinadorDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PatrocinadorDto>>> Patrocinadores(CancellationToken ct) => Ok(await casoDeUso.PatrocinadoresAsync(ct));

    /// <summary>Últimas fotos publicadas en las galerías de la FEP.</summary>
    /// <param name="limite">Cuántas (1–50; por defecto 3, como el pie de la web).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("multimedia/fotos/ultimas")]
    [ProducesResponseType(typeof(IReadOnlyList<FotoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<FotoDto>>> UltimasFotos([FromQuery] int? limite, CancellationToken ct) =>
        Responder(await casoDeUso.UltimasFotosAsync(limite, ct));

    /// <summary>Menú de la web en dos niveles (enlaces a la web antigua mientras no se migren sus páginas).</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("menu")]
    [ProducesResponseType(typeof(IReadOnlyList<OpcionMenuDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<OpcionMenuDto>>> Menu(CancellationToken ct) => Ok(await casoDeUso.MenuAsync(ct));

    /// <summary>Redes sociales de la FEP.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("redes-sociales")]
    [ProducesResponseType(typeof(IReadOnlyList<RedSocialDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RedSocialDto>>> RedesSociales(CancellationToken ct) => Ok(await casoDeUso.RedesSocialesAsync(ct));

    private ActionResult<T> Responder<T>(Resultado<T> resultado)
    {
        if (resultado.Error is { } error)
        {
            ModelState.AddModelError(error.Campo, error.Mensaje);
            return ValidationProblem(ModelState);
        }

        return Ok(resultado.Valor);
    }
}
