using FEP.Api.Seguridad;
using FEP.Application.Gestion;
using FEP.Contracts.Gestion;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FEP.Api.Controllers.Gestion;

/// <summary>
/// Noticias de la web (permiso «portal»; antes gestion/Noticias*.asp del SFEP). La web sale de la federación del usuario
/// (0 FEP, 13 CAN, 8 GAL); con otra, todo responde 403.
/// </summary>
[Route(RutasApi.Gestion + "/noticias")]
[Authorize(Policy = "permiso:" + Permisos.Portal)]
public sealed class NoticiasGestionController(NoticiasGestion casoDeUso, OpcionesGestionNoticias opciones) : GestionControllerBase
{
    /// <summary>Noticias del año (o del último con noticias), destacadas de la web actual y, en la FEP, el banner de la web nueva.</summary>
    /// <param name="anio">Año (2000–2100).</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpGet]
    [ProducesResponseType(typeof(ListadoNoticiasGestionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListadoNoticiasGestionDto>> Listado([FromQuery] int? anio, CancellationToken ct) =>
        Respuesta(await casoDeUso.ListadoAsync(anio, ct));

    /// <summary>Desplegables del editor: torneos, apartados, microsites (solo FEP), temáticas y hashtags.</summary>
    [HttpGet("catalogos")]
    [ProducesResponseType(typeof(CatalogosNoticiasDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<CatalogosNoticiasDto>> Catalogos(CancellationToken ct) =>
        Respuesta(await casoDeUso.CatalogosAsync(ct));

    /// <summary>Una noticia de su web para editarla.</summary>
    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType(typeof(NoticiaGestionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NoticiaGestionDto>> Noticia(int id, CancellationToken ct) =>
        Respuesta(await casoDeUso.NoticiaAsync(id, ct));

    /// <summary>Noticia nueva.</summary>
    [HttpPost]
    [Consumes("application/json")]
    [RequestSizeLimit(4 * 1024 * 1024)]
    [ProducesResponseType(typeof(NoticiaGuardadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<NoticiaGuardadaDto>> Crear([FromBody] GuardarNoticiaDto noticia, CancellationToken ct) =>
        Respuesta(await casoDeUso.GuardarAsync(0, noticia, ct));

    /// <summary>Guarda los cambios de una noticia.</summary>
    [HttpPut("{id:int:min(1)}")]
    [Consumes("application/json")]
    [RequestSizeLimit(4 * 1024 * 1024)]
    [ProducesResponseType(typeof(NoticiaGuardadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NoticiaGuardadaDto>> Guardar(int id, [FromBody] GuardarNoticiaDto noticia, CancellationToken ct) =>
        Respuesta(await casoDeUso.GuardarAsync(id, noticia, ct));

    /// <summary>Publica u oculta una noticia desde el listado.</summary>
    [HttpPut("{id:int:min(1)}/visible")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(NoticiaGuardadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NoticiaGuardadaDto>> Visible(int id, [FromBody] VisibleNoticiaDto d, CancellationToken ct) =>
        Respuesta(await casoDeUso.CambiarVisibleAsync(id, d.Visible, ct));

    /// <summary>Borra una noticia (borrado lógico, como el SFEP).</summary>
    [HttpDelete("{id:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct) =>
        SinContenido(await casoDeUso.EliminarAsync(id, ct));

    /// <summary>Orden nuevo de todas las destacadas de la web actual.</summary>
    [HttpPut("orden")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Ordenar([FromBody] OrdenNoticiasDto d, CancellationToken ct) =>
        SinContenido(await casoDeUso.OrdenarAsync(d, ct));

    /// <summary>Posiciones 2 a 4 del banner de la web nueva (solo FEP).</summary>
    [HttpPut("banner")]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(BannerGuardadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<BannerGuardadoDto>> Banner([FromBody] BannerNoticiasDto d, CancellationToken ct) =>
        Respuesta(await casoDeUso.GuardarBannerAsync(d, ct));

    /// <summary>Sube una foto (JPG o PNG) o un documento (PDF, Word, Excel o PowerPoint) para una noticia.</summary>
    /// <param name="archivo">El archivo.</param>
    /// <param name="tipo">«imagen» o «documento».</param>
    /// <param name="ct">Cancelación de la petición.</param>
    [HttpPost("archivos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(21 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 21 * 1024 * 1024)]
    [ProducesResponseType(typeof(ArchivoSubidoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ArchivoSubidoDto>> Subir(IFormFile? archivo, [FromForm] string? tipo, CancellationToken ct)
    {
        if (archivo is null || archivo.Length == 0)
        {
            return Problem(detail: "No ha llegado ningún archivo.", statusCode: StatusCodes.Status400BadRequest, title: "Sin archivo");
        }
        if (archivo.Length > opciones.MaximoBytes)
        {
            return Problem(detail: $"El archivo es demasiado grande (máximo {opciones.MaximoBytes / 1024 / 1024} MB).",
                statusCode: StatusCodes.Status400BadRequest, title: "Demasiado grande");
        }
        using var memoria = new MemoryStream((int)archivo.Length);
        await archivo.CopyToAsync(memoria, ct);
        return Respuesta(await casoDeUso.SubirAsync(tipo, archivo.FileName, memoria.ToArray(), ct));
    }

    private ActionResult<T> Respuesta<T>(RespuestaGestion<T> r) =>
        r.Estado == EstadoGestion.Correcto && r.Valor is { } valor ? Ok(valor) : Error(r.Estado, r.Mensaje);

    private IActionResult SinContenido<T>(RespuestaGestion<T> r) =>
        r.Estado == EstadoGestion.Correcto ? NoContent() : Error(r.Estado, r.Mensaje);

    private ObjectResult Error(EstadoGestion estado, string? mensaje)
    {
        var (codigo, titulo) = estado switch
        {
            EstadoGestion.Prohibido => (StatusCodes.Status403Forbidden, "No permitido"),
            EstadoGestion.NoExiste => (StatusCodes.Status404NotFound, "No existe"),
            EstadoGestion.Conflicto => (StatusCodes.Status409Conflict, "Ha cambiado"),
            EstadoGestion.NoDisponible => (StatusCodes.Status503ServiceUnavailable, "No disponible"),
            _ => (StatusCodes.Status400BadRequest, "No válido"),
        };
        return Problem(detail: mensaje, statusCode: codigo, title: titulo);
    }
}
