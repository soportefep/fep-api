namespace FEP.Application.Asistente;

/// <summary>Documento del catálogo del asistente (<c>Contenidos/asistente/documentos.json</c>).</summary>
public sealed record DocumentoCorpus(
    string Id,
    string Fichero,
    string Categoria,
    string Titulo,
    string? Descripcion,
    int? Anio,
    bool Vigente,
    string? Url,
    int Paginas,
    bool SinTexto);

/// <summary>Fragmento de texto de un documento (<c>Contenidos/asistente/corpus.json</c>).</summary>
public sealed record FragmentoCorpus(string Id, string Documento, int PaginaDesde, int PaginaHasta, string Texto);

/// <summary>Fragmento encontrado, con su documento y su puntuación (BM25).</summary>
public sealed record ResultadoBusquedaCorpus(FragmentoCorpus Fragmento, DocumentoCorpus Documento, double Puntuacion);

/// <summary>
/// Normativa, circulares, estatutos y memorias que consulta el asistente (lo implementa FEP.Infrastructure con una
/// búsqueda léxica BM25 en memoria: el corpus, ≈1.400 fragmentos y 2 MB, cabe de sobra).
/// </summary>
public interface ICorpusNormativa
{
    /// <summary>Categorías con documentos (reglamentos, circulares, estatutos, instalaciones, memorias…).</summary>
    IReadOnlyList<string> Categorias { get; }

    /// <summary>Catálogo completo, en el orden del fichero.</summary>
    IReadOnlyList<DocumentoCorpus> Documentos { get; }

    /// <summary>Los <paramref name="maximo"/> fragmentos más relevantes para <paramref name="consulta"/>.</summary>
    /// <param name="consulta">Texto libre.</param>
    /// <param name="categoria">Limita a una categoría (o <c>null</c>: todas).</param>
    /// <param name="maximo">Fragmentos máximos.</param>
    IReadOnlyList<ResultadoBusquedaCorpus> Buscar(string consulta, string? categoria, int maximo);
}
