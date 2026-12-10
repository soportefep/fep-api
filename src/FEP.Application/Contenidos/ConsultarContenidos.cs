using System.Globalization;
using FEP.Application.Comun;
using FEP.Contracts.Contenidos;

namespace FEP.Application.Contenidos;

/// <summary>
/// Casos de uso de lectura de la portada de la web: noticias destacadas, banners, avisos, patrocinadores, últimas fotos,
/// menú y redes sociales (docs/web-antigua/contenidos.md, lote 1). Diferencias con la web ASP: URLs absolutas y
/// codificadas, enlaces relativos de la web antigua resueltos contra ella, HTML saneado, comillas «``» deshechas,
/// desempate estable y nada de error 500 con menos de seis destacadas. Las últimas fotos solo de galerías y fotos
/// visibles (la web también enseñaba las ocultas).
/// </summary>
public sealed class ConsultarContenidos(IContenidosRepository repositorio, IHtmlSeguro html, OpcionesContenidos opciones)
{
    public const int DestacadasPorDefecto = 6;
    public const int FotosPorDefecto = 3;
    public const int LimiteMaximo = 50;

    /// <summary>Valores admitidos de <c>tipo</c> en los banners.</summary>
    public const string TiposBanner = "interes, destacado, evento";

    public async Task<Resultado<IReadOnlyList<NoticiaDestacadaDto>>> NoticiasDestacadasAsync(int? limite, CancellationToken ct)
    {
        if (Limite(limite, DestacadasPorDefecto) is not { } n)
        {
            return Resultado<IReadOnlyList<NoticiaDestacadaDto>>.Invalido(nameof(limite), $"Entre 1 y {LimiteMaximo}.");
        }

        var filas = await repositorio.NoticiasDestacadasAsync(n, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<NoticiaDestacadaDto>>.Ok([.. filas.Select(f => new NoticiaDestacadaDto(
            f.IdNoticia, Titular(f.Titulo) ?? string.Empty, Titular(f.Resumen), f.Fecha, Fichero(opciones.CarpetaNoticias, f.Foto),
            Enlace(f.Link), Ventana(f.Ventana), f.Orden))]);
    }

    public async Task<Resultado<IReadOnlyList<BannerDto>>> BannersAsync(string? tipo, CancellationToken ct)
    {
        if (!Enum.TryParse<TipoBanner>(tipo, ignoreCase: true, out var t) || !Enum.IsDefined(t) || int.TryParse(tipo, out _))
        {
            return Resultado<IReadOnlyList<BannerDto>>.Invalido(nameof(tipo), $"Valores admitidos: {TiposBanner}.");
        }

        return Resultado<IReadOnlyList<BannerDto>>.Ok(await BannersAsync(t, ct).ConfigureAwait(false));
    }

    private async Task<IReadOnlyList<BannerDto>> BannersAsync(TipoBanner tipo, CancellationToken ct)
    {
        var carpeta = tipo switch
        {
            TipoBanner.Interes => opciones.CarpetaBannersInteres,
            TipoBanner.Destacado => opciones.CarpetaBannersDestacado,
            _ => opciones.CarpetaBannersEvento,
        };
        var nombre = tipo.ToString().ToLowerInvariant();
        var filas = await repositorio.BannersAsync(tipo, ct).ConfigureAwait(false);
        return [.. filas.Select(b => new BannerDto(
            nombre, html.Texto(b.Titulo) ?? string.Empty, html.Sanear(b.Texto), Fichero(carpeta, b.Imagen), Enlace(b.Link), Ventana(b.Ventana), b.Orden))];
    }

    public async Task<IReadOnlyList<AvisoDto>> AvisosAsync(CancellationToken ct)
    {
        var filas = await repositorio.AvisosAsync(ct).ConfigureAwait(false);
        return [.. filas.Select(a => new AvisoDto(a.Fecha, html.Sanear(a.Texto), Enlace(a.Link), Ventana(a.Ventana)))];
    }

    public async Task<IReadOnlyList<PatrocinadorDto>> PatrocinadoresAsync(CancellationToken ct)
    {
        var filas = await repositorio.PatrocinadoresAsync(ct).ConfigureAwait(false);
        return [.. filas.Select(p => new PatrocinadorDto(
            html.Texto(p.Nombre) ?? string.Empty,
            p.Tipo?.Trim() == "C" ? "colaborador" : "patrocinador",
            Fichero(opciones.CarpetaPatrocinadores, p.Logo),
            EnlaceSinEsquema(p.Link),
            p.Orden,
            p.Nivel switch { 1 => "principal", 2 => "patrocinador", 3 => "homologado", _ => null }))];
    }

    public async Task<Resultado<IReadOnlyList<FotoDto>>> UltimasFotosAsync(int? limite, CancellationToken ct)
    {
        if (Limite(limite, FotosPorDefecto) is not { } n)
        {
            return Resultado<IReadOnlyList<FotoDto>>.Invalido(nameof(limite), $"Entre 1 y {LimiteMaximo}.");
        }

        var filas = await repositorio.UltimasFotosAsync(n, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<FotoDto>>.Ok([.. filas.Select(f => new FotoDto(
            f.IdGaleria,
            f.FechaEvento is { } evento ? Fichero(opciones.CarpetaMultimedia + evento.Year.ToString(CultureInfo.InvariantCulture) + "/", f.Archivo) : null,
            html.Texto(f.Subtitulo), f.FechaEvento, f.FechaModificacion))]);
    }

    public async Task<IReadOnlyList<OpcionMenuDto>> MenuAsync(CancellationToken ct)
    {
        var filas = await repositorio.MenuAsync(ct).ConfigureAwait(false);
        var hijos = filas.Where(o => o.Nivel == 2).ToLookup(o => o.Origen);
        OpcionMenuDto Dto(OpcionMenuFila o, IReadOnlyList<OpcionMenuDto> h) =>
            new(o.IdOpcion, html.Texto(o.Texto) ?? string.Empty, Enlace(o.Link), Ventana(o.Ventana), Recortado(o.Icono), o.Orden, h);
        return [.. filas.Where(o => o.Nivel == 1).Select(o => Dto(o, [.. hijos[o.IdOpcion].Select(h => Dto(h, []))]))];
    }

    public async Task<IReadOnlyList<RedSocialDto>> RedesSocialesAsync(CancellationToken ct)
    {
        var filas = await repositorio.RedesSocialesAsync(ct).ConfigureAwait(false);
        return [.. filas.Select(r => new RedSocialDto(html.Texto(r.Nombre) ?? string.Empty, Enlace(r.Url), Recortado(r.Icono), r.Orden))];
    }

    /// <summary>La portada completa en una llamada (las consultas, una detrás de otra en la misma petición).</summary>
    public async Task<PortadaDto> PortadaAsync(CancellationToken ct)
    {
        var destacadas = (await NoticiasDestacadasAsync(null, ct).ConfigureAwait(false)).Valor!;
        var eventos = await BannersAsync(TipoBanner.Evento, ct).ConfigureAwait(false);
        var bloques = await BannersAsync(TipoBanner.Destacado, ct).ConfigureAwait(false);
        var interes = await BannersAsync(TipoBanner.Interes, ct).ConfigureAwait(false);
        var avisos = await AvisosAsync(ct).ConfigureAwait(false);
        var patrocinadores = await PatrocinadoresAsync(ct).ConfigureAwait(false);
        var fotos = (await UltimasFotosAsync(null, ct).ConfigureAwait(false)).Valor!;
        var menu = await MenuAsync(ct).ConfigureAwait(false);
        var redes = await RedesSocialesAsync(ct).ConfigureAwait(false);
        return new PortadaDto(destacadas, eventos, bloques, interes, avisos, patrocinadores, fotos, menu, redes);
    }

    private static int? Limite(int? limite, int porDefecto) => limite switch
    {
        null => porDefecto,
        >= 1 and <= LimiteMaximo => limite,
        _ => null,
    };

    /// <summary>Titular o entradilla: sin etiquetas y con las comillas que la gestión guarda como «``».</summary>
    private string? Titular(string? texto) => html.Texto(texto?.Replace("``", "\"", StringComparison.Ordinal));

    private static string? Recortado(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static string? Ventana(string? ventana) => Recortado(ventana);

    /// <summary>URL absoluta y codificada de un fichero de la web antigua; si ya es una URL, tal cual.</summary>
    public string? Fichero(string carpeta, string? fichero)
    {
        if (Recortado(fichero) is not { } f)
        {
            return null;
        }

        if (EsUrl(f))
        {
            return f;
        }

        var ruta = string.Join('/', f.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
        return opciones.UrlBase + carpeta + ruta;
    }

    /// <summary>
    /// Enlace absoluto: una URL tal cual; una ruta de la web antigua (<c>noticia.asp?Idnoticia=1</c>), contra ella;
    /// «#», vacío o <c>javascript:</c> → <c>null</c>.
    /// </summary>
    public string? Enlace(string? enlace)
    {
        if (Recortado(enlace) is not { } e || e == "#" || e.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return EsUrl(e) ? e : opciones.UrlBase + e.TrimStart('/');
    }

    /// <summary>Enlace guardado sin esquema (patrocinadores): se le añade «https://» si no lo tiene.</summary>
    public static string? EnlaceSinEsquema(string? enlace) =>
        Recortado(enlace) is not { } e ? null : EsUrl(e) ? e : "https://" + e;

    private static bool EsUrl(string texto) =>
        texto.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || texto.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}
