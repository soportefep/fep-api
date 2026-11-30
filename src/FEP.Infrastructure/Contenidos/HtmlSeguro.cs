using System.Net;
using FEP.Application.Contenidos;
using Ganss.Xss;

namespace FEP.Infrastructure.Contenidos;

/// <summary>
/// Saneado con HtmlSanitizer (lista blanca): etiquetas de texto, listas, tablas, enlaces e imágenes; atributos básicos;
/// solo esquemas http, https y mailto. Una etiqueta no permitida se quita pero su texto se conserva (<c>font</c>,
/// <c>center</c>… de la gestión antigua), salvo <c>script</c>, <c>style</c>, <c>iframe</c> y similares, que desaparecen
/// enteras. Los atributos de eventos (<c>on*</c>) y <c>style</c> no se admiten.
/// </summary>
internal sealed class HtmlSeguro : IHtmlSeguro
{
    private static readonly HashSet<string> SinContenido = new(StringComparer.OrdinalIgnoreCase)
    {
        "script", "style", "iframe", "object", "embed", "noscript", "template", "svg", "math", "form", "textarea", "select",
    };

    private readonly HtmlSanitizer saneador = Crear(
        ["a", "b", "strong", "i", "em", "u", "s", "small", "sub", "sup", "br", "p", "div", "span", "h1", "h2", "h3", "h4", "h5", "h6",
         "ul", "ol", "li", "blockquote", "hr", "img", "table", "thead", "tbody", "tr", "td", "th", "caption"],
        ["href", "target", "title", "alt", "src", "width", "height", "colspan", "rowspan"]);

    private readonly HtmlSanitizer soloTexto = Crear([], []);

    private static HtmlSanitizer Crear(string[] etiquetas, string[] atributos)
    {
        var saneador = new HtmlSanitizer(new HtmlSanitizerOptions
        {
            AllowedTags = new HashSet<string>(etiquetas, StringComparer.OrdinalIgnoreCase),
            AllowedAttributes = new HashSet<string>(atributos, StringComparer.OrdinalIgnoreCase),
            AllowedSchemes = new HashSet<string>(["http", "https", "mailto"], StringComparer.OrdinalIgnoreCase),
            UriAttributes = new HashSet<string>(["href", "src"], StringComparer.OrdinalIgnoreCase),
            AllowedCssProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
        })
        {
            KeepChildNodes = true,
        };
        saneador.RemovingTag += (_, e) =>
        {
            if (SinContenido.Contains(e.Tag.LocalName))
            {
                e.Tag.InnerHtml = string.Empty;
            }
        };
        return saneador;
    }

    public string? Sanear(string? html) =>
        string.IsNullOrWhiteSpace(html) ? null : saneador.Sanitize(html).Trim() is { Length: > 0 } limpio ? limpio : null;

    public string? Texto(string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var texto = WebUtility.HtmlDecode(soloTexto.Sanitize(html)).Trim();
        return texto.Length > 0 ? texto : null;
    }
}
