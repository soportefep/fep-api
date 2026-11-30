namespace FEP.Application.Contenidos;

/// <summary>
/// Dónde están los ficheros de la web antigua (configuración <c>Contenidos:*</c>). Por decisión del 30/11/2026, las
/// carpetas son las que pinta hoy la web, aunque la gestión suba algunos ficheros a otra (ver
/// docs/web-antigua/contenidos.md, dudas 1 y 2): si sistemas confirma otra, se cambia aquí sin desplegar código.
/// </summary>
public sealed record OpcionesContenidos
{
    /// <summary>Raíz de la web antigua; también resuelve los enlaces relativos (<c>noticia.asp?…</c>).</summary>
    public string UrlBase { get; init; } = "https://www.padelfederacion.es/";

    public string CarpetaNoticias { get; init; } = "refs/Noticias/";

    public string CarpetaBannersInteres { get; init; } = "refs/images/banners/";

    /// <summary>La web pinta los destacados desde <c>refs/images/</c>; la gestión los sube a <c>refs/images/Banners/</c>.</summary>
    public string CarpetaBannersDestacado { get; init; } = "refs/images/";

    public string CarpetaBannersEvento { get; init; } = "refs/images/Banners/";

    /// <summary>La web pinta los logos desde <c>refs/images/banners/</c>; la gestión los sube a <c>Paginas/images/</c>.</summary>
    public string CarpetaPatrocinadores { get; init; } = "refs/images/banners/";

    public string CarpetaMultimedia { get; init; } = "refs/Multimedia/";

    /// <summary>Banderas de las federaciones (<c>&lt;id&gt;.jpg</c>, Datos_Federacion.asp).</summary>
    public string CarpetaBanderas { get; init; } = "refs/images/";
}
