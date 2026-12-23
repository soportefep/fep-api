using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Comun;
using FEP.Contracts.Contenidos;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Publico.Contenidos;

/// <summary>
/// Contenidos de la web: portada y marco común, documentos y circulares, noticias, galerías multimedia y micrositios.
/// Sustituyen a index.asp y sus includes, Documentos_*.asp, News.asp, Noticia.asp, Documentos_Multimedia*.asp y
/// Microsite.asp. HTML saneado en el servidor; URLs absolutas. Ver docs/web-antigua/contenidos.md.
/// </summary>
[Route(RutasApi.Publico + "/contenidos")]
public sealed class ContenidosController(
    ConsultarContenidos casoDeUso, ConsultarDocumentosWeb documentos, ConsultarNoticias noticias, ConsultarMultimedia multimedia)
    : PublicoControllerBase
{
    /// <summary>Galerías de fotos y vídeos de la FEP, de la más reciente a la más antigua.</summary>
    /// <param name="anio">Año del evento.</param>
    /// <param name="tipo"><c>fotos</c> o <c>videos</c>.</param>
    /// <param name="categoria"><c>absoluto</c>, <c>menores</c> o <c>veteranos</c>.</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Galerías por página (1–100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("multimedia/galerias")]
    [ProducesResponseType(typeof(PaginaDto<GaleriaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<GaleriaDto>>> Galerias(
        [FromQuery] int? anio, [FromQuery] string? tipo, [FromQuery] string? categoria, [FromQuery] int pagina = 1, [FromQuery] int limite = 20,
        CancellationToken ct = default) =>
        Responder(await multimedia.GaleriasAsync(anio, tipo, categoria, pagina, limite, ct));

    /// <summary>Años con galerías, del más reciente al más antiguo.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("multimedia/galerias/anios")]
    [ProducesResponseType(typeof(IReadOnlyList<int>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<int>>> AniosGalerias(CancellationToken ct) => Ok(await multimedia.AniosGaleriasAsync(ct));

    /// <summary>Una galería con sus fotos o vídeos (la API no suma visitas).</summary>
    /// <param name="id">Id de la galería.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("multimedia/galerias/{id:int}")]
    [ProducesResponseType(typeof(GaleriaDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<GaleriaDetalleDto>> Galeria(int id, CancellationToken ct) =>
        await multimedia.GaleriaAsync(id, ct) is { } galeria ? Ok(galeria) : NotFound();

    /// <summary>Un micrositio publicado y su menú.</summary>
    /// <param name="id">Id del micrositio.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("micrositios/{id:int}")]
    [ProducesResponseType(typeof(MicrositioDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<MicrositioDto>> Micrositio(int id, CancellationToken ct) =>
        await multimedia.MicrositioAsync(id, ct) is { } micrositio ? Ok(micrositio) : NotFound();

    /// <summary>El contenido de una opción de un micrositio (HTML saneado y archivos).</summary>
    /// <param name="id">Id del micrositio.</param>
    /// <param name="idOpcion">Id de la opción.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("micrositios/{id:int}/opciones/{idOpcion:int}")]
    [ProducesResponseType(typeof(OpcionMicrositioDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<OpcionMicrositioDetalleDto>> OpcionMicrositio(int id, int idOpcion, CancellationToken ct) =>
        await multimedia.OpcionAsync(id, idOpcion, ct) is { } opcion ? Ok(opcion) : NotFound();

    /// <summary>Noticias publicadas de la FEP, de la más reciente a la más antigua.</summary>
    /// <param name="seccion"><c>general</c> (por defecto, sin las de pádel adaptado), <c>adaptado</c>, <c>mujer-y-padel</c> o <c>menores</c> (las de la web del circuito de menores).</param>
    /// <param name="anio">Año de la noticia.</param>
    /// <param name="mes">Mes (1–12; con un año).</param>
    /// <param name="etiqueta">Temática (ver <c>noticias/etiquetas</c>).</param>
    /// <param name="q">Texto a buscar (2–100 caracteres): cada palabra (hasta 5) tiene que estar en el titular, la entradilla, el cuerpo o las temáticas, sin distinguir mayúsculas ni tildes.</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Noticias por página (1–100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("noticias")]
    [ProducesResponseType(typeof(PaginaDto<NoticiaResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<NoticiaResumenDto>>> Noticias(
        [FromQuery] string? seccion, [FromQuery] int? anio, [FromQuery] int? mes, [FromQuery] string? etiqueta,
        [FromQuery] int pagina = 1, [FromQuery] int limite = 20, [FromQuery] string? q = null, CancellationToken ct = default) =>
        Responder(await noticias.NoticiasAsync(seccion, anio, mes, etiqueta, pagina, limite, ct, q));

    /// <summary>Años con noticias de una sección, del más reciente al más antiguo.</summary>
    /// <param name="seccion">Como en <c>noticias</c>; por defecto, <c>general</c>.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("noticias/anios")]
    [ProducesResponseType(typeof(IReadOnlyList<int>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<int>>> AniosNoticias([FromQuery] string? seccion, CancellationToken ct) =>
        Responder(await noticias.AniosAsync(seccion, ct));

    /// <summary>Temáticas de las noticias, por orden alfabético.</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("noticias/etiquetas")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> EtiquetasNoticias(CancellationToken ct) => Ok(await noticias.EtiquetasAsync(ct));

    /// <summary>Una noticia publicada de la FEP o del circuito de menores, con su cuerpo (HTML saneado), adjuntos y noticias relacionadas.</summary>
    /// <param name="id">Id de la noticia.</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("noticias/{id:int}")]
    [ProducesResponseType(typeof(NoticiaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<NoticiaDto>> Noticia(int id, CancellationToken ct) =>
        await noticias.NoticiaAsync(id, ct) is { } noticia ? Ok(noticia) : NotFound();

    /// <summary>Documentos de la FEP de una categoría, en el orden de la web.</summary>
    /// <param name="categoria">
    /// <c>estatutos</c>, <c>memorias</c>, <c>normativas</c>, <c>reglamentos</c>, <c>tarifas-arbitraje</c>, <c>ayudas</c> o
    /// <c>mantenimiento</c>.
    /// </param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("documentos")]
    [ProducesResponseType(typeof(DocumentosCategoriaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<DocumentosCategoriaDto>> Documentos([FromQuery] string? categoria, CancellationToken ct) =>
        Responder(await documentos.DocumentosAsync(categoria, ct));

    /// <summary>Circulares de la FEP, de la más reciente a la más antigua.</summary>
    /// <param name="anio">Año de la circular.</param>
    /// <param name="mes">Mes de la circular (1–12).</param>
    /// <param name="texto">Texto que buscar en la referencia o el asunto.</param>
    /// <param name="pagina">Página (desde 1).</param>
    /// <param name="limite">Circulares por página (1–100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("circulares")]
    [ProducesResponseType(typeof(PaginaDto<CircularDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PaginaDto<CircularDto>>> Circulares(
        [FromQuery] int? anio, [FromQuery] int? mes, [FromQuery] string? texto, [FromQuery] int pagina = 1, [FromQuery] int limite = 50,
        CancellationToken ct = default) =>
        Responder(await documentos.CircularesAsync(anio, mes, texto, pagina, limite, ct));

    /// <summary>Años con circulares, del más reciente al más antiguo (para el filtro).</summary>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet("circulares/anios")]
    [ProducesResponseType(typeof(IReadOnlyList<int>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<int>>> AniosCirculares(CancellationToken ct) => Ok(await documentos.AniosCircularesAsync(ct));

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
