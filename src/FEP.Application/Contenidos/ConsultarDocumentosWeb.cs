using FEP.Application.Comun;
using FEP.Contracts.Comun;
using FEP.Contracts.Contenidos;

namespace FEP.Application.Contenidos;

/// <summary>
/// Lote 2 de contenidos: documentos por categoría (Documentos_*.asp) y circulares (Documentos_Circulares.asp). Ver
/// docs/web-antigua/contenidos.md, 3.2 y 3.3. Diferencias con la web ASP: siempre documentos de la FEP (mantenimiento
/// mezclaba los de otras federaciones), cada circular con SU fichero (la web enlazaba todas a la misma), filtros y
/// paginación en el servidor, URLs absolutas y codificadas, títulos sin HTML. Dopaje no se publica: hoy la página no
/// pinta su lista (decisión pendiente, duda 7).
/// </summary>
public sealed class ConsultarDocumentosWeb(IDocumentosWebRepository repositorio, IHtmlSeguro html, OpcionesContenidos opciones)
{
    /// <summary>Categoría pública → (valor de <c>Pagina</c> en la BD, ¿por revisión descendente? si no, por texto).</summary>
    private static readonly Dictionary<string, (string Pagina, bool PorRevision)> Categorias = new(StringComparer.OrdinalIgnoreCase)
    {
        ["estatutos"] = ("estatutos", true),
        ["memorias"] = ("memorias", true),
        ["normativas"] = ("normativa", true),
        ["reglamentos"] = ("reglamento", false),
        ["tarifas-arbitraje"] = ("tarifas", false),
        ["ayudas"] = ("ayudas", false),
        ["mantenimiento"] = ("mantenimiento", true),
    };

    public static string CategoriasAdmitidas => string.Join(", ", Categorias.Keys);

    private const string CarpetaDocumentos = "refs/docs/";

    public async Task<Resultado<DocumentosCategoriaDto>> DocumentosAsync(string? categoria, CancellationToken ct)
    {
        if (categoria is null || !Categorias.TryGetValue(categoria, out var c))
        {
            return Resultado<DocumentosCategoriaDto>.Invalido(nameof(categoria), $"Valores admitidos: {CategoriasAdmitidas}.");
        }

        var filas = await repositorio.DocumentosAsync(c.Pagina, c.PorRevision, ct).ConfigureAwait(false);
        return Resultado<DocumentosCategoriaDto>.Ok(new(categoria.ToLowerInvariant(), [.. filas.Select(d => new DocumentoWebDto(
            html.Texto(d.Texto) ?? string.Empty, Recortado(d.Revision), Url(d.Archivo), Recortado(d.Icono)?.ToLowerInvariant()))]));
    }

    public async Task<Resultado<PaginaDto<CircularDto>>> CircularesAsync(
        int? anio, int? mes, string? texto, int pagina, int limite, CancellationToken ct)
    {
        if (pagina is < 1 or > 10_000 || limite is < 1 or > 100)
        {
            return Resultado<PaginaDto<CircularDto>>.Invalido(nameof(limite), "La página debe estar entre 1 y 10000 y el límite entre 1 y 100.");
        }

        if (anio is < 1900 or > 2100 || mes is < 1 or > 12)
        {
            return Resultado<PaginaDto<CircularDto>>.Invalido(nameof(mes), "El año debe estar entre 1900 y 2100 y el mes entre 1 y 12.");
        }

        var (total, filas) = await repositorio.CircularesAsync(new FiltroCirculares(anio, mes, Recortado(texto), pagina, limite), ct).ConfigureAwait(false);
        return Resultado<PaginaDto<CircularDto>>.Ok(new(total, pagina, limite, [.. filas.Select(f => new CircularDto(
            f.IdCircular, html.Texto(f.Nombre) ?? string.Empty, html.Texto(f.Contenido), f.Fecha, Url(f.Linka)))]));
    }

    public Task<IReadOnlyList<int>> AniosCircularesAsync(CancellationToken ct) => repositorio.AniosCircularesAsync(ct);

    private static string? Recortado(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>URL absoluta y codificada de <c>refs/docs/&lt;fichero&gt;</c>; si ya es una URL, tal cual.</summary>
    private string? Url(string? fichero)
    {
        if (Recortado(fichero) is not { } f)
        {
            return null;
        }

        if (f.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || f.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return f;
        }

        return opciones.UrlBase + CarpetaDocumentos
            + string.Join('/', f.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
    }
}
