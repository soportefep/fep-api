using System.Globalization;
using System.Text;
using System.Text.Json;
using FEP.Application.Rankings;
using FEP.Contracts.Asistente;
using FEP.Contracts.Rankings;

namespace FEP.Application.Asistente;

/// <summary>Definición de una herramienta que el modelo puede usar (nombre, descripción y JSON Schema de la entrada).</summary>
public sealed record DefinicionHerramienta(string Nombre, string Descripcion, JsonElement Esquema);

/// <summary>Resultado de ejecutar una herramienta: texto para el modelo y fuentes para el usuario.</summary>
public sealed record ResultadoHerramienta(string Contenido, bool EsError, IReadOnlyList<FuenteChatDto> Fuentes)
{
    /// <summary>Error que el modelo debe leer (p. ej. un filtro no válido) para corregir la llamada o explicarlo.</summary>
    public static ResultadoHerramienta Fallo(string mensaje) => new(mensaje, true, []);
}

/// <summary>
/// Herramientas del asistente: buscar en la normativa, listar documentos, listar los rankings de una federación y
/// consultar una clasificación (primeros puestos o el puesto de una licencia). Se ejecutan dentro de la API con los
/// mismos casos de uso (solo lectura) que los endpoints públicos, así que el asistente solo ve lo que ya publica la web.
/// No depende del SDK de Anthropic: se prueba sin red. Origen: web-fep-002 (la búsqueda por nombre y las estadísticas de
/// jugador quedan para otro lote; docs/web-antigua/asistente.md). Un fallo de datos lanza excepción: la registra y se la
/// explica al modelo quien llama (FEP.Infrastructure).
/// </summary>
public sealed class HerramientasAsistente(ICorpusNormativa corpus, ConsultarRankings rankings)
{
    public const string BuscarDocumentos = "buscar_documentos";
    public const string ListarDocumentos = "listar_documentos";
    public const string ListarRankings = "listar_rankings";
    public const string ConsultarRanking = "consultar_ranking";

    /// <summary>Fragmentos por búsqueda.</summary>
    public const int FragmentosPorBusqueda = 6;

    /// <summary>Puestos por defecto que devuelve <see cref="ConsultarRanking"/>.</summary>
    public const int PuestosPorDefecto = 10;

    /// <summary>Puestos máximos (la clasificación completa está en la web).</summary>
    public const int PuestosMaximos = 50;

    /// <summary>Torneos de un jugador que se devuelven (los más recientes).</summary>
    public const int TorneosJugador = 8;

    /// <summary>Caracteres máximos de un resultado (lo que sobra se corta, para no inflar el contexto).</summary>
    public const int LongitudMaximaResultado = 14_000;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    /// <summary>Herramientas, en orden estable (el orden forma parte del prefijo que se cachea).</summary>
    public IReadOnlyList<DefinicionHerramienta> Definiciones { get; } =
    [
        new(BuscarDocumentos,
            "Busca en los documentos oficiales de la FEP (reglamentos, circulares, estatutos, manual de pistas y memorias " +
            "deportivas históricas) y devuelve los fragmentos más relevantes con su documento y páginas. Búsqueda por " +
            "palabras (no semántica): usa los términos que aparecerían en un reglamento en español (\"sanción " +
            "incomparecencia\", \"puntuación ranking veteranos\", \"categoría cadete edad\"), aunque la pregunta sea en " +
            "inglés. Si no encuentras lo que buscas, repite con sinónimos u otra categoría.",
            Esquema("""
            {
              "type": "object",
              "properties": {
                "consulta": { "type": "string", "description": "Palabras clave en español." },
                "categoria": {
                  "type": "string",
                  "enum": ["reglamentos", "circulares", "estatutos", "instalaciones", "memorias"],
                  "description": "Opcional. memorias = resultados y campeones históricos por año."
                }
              },
              "required": ["consulta"],
              "additionalProperties": false
            }
            """)),
        new(ListarDocumentos,
            "Lista los documentos disponibles (título, año, si está vigente y descripción). Útil para preguntas como " +
            "\"¿qué circulares se han publicado?\" o para saber qué reglamento consultar.",
            Esquema("""
            {
              "type": "object",
              "properties": {
                "categoria": { "type": "string", "enum": ["reglamentos", "circulares", "estatutos", "instalaciones", "memorias"] }
              },
              "additionalProperties": false
            }
            """)),
        new(ListarRankings,
            "Lista los rankings publicados de una federación (por defecto la FEP, federación 0): número de ranking " +
            "(tipo), nombre, modalidad, género y categoría. Úsalo para saber qué tipo pasar a consultar_ranking.",
            Esquema("""
            {
              "type": "object",
              "properties": {
                "federacion": { "type": "integer", "description": "0 = FEP (nacional, por defecto); 1-99 = autonómicas." }
              },
              "additionalProperties": false
            }
            """)),
        new(ConsultarRanking,
            "Consulta la clasificación ACTUAL de un ranking (datos en directo de la web): los primeros puestos con " +
            "puntos y torneos o, con una licencia, el puesto de ese jugador o jugadora y sus torneos más recientes en el " +
            "ranking (cuáles suman). Necesita el número de ranking (tipo) de listar_rankings.",
            Esquema("""
            {
              "type": "object",
              "properties": {
                "tipo": { "type": "integer", "description": "Número del ranking (de listar_rankings)." },
                "federacion": { "type": "integer", "description": "0 = FEP (por defecto); 1-99 = autonómicas." },
                "licencia": { "type": "integer", "description": "Número de licencia sin prefijo (opcional)." },
                "limite": { "type": "integer", "description": "Primeros puestos a devolver (1-50, por defecto 10)." }
              },
              "required": ["tipo"],
              "additionalProperties": false
            }
            """)),
    ];

    /// <summary>Ejecuta la herramienta <paramref name="nombre"/> con la entrada que ha generado el modelo.</summary>
    public async Task<ResultadoHerramienta> EjecutarAsync(string nombre, IReadOnlyDictionary<string, JsonElement> entrada, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(entrada);
        return nombre switch
        {
            BuscarDocumentos => Buscar(entrada),
            ListarDocumentos => Listar(entrada),
            ListarRankings => await RankingsAsync(entrada, ct).ConfigureAwait(false),
            ConsultarRanking => await ClasificacionAsync(entrada, ct).ConfigureAwait(false),
            _ => ResultadoHerramienta.Fallo($"Herramienta desconocida: {nombre}."),
        };
    }

    private ResultadoHerramienta Buscar(IReadOnlyDictionary<string, JsonElement> entrada)
    {
        if (Texto(entrada, "consulta") is not { } consulta)
        {
            return ResultadoHerramienta.Fallo("Falta 'consulta'.");
        }

        var categoria = Texto(entrada, "categoria");
        if (categoria is not null && !corpus.Categorias.Contains(categoria, StringComparer.OrdinalIgnoreCase))
        {
            return ResultadoHerramienta.Fallo($"Categoría no válida. Usa una de: {string.Join(", ", corpus.Categorias)}.");
        }

        var resultados = corpus.Buscar(consulta, categoria, FragmentosPorBusqueda);
        if (resultados.Count == 0)
        {
            return new ResultadoHerramienta(
                "Sin resultados. Prueba con otras palabras clave (sinónimos, términos de reglamento) o sin categoría.", false, []);
        }

        var sb = new StringBuilder();
        foreach (var r in resultados)
        {
            var d = r.Documento;
            sb.Append("<fragmento documento=\"").Append(d.Titulo).Append('"');
            sb.Append(" categoria=\"").Append(d.Categoria).Append('"');
            if (d.Anio is { } anio)
            {
                sb.Append(" anio=\"").Append(anio.ToString(CultureInfo.InvariantCulture)).Append('"');
            }

            sb.Append(" vigente=\"").Append(d.Vigente ? "sí" : "no (histórico o sustituido)").Append('"');
            if (r.Fragmento.PaginaDesde > 0)
            {
                sb.Append(" paginas=\"").Append(Paginas(r.Fragmento)).Append('"');
            }

            sb.AppendLine(">");
            sb.AppendLine(r.Fragmento.Texto);
            sb.AppendLine("</fragmento>");
        }

        var fuentes = resultados
            .GroupBy(r => r.Documento.Id, StringComparer.Ordinal)
            .Select(g => new FuenteChatDto("documento", g.First().Documento.Titulo,
                g.All(r => r.Fragmento.PaginaDesde == 0) ? null : "pág. " + string.Join(", ", g
                    .Where(r => r.Fragmento.PaginaDesde > 0)
                    .OrderBy(r => r.Fragmento.PaginaDesde)
                    .Select(r => Paginas(r.Fragmento)).Distinct(StringComparer.Ordinal)),
                g.First().Documento.Url))
            .ToArray();
        return new ResultadoHerramienta(Recortar(sb.ToString()), false, fuentes);
    }

    private ResultadoHerramienta Listar(IReadOnlyDictionary<string, JsonElement> entrada)
    {
        var categoria = Texto(entrada, "categoria");
        var documentos = corpus.Documentos
            .Where(d => categoria is null || string.Equals(d.Categoria, categoria, StringComparison.OrdinalIgnoreCase))
            .Select(d => new { d.Titulo, d.Categoria, d.Anio, d.Vigente, d.Descripcion, Consultable = !d.SinTexto });
        return new ResultadoHerramienta(Recortar(JsonSerializer.Serialize(documentos, Json)), false, []);
    }

    private async Task<ResultadoHerramienta> RankingsAsync(IReadOnlyDictionary<string, JsonElement> entrada, CancellationToken ct)
    {
        var resultado = await rankings.RankingsAsync(Entero(entrada, "federacion") ?? 0, ct).ConfigureAwait(false);
        if (!resultado.EsValido)
        {
            return ResultadoHerramienta.Fallo(resultado.Error!.Mensaje);
        }

        return resultado.Valor!.Count == 0
            ? new ResultadoHerramienta("Esa federación no tiene rankings publicados.", false, [])
            : new ResultadoHerramienta(Recortar(JsonSerializer.Serialize(resultado.Valor, Json)), false, []);
    }

    private async Task<ResultadoHerramienta> ClasificacionAsync(IReadOnlyDictionary<string, JsonElement> entrada, CancellationToken ct)
    {
        if (Entero(entrada, "tipo") is not { } tipo)
        {
            return ResultadoHerramienta.Fallo("Falta 'tipo' (el número del ranking de listar_rankings).");
        }

        var federacion = Entero(entrada, "federacion") ?? 0;
        var lista = await rankings.RankingsAsync(federacion, ct).ConfigureAwait(false);
        if (!lista.EsValido)
        {
            return ResultadoHerramienta.Fallo(lista.Error!.Mensaje);
        }

        if (lista.Valor!.FirstOrDefault(r => r.Tipo == tipo) is not { } ranking)
        {
            return ResultadoHerramienta.Fallo("Ese ranking no existe en esa federación: consulta listar_rankings.");
        }

        if (Entero(entrada, "licencia") is { } licencia)
        {
            return await JugadorAsync(ranking, licencia, ct).ConfigureAwait(false);
        }

        var limite = Math.Clamp(Entero(entrada, "limite") ?? PuestosPorDefecto, 1, PuestosMaximos);
        var pagina = await rankings.ClasificacionAsync(federacion, tipo, null, 1, limite, ct).ConfigureAwait(false);
        if (!pagina.EsValido)
        {
            return ResultadoHerramienta.Fallo(pagina.Error!.Mensaje);
        }

        var contenido = JsonSerializer.Serialize(new { ranking, jugadores = pagina.Valor!.Total, primeros = pagina.Valor.Items }, Json);
        return new ResultadoHerramienta(Recortar(contenido), false, [Fuente(ranking, null)]);
    }

    private async Task<ResultadoHerramienta> JugadorAsync(RankingDto ranking, int licencia, CancellationToken ct)
    {
        var puesto = await rankings.PuestoAsync(ranking.Federacion, ranking.Tipo, licencia, ct).ConfigureAwait(false);
        if (!puesto.EsValido)
        {
            return ResultadoHerramienta.Fallo(puesto.Error!.Mensaje);
        }

        if (puesto.Valor is null)
        {
            return new ResultadoHerramienta("Esa licencia no aparece en este ranking.", false, []);
        }

        var historial = await rankings.HistorialAsync(ranking.Federacion, ranking.Tipo, licencia, ct).ConfigureAwait(false);
        var torneos = historial.EsValido ? historial.Valor!.Take(TorneosJugador) : [];
        var contenido = JsonSerializer.Serialize(new { ranking, puesto = puesto.Valor, torneosRecientes = torneos }, Json);
        return new ResultadoHerramienta(Recortar(contenido), false,
            [Fuente(ranking, string.Create(CultureInfo.InvariantCulture, $"licencia {licencia}"))]);
    }

    private static FuenteChatDto Fuente(RankingDto ranking, string? detalle) => new("ranking", ranking.Nombre, detalle, null);

    private static string Paginas(FragmentoCorpus f) =>
        f.PaginaDesde == f.PaginaHasta
            ? f.PaginaDesde.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{f.PaginaDesde}-{f.PaginaHasta}");

    private static string Recortar(string texto) =>
        texto.Length <= LongitudMaximaResultado ? texto : texto[..LongitudMaximaResultado] + "\n[…resultado recortado]";

    private static string? Texto(IReadOnlyDictionary<string, JsonElement> entrada, string clave) =>
        entrada.TryGetValue(clave, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!.Trim()
            : null;

    private static int? Entero(IReadOnlyDictionary<string, JsonElement> entrada, string clave)
    {
        if (!entrada.TryGetValue(clave, out var v))
        {
            return null;
        }

        return v.ValueKind switch
        {
            JsonValueKind.Number when v.TryGetInt32(out var n) => n,
            JsonValueKind.String when int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) => n,
            _ => null,
        };
    }

    private static JsonElement Esquema(string json)
    {
        using var documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone();
    }
}
