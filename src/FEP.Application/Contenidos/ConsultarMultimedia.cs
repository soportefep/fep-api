using System.Globalization;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Contracts.Comun;
using FEP.Contracts.Contenidos;

namespace FEP.Application.Contenidos;

/// <summary>
/// Lote 4 de contenidos: galerías multimedia (Documentos_Multimedia*.asp) y micrositios (Microsite.asp). Ver
/// docs/web-antigua/contenidos.md, 3.4 y 3.9. Diferencias con la web ASP: sin inyección SQL ni la escritura de visitas
/// en cada consulta; solo galerías de la FEP (los años de la web eran de todas las federaciones); 404 si no existe o no
/// se publica (hoy, 500); vídeos aceptados como URL o como código de YouTube; micrositios ocultos o borrados, los de la
/// Asamblea (25 y 26, módulo Federación) y los formularios de inscripción, fuera; archivos de micrositio filtrados por
/// micrositio y con su URL externa respetada; HTML saneado.
/// </summary>
public sealed partial class ConsultarMultimedia(IMultimediaRepository repositorio, IHtmlSeguro html, OpcionesContenidos opciones, ConsultarContenidos enlaces)
{
    /// <summary>Micrositios de acceso de la Asamblea (con cookie en la web antigua): módulo Federación.</summary>
    public static readonly IReadOnlySet<int> MicrositiosExcluidos = new HashSet<int> { 25, 26 };

    private const string CarpetaMicrositios = "Paginas/Microsites/";

    private static readonly Dictionary<string, string> Tipos = new(StringComparer.OrdinalIgnoreCase) { ["fotos"] = "FOT", ["videos"] = "VID" };

    private static readonly HashSet<string> Categorias = new(StringComparer.OrdinalIgnoreCase) { "absoluto", "menores", "veteranos" };

    [GeneratedRegex(@"(?:youtube(?:-nocookie)?\.com/(?:embed/|watch\?(?:.*&)?v=|shorts/)|youtu\.be/)([A-Za-z0-9_-]{11})|^([A-Za-z0-9_-]{11})$", RegexOptions.CultureInvariant)]
    private static partial Regex YouTube();

    public async Task<Resultado<PaginaDto<GaleriaDto>>> GaleriasAsync(
        int? anio, string? tipo, string? categoria, int pagina, int limite, CancellationToken ct)
    {
        string? tipoBd = null;
        if (tipo is not null && !Tipos.TryGetValue(tipo, out tipoBd))
        {
            return Resultado<PaginaDto<GaleriaDto>>.Invalido(nameof(tipo), "Valores admitidos: fotos, videos.");
        }

        if (categoria is not null && !Categorias.Contains(categoria))
        {
            return Resultado<PaginaDto<GaleriaDto>>.Invalido(nameof(categoria), "Valores admitidos: absoluto, menores, veteranos.");
        }

        if (pagina is < 1 or > 10_000 || limite is < 1 or > 100 || anio is < 1900 or > 2100)
        {
            return Resultado<PaginaDto<GaleriaDto>>.Invalido(nameof(limite), "Página entre 1 y 10000, límite entre 1 y 100 y año entre 1900 y 2100.");
        }

        var (total, filas) = await repositorio.GaleriasAsync(
            new FiltroGalerias(anio, tipoBd, categoria?.ToUpperInvariant(), pagina, limite), ct).ConfigureAwait(false);
        return Resultado<PaginaDto<GaleriaDto>>.Ok(new(total, pagina, limite, [.. filas.Select(Galeria)]));
    }

    public Task<IReadOnlyList<int>> AniosGaleriasAsync(CancellationToken ct) => repositorio.AniosGaleriasAsync(ct);

    public async Task<GaleriaDetalleDto?> GaleriaAsync(int id, CancellationToken ct)
    {
        var (g, elementos) = await repositorio.GaleriaAsync(id, ct).ConfigureAwait(false);
        if (g is null)
        {
            return null;
        }

        var esVideo = g.Tipo?.Trim() == "VID";
        var carpeta = opciones.CarpetaMultimedia + (g.FechaEvento?.Year.ToString(CultureInfo.InvariantCulture) ?? "0") + "/";
        return new GaleriaDetalleDto(Galeria(g), [.. elementos.Select(e =>
        {
            if (!esVideo)
            {
                return new ElementoGaleriaDto(enlaces.Fichero(carpeta, e.Archivo), html.Texto(e.Subtitulo), e.Orden, null);
            }

            var (url, codigo) = Video(e.Archivo);
            return new ElementoGaleriaDto(url, html.Texto(e.Subtitulo), e.Orden, codigo);
        })]);
    }

    /// <summary>
    /// Vídeo: la gestión pide el código de YouTube y la web usaba el valor como <c>src</c> del iframe, así que en la BD
    /// puede haber las dos cosas. Con código, la URL para incrustar; si no, la URL tal cual (solo http/https).
    /// </summary>
    public static (string? Url, string? YoutubeId) Video(string? archivo)
    {
        var valor = archivo?.Trim();
        if (string.IsNullOrEmpty(valor))
        {
            return (null, null);
        }

        var m = YouTube().Match(valor);
        if (m.Success)
        {
            var codigo = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
            return ("https://www.youtube.com/embed/" + codigo, codigo);
        }

        return valor.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || valor.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            ? (valor, null)
            : (null, null);
    }

    private GaleriaDto Galeria(GaleriaFila g) => new(
        g.IdGaleria, html.Texto(g.Evento) ?? string.Empty, g.FechaEvento,
        g.Tipo?.Trim() == "VID" ? "videos" : "fotos",
        string.IsNullOrWhiteSpace(g.Categoria) ? null : g.Categoria.Trim().ToLowerInvariant(),
        enlaces.Fichero(opciones.CarpetaMultimedia, g.Imagen),
        g.NumArchivos ?? 0, g.Visitas ?? 0,
        g.Dir?.Trim() is { Length: > 0 } dir && dir != "#" ? enlaces.Enlace(dir) : null);

    // ── Micrositios ───────────────────────────────────────────────────────────────────────────────────

    public async Task<MicrositioDto?> MicrositioAsync(int id, CancellationToken ct)
    {
        if (MicrositiosExcluidos.Contains(id))
        {
            return null;
        }

        var (m, opcionesMenu) = await repositorio.MicrositioAsync(id, ct).ConfigureAwait(false);
        if (m is null)
        {
            return null;
        }

        var menu = opcionesMenu.Select(o => new OpcionMicrositioDto(o.IdMenu, html.Texto(o.Titulo) ?? string.Empty, TipoOpcion(o.Tipo), o.Orden)).ToList();
        return new MicrositioDto(m.IdMicrosite, html.Texto(m.Titulo) ?? string.Empty, m.Actualizado, menu.Count > 0 ? menu[0].Id : null, menu);
    }

    public async Task<OpcionMicrositioDetalleDto?> OpcionAsync(int id, int idOpcion, CancellationToken ct)
    {
        if (MicrositiosExcluidos.Contains(id))
        {
            return null;
        }

        var (m, opcionesMenu) = await repositorio.MicrositioAsync(id, ct).ConfigureAwait(false);
        if (m is null || opcionesMenu.FirstOrDefault(o => o.IdMenu == idOpcion) is not { } opcion)
        {
            return null;
        }

        var tipo = TipoOpcion(opcion.Tipo);
        var titulo = html.Texto(opcion.Titulo) ?? string.Empty;
        var micrositio = html.Texto(m.Titulo) ?? string.Empty;
        if (tipo != "normal")
        {
            // Formularios de inscripción y similares: la web antigua los pinta; aquí no hay contenido que publicar.
            return new OpcionMicrositioDetalleDto(idOpcion, id, micrositio, titulo, tipo, null, null, []);
        }

        var (post, archivos) = await repositorio.PublicacionAsync(id, idOpcion, ct).ConfigureAwait(false);
        return new OpcionMicrositioDetalleDto(idOpcion, id, micrositio, titulo, tipo, html.Texto(post?.Subtitulo), html.Sanear(post?.Html),
            [.. archivos.Select(a => new ArchivoMicrositioDto(
                html.Texto(a.Texto) ?? string.Empty, enlaces.Fichero(CarpetaMicrositios, a.Link),
                string.IsNullOrWhiteSpace(a.Icono) ? null : a.Icono.Trim().ToLowerInvariant()))]);
    }

    private static string TipoOpcion(string? tipo) => string.IsNullOrWhiteSpace(tipo) ? "normal" : tipo.Trim().ToLowerInvariant();
}
