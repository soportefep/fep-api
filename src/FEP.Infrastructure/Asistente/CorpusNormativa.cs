using System.Globalization;
using System.Text;
using System.Text.Json;
using FEP.Application.Asistente;

namespace FEP.Infrastructure.Asistente;

/// <summary>
/// Carga el corpus generado con <c>tools/generar-corpus-asistente.ps1</c> (<c>documentos.json</c> y <c>corpus.json</c>) y
/// lo indexa en memoria para una búsqueda léxica BM25. Singleton: se indexa una vez. El modelo compensa la falta de
/// búsqueda semántica reformulando y repitiendo la búsqueda con otros términos. Origen: web-fep-002 (sin la normativa
/// de cálculo de los rankings, que aún no está en esta API).
/// </summary>
internal sealed class CorpusNormativa : ICorpusNormativa
{
    private const double K1 = 1.2;
    private const double B = 0.75;

    /// <summary>Peso de los documentos históricos (memorias, versiones sustituidas) frente a los vigentes.</summary>
    private const double PesoNoVigente = 0.75;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private static readonly HashSet<string> Vacias = new(StringComparer.Ordinal)
    {
        // Español
        "a", "al", "algo", "ante", "antes", "como", "con", "cual", "cuales", "cuando", "de", "del", "desde", "donde",
        "dos", "el", "ella", "ellas", "ellos", "en", "entre", "era", "es", "esa", "ese", "eso", "esta", "este", "esto",
        "estos", "estas", "fue", "ha", "han", "hay", "la", "las", "le", "les", "lo", "los", "mas", "me", "mi", "mis",
        "muy", "ni", "no", "nos", "o", "os", "para", "pero", "por", "porque", "que", "quien", "se", "segun", "ser",
        "si", "sin", "sobre", "son", "su", "sus", "tambien", "te", "tiene", "tienen", "toda", "todas", "todo", "todos",
        "tu", "tus", "un", "una", "uno", "unos", "unas", "y", "ya", "yo", "puedo", "puede", "pueden", "cuanto", "cuantos",
        "cuanta", "cuantas", "hace", "hacer", "debo", "debe",
        // Inglés (preguntas en inglés sobre textos en español: al menos no puntúan las palabras vacías)
        "the", "of", "and", "to", "in", "is", "for", "on", "what", "how", "which", "who", "can", "do", "does", "are",
        "an", "it", "my", "with", "be", "at", "by", "or", "from", "this", "that", "many", "much",
    };

    private readonly List<DocumentoCorpus> _documentos;
    private readonly Dictionary<string, DocumentoCorpus> _porId;
    private readonly List<FragmentoIndexado> _fragmentos = [];
    private readonly Dictionary<string, List<(int Fragmento, int Frecuencia)>> _invertido = new(StringComparer.Ordinal);
    private readonly double _longitudMedia;

    /// <summary>Lee <c>documentos.json</c> y <c>corpus.json</c> de <paramref name="carpeta"/>; si faltan, el corpus queda vacío.</summary>
    public CorpusNormativa(string carpeta)
    {
        var catalogo = Leer<CatalogoJson>(Path.Combine(carpeta, "documentos.json"));
        var corpus = Leer<CorpusJson>(Path.Combine(carpeta, "corpus.json"));

        _documentos = [.. catalogo?.Documentos ?? []];
        var fragmentos = new List<FragmentoCorpus>(corpus?.Fragmentos ?? []);

        _porId = _documentos.ToDictionary(d => d.Id, StringComparer.Ordinal);
        foreach (var f in fragmentos)
        {
            if (!_porId.TryGetValue(f.Documento, out var doc))
            {
                continue;
            }

            // El título cuenta como parte del fragmento: "reglamento disciplina sanciones" encuentra el reglamento.
            var terminos = Terminos(doc.Titulo + " " + f.Texto);
            var indice = _fragmentos.Count;
            _fragmentos.Add(new FragmentoIndexado(f, doc, terminos.Count));
            foreach (var grupo in terminos.GroupBy(t => t, StringComparer.Ordinal))
            {
                if (!_invertido.TryGetValue(grupo.Key, out var lista))
                {
                    _invertido[grupo.Key] = lista = [];
                }

                lista.Add((indice, grupo.Count()));
            }
        }

        _longitudMedia = _fragmentos.Count == 0 ? 1 : _fragmentos.Average(f => (double)f.Longitud);
        Categorias = _documentos.Select(d => d.Categoria).Distinct(StringComparer.Ordinal).ToArray();
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Categorias { get; }

    /// <inheritdoc />
    public IReadOnlyList<DocumentoCorpus> Documentos => _documentos;

    /// <inheritdoc />
    public IReadOnlyList<ResultadoBusquedaCorpus> Buscar(string consulta, string? categoria, int maximo)
    {
        var terminos = Terminos(consulta).Distinct(StringComparer.Ordinal).ToArray();
        if (terminos.Length == 0 || maximo < 1)
        {
            return [];
        }

        var n = _fragmentos.Count;
        var puntuaciones = new Dictionary<int, double>();
        foreach (var termino in terminos)
        {
            if (!_invertido.TryGetValue(termino, out var apariciones))
            {
                continue;
            }

            var idf = Math.Log(1 + (n - apariciones.Count + 0.5) / (apariciones.Count + 0.5));
            foreach (var (indice, frecuencia) in apariciones)
            {
                var f = _fragmentos[indice];
                if (categoria is not null && !string.Equals(f.Documento.Categoria, categoria, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var tf = frecuencia * (K1 + 1) / (frecuencia + K1 * (1 - B + B * f.Longitud / _longitudMedia));
                puntuaciones[indice] = puntuaciones.GetValueOrDefault(indice) + idf * tf;
            }
        }

        return puntuaciones
            .Select(p =>
            {
                var f = _fragmentos[p.Key];
                // Lo histórico pesa menos salvo que se pida esa categoría (las memorias, para preguntas de historia).
                var peso = f.Documento.Vigente || categoria is not null ? 1 : PesoNoVigente;
                return new ResultadoBusquedaCorpus(f.Fragmento, f.Documento, p.Value * peso);
            })
            .OrderByDescending(r => r.Puntuacion)
            .ThenBy(r => r.Fragmento.Id, StringComparer.Ordinal)
            .Take(maximo)
            .ToArray();
    }

    /// <summary>
    /// Términos normalizados: minúsculas, sin acentos, sin palabras vacías y con un recorte de plurales y género sencillo
    /// ("sanciones" → "sancion", "jugadoras" → "jugador"), suficiente para el vocabulario de los reglamentos.
    /// </summary>
    internal static List<string> Terminos(string texto)
    {
        var resultado = new List<string>();
        var normalizado = texto.Normalize(NormalizationForm.FormD);
        var actual = new StringBuilder();
        foreach (var c in normalizado)
        {
            var categoria = CharUnicodeInfo.GetUnicodeCategory(c);
            if (categoria == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsLetterOrDigit(c))
            {
                actual.Append(char.ToLowerInvariant(c));
            }
            else
            {
                Cerrar();
            }
        }

        Cerrar();
        return resultado;

        void Cerrar()
        {
            if (actual.Length == 0)
            {
                return;
            }

            var t = actual.ToString();
            actual.Clear();
            if (Vacias.Contains(t) || (t.Length == 1 && !char.IsDigit(t[0])))
            {
                return;
            }

            resultado.Add(Raiz(t));
        }
    }

    private static string Raiz(string t)
    {
        if (t.Length <= 4 || t.Any(char.IsDigit))
        {
            return t;
        }

        if (t.EndsWith("ciones", StringComparison.Ordinal)) return t[..^2];      // sanciones → sancion
        if (t.EndsWith("ores", StringComparison.Ordinal)) return t[..^2];        // jugadores → jugador
        if (t.EndsWith("oras", StringComparison.Ordinal)) return t[..^2];        // jugadoras → jugador
        if (t.EndsWith("ora", StringComparison.Ordinal)) return t[..^1];         // jugadora → jugador
        if (t.EndsWith("es", StringComparison.Ordinal) && t.Length > 5 && "lnrdz".Contains(t[^3]))
        {
            return t[..^2];                                                       // nacionales → nacional, mujeres → mujer
        }

        if (t.EndsWith('s')) return t[..^1];                                      // torneos → torneo, clases → clase
        return t;
    }

    private static T? Leer<T>(string ruta) where T : class
        => File.Exists(ruta) ? JsonSerializer.Deserialize<T>(File.ReadAllText(ruta, Encoding.UTF8), Json) : null;

    private sealed record FragmentoIndexado(FragmentoCorpus Fragmento, DocumentoCorpus Documento, int Longitud);

    private sealed record CatalogoJson(List<DocumentoCorpus>? Documentos);

    private sealed record CorpusJson(List<FragmentoCorpus>? Fragmentos);

}
