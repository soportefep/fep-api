using FEP.Application.Comun;
using FEP.Contracts.Comun;
using FEP.Contracts.Contenidos;

namespace FEP.Application.Contenidos;

/// <summary>
/// Lote 3 de contenidos: noticias (News.asp, Noticia.asp, MyP_Noticias.asp; docs/web-antigua/contenidos.md, 3.1).
/// Diferencias con la web ASP: sin inyección SQL; paginado (sin año, todas las noticias de la más reciente a la más
/// antigua); la etiqueta se busca entera en la lista de temáticas (la web buscaba un trozo de texto); solo noticias de la
/// web de la FEP y, en la sección «menores», de la del circuito (el detalle enseñaba las de otras webs por id); 404 si no existe o no se publica (hoy, 500 o redirección);
/// cuerpo HTML saneado; relacionadas limitadas a 6; no cuenta visitas (la web tampoco).
/// </summary>
public sealed class ConsultarNoticias(INoticiasRepository repositorio, IHtmlSeguro html, OpcionesContenidos opciones, ConsultarContenidos enlaces)
{
    public const int Relacionadas = 6;

    private static readonly Dictionary<string, SeccionNoticias> Secciones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["general"] = SeccionNoticias.General,
        ["adaptado"] = SeccionNoticias.Adaptado,
        ["mujer-y-padel"] = SeccionNoticias.MujerYPadel,
        ["menores"] = SeccionNoticias.Menores,
    };

    public async Task<Resultado<PaginaDto<NoticiaResumenDto>>> NoticiasAsync(
        string? seccion, int? anio, int? mes, string? etiqueta, int pagina, int limite, CancellationToken ct, string? texto = null)
    {
        var s = SeccionNoticias.General;
        if (seccion is not null && !Secciones.TryGetValue(seccion, out s))
        {
            return Resultado<PaginaDto<NoticiaResumenDto>>.Invalido(nameof(seccion), "Valores admitidos: general, adaptado, mujer-y-padel, menores.");
        }

        if (pagina is < 1 or > 10_000 || limite is < 1 or > 100)
        {
            return Resultado<PaginaDto<NoticiaResumenDto>>.Invalido(nameof(limite), "La página debe estar entre 1 y 10000 y el límite entre 1 y 100.");
        }

        if (anio is < 1900 or > 2100 || mes is < 1 or > 12 || (mes is not null && anio is null))
        {
            return Resultado<PaginaDto<NoticiaResumenDto>>.Invalido(nameof(mes), "El año debe estar entre 1900 y 2100 y el mes (1–12) va con un año.");
        }

        var palabras = Palabras(texto);
        if (!string.IsNullOrWhiteSpace(texto) && (texto.Trim().Length is < 2 or > 100 || palabras.Count == 0))
        {
            return Resultado<PaginaDto<NoticiaResumenDto>>.Invalido("q", "El texto a buscar debe tener entre 2 y 100 caracteres.");
        }

        var filtro = new FiltroNoticias(s, anio, mes, string.IsNullOrWhiteSpace(etiqueta) ? null : etiqueta.Trim(), pagina, limite, palabras.Count == 0 ? null : palabras);
        var (total, filas) = await repositorio.NoticiasAsync(filtro, ct).ConfigureAwait(false);
        return Resultado<PaginaDto<NoticiaResumenDto>>.Ok(new(total, pagina, limite, [.. filas.Select(f => Resumen(f, s == SeccionNoticias.Menores))]));
    }

    /// <summary>Palabras del texto a buscar: hasta <see cref="MaxPalabras"/>, sin repetir y de al menos 2 letras.</summary>
    public static IReadOnlyList<string> Palabras(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? []
            : [.. texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(p => p.Length >= 2).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxPalabras)];

    /// <summary>Palabras que se buscan como mucho.</summary>
    public const int MaxPalabras = 5;

    /// <summary>Años con noticias de una sección (por defecto, la general).</summary>
    public async Task<Resultado<IReadOnlyList<int>>> AniosAsync(string? seccion, CancellationToken ct)
    {
        var s = SeccionNoticias.General;
        return seccion is not null && !Secciones.TryGetValue(seccion, out s)
            ? Resultado<IReadOnlyList<int>>.Invalido(nameof(seccion), "Valores admitidos: general, adaptado, mujer-y-padel, menores.")
            : Resultado<IReadOnlyList<int>>.Ok(await repositorio.AniosAsync(ct, s).ConfigureAwait(false));
    }

    public Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct) => repositorio.EtiquetasAsync(ct);

    /// <summary>Una noticia publicada de la FEP o del circuito de menores; <c>null</c> si no existe o no se publica.</summary>
    public async Task<NoticiaDto?> NoticiaAsync(int id, CancellationToken ct)
    {
        var (n, adjuntos, relacionadas) = await repositorio.NoticiaAsync(id, Relacionadas, ct).ConfigureAwait(false);
        if (n is null)
        {
            return null;
        }

        return new NoticiaDto(
            n.IdNoticia, Titular(n.Titulo) ?? string.Empty, Titular(n.Resumen), html.Sanear(n.Cuerpo), n.Fecha, n.FechaMod,
            enlaces.Fichero(opciones.CarpetaNoticias, n.Foto),
            n.Plantilla == 1 ? enlaces.Fichero(opciones.CarpetaNoticias, n.Foto1) : null,
            n.Visitas ?? 0, Etiquetas(n.Etiquetas),
            [.. adjuntos.Select(a => new AdjuntoNoticiaDto(
                html.Texto(a.Texto) ?? string.Empty, enlaces.Fichero(opciones.CarpetaNoticias, a.Archivo),
                string.IsNullOrWhiteSpace(a.Icono) ? null : a.Icono.Trim().ToLowerInvariant()))],
            [.. relacionadas.Select(r => Resumen(r, n.Circuito))], n.Circuito);
    }

    /// <summary>
    /// Noticia de un listado. Las del circuito solo tienen enlace propio si es una dirección completa, como en su Noticias.asp;
    /// las demás se abren en su página.
    /// </summary>
    private NoticiaResumenDto Resumen(NoticiaFila f, bool circuito) => new(
        f.IdNoticia, Titular(f.Titulo) ?? string.Empty, Titular(f.Resumen), f.Fecha, enlaces.Fichero(opciones.CarpetaNoticias, f.Foto),
        circuito && f.Link?.Trim().StartsWith("http", StringComparison.OrdinalIgnoreCase) != true ? null : enlaces.Enlace(f.Link), f.TipoNoticia == 1, f.Visitas ?? 0, Etiquetas(f.Etiquetas));

    private string? Titular(string? texto) => html.Texto(texto?.Replace("``", "\"", StringComparison.Ordinal));

    /// <summary>Temáticas: la gestión las guarda separadas por comas (con espacios sueltos).</summary>
    public static IReadOnlyList<string> Etiquetas(string? etiquetas) =>
        etiquetas is null ? [] : [.. etiquetas.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase)];
}
