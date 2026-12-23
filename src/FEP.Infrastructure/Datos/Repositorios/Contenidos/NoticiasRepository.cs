using System.Data;
using Dapper;
using FEP.Application.Contenidos;

namespace FEP.Infrastructure.Datos.Repositorios.Contenidos;

/// <summary>
/// Origen: News.asp, Noticia.asp y MyP_Noticias.asp (ver docs/web-antigua/contenidos.md, 3.1). La web de la FEP
/// (<c>Site = 'FEP'</c>) y, en su sección, la del circuito de menores (<c>MEN</c> y <c>AMB</c>, «las dos»); visibles y no borradas; parámetros en vez de SQL concatenado (News.asp tenía inyección SQL sin
/// autenticar); paginado y con desempate por id.
/// </summary>
internal sealed class NoticiasRepository(IDbConnectionFactory conexiones) : INoticiasRepository
{
    private const string Visibles = "n.Visible = 'S' AND n.Borrado = 'N'";

    private const string Publicada = Visibles + " AND n.Site = 'FEP'";

    /// <summary>Las de la web del circuito de menores (Noticias.asp de esa web): las suyas y las de las dos webs.</summary>
    private const string DelCircuito = Visibles + " AND n.Site IN ('MEN', 'AMB')";

    private const string DeCualquiera = Visibles + " AND n.Site IN ('FEP', 'MEN', 'AMB')";

    private const string ColumnasResumen = """
        CAST(n.IdNoticia AS int) AS IdNoticia, CAST(n.Fecha AS datetime) AS Fecha, n.Titulo, n.DescriCorta AS Resumen, n.Foto, n.Link,
        CAST(n.TipoNoticia AS int) AS TipoNoticia, CAST(n.Visitas AS int) AS Visitas, n.Etiquetas
        """;

    public async Task<(int Total, IReadOnlyList<NoticiaFila> Pagina)> NoticiasAsync(FiltroNoticias filtro, CancellationToken ct)
    {
        var seccion = Condicion(filtro.Seccion);

        // Etiqueta entera dentro de la lista separada por comas (normalizada sin espacios junto a las comas).
        var donde = $"""
            WHERE {seccion}
              AND (@Anio IS NULL OR YEAR(n.Fecha) = @Anio)
              AND (@Mes IS NULL OR MONTH(n.Fecha) = @Mes)
              AND (@Etiqueta IS NULL OR ',' + REPLACE(REPLACE(LTRIM(RTRIM(n.Etiquetas)), ' ,', ','), ', ', ',') + ',' LIKE '%,' + @Etiqueta + ',%' ESCAPE '\')
            {Busqueda(filtro.Palabras)}
            """;
        // Con texto, buscar en el cuerpo de todas las noticias es lo caro: se hace una sola vez (a una tabla temporal) y de
        // ahí salen el total y la página.
        var sql = filtro.Palabras is { Count: > 0 }
            ? $"""
                SELECT n.IdNoticia INTO #Encontradas FROM SFEP_Noticias AS n
                {donde};

                SELECT COUNT(*) FROM #Encontradas;

                SELECT {ColumnasResumen}
                FROM SFEP_Noticias AS n
                WHERE n.IdNoticia IN (SELECT e.IdNoticia FROM #Encontradas AS e)
                ORDER BY n.Fecha DESC, n.IdNoticia DESC
                OFFSET @Saltar ROWS FETCH NEXT @Tomar ROWS ONLY;

                DROP TABLE #Encontradas;
                """
            : $"""
                SELECT COUNT(*) FROM SFEP_Noticias AS n
                {donde};

                SELECT {ColumnasResumen}
                FROM SFEP_Noticias AS n
                {donde}
                ORDER BY n.Fecha DESC, n.IdNoticia DESC
                OFFSET @Saltar ROWS FETCH NEXT @Tomar ROWS ONLY;
                """;
        var etiqueta = filtro.Etiqueta is null ? null : EscaparLike(filtro.Etiqueta);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var parametros = new DynamicParameters(new
        {
            filtro.Anio,
            filtro.Mes,
            Etiqueta = etiqueta,
            Saltar = (filtro.Pagina - 1) * filtro.Limite,
            Tomar = filtro.Limite,
        });
        for (var i = 0; i < (filtro.Palabras?.Count ?? 0); i++)
        {
            parametros.Add($"Palabra{i}", "%" + EscaparLike(filtro.Palabras![i]) + "%", DbType.String, size: 210);
        }

        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        var total = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var filas = await lector.ReadAsync<FilaNoticia>().ConfigureAwait(false);
        return (total, [.. filas.Select(f => f.AFila())]);
    }

    private static string Condicion(SeccionNoticias seccion) => seccion switch
    {
        SeccionNoticias.Adaptado => Publicada + " AND n.Adaptado = 'S'",
        SeccionNoticias.MujerYPadel => Publicada + " AND n.MujerYPadel = 'S'",
        SeccionNoticias.Menores => DelCircuito,
        _ => Publicada + " AND ISNULL(n.Adaptado, 'N') = 'N'",
    };

    /// <summary>
    /// Una condición por palabra: tiene que estar en el titular, la entradilla, el cuerpo o las temáticas, sin distinguir
    /// mayúsculas ni tildes (intercalación CI_AI, válida en compatibilidad 100). Solo nombres de parámetro, nunca el texto.
    /// </summary>
    private static string Busqueda(IReadOnlyList<string>? palabras) =>
        string.Concat(Enumerable.Range(0, palabras?.Count ?? 0).Select(i => string.Join(
            "\n",
            $"  AND (CAST(n.Titulo AS nvarchar(max)) COLLATE Latin1_General_CI_AI LIKE @Palabra{i} ESCAPE '\\'",
            $"    OR CAST(n.DescriCorta AS nvarchar(max)) COLLATE Latin1_General_CI_AI LIKE @Palabra{i} ESCAPE '\\'",
            $"    OR CAST(n.Etiquetas AS nvarchar(max)) COLLATE Latin1_General_CI_AI LIKE @Palabra{i} ESCAPE '\\'",
            $"    OR CAST(n.Noticia AS nvarchar(max)) COLLATE Latin1_General_CI_AI LIKE @Palabra{i} ESCAPE '\\')",
            "")));

    /// <summary>Escapa los comodines de LIKE (con <c>ESCAPE '\'</c>).</summary>
    private static string EscaparLike(string texto) =>
        texto.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal);

    public async Task<IReadOnlyList<int>> AniosAsync(CancellationToken ct, SeccionNoticias seccion = SeccionNoticias.General)
    {
        var sql = $"""
            SELECT DISTINCT YEAR(n.Fecha) AS Anio FROM SFEP_Noticias AS n
            WHERE {Condicion(seccion)} AND n.Fecha IS NOT NULL
            ORDER BY Anio DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<int>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT DISTINCT LTRIM(RTRIM(e.Etiqueta)) AS Etiqueta FROM SFEP_Noticias_Etiquetas AS e
            WHERE e.Etiqueta IS NOT NULL AND LTRIM(RTRIM(e.Etiqueta)) <> ''
            ORDER BY Etiqueta;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<string>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<(NoticiaDetalleFila? Noticia, IReadOnlyList<AdjuntoNoticiaFila> Adjuntos, IReadOnlyList<NoticiaFila> Relacionadas)> NoticiaAsync(
        int id, int relacionadas, CancellationToken ct)
    {
        // Relacionadas, como Noticia.asp: las del primer hashtag de la noticia o, si no tiene, las del hashtag «1». Sin ORDER BY,
        // como el ASP: en la BD real SFEP_Noticias_Hastag no tiene la columna «id» (solo IdNoticia y Hastag), y ordenar por
        // ella daba un 500 en todas las noticias.
        const string sql = $"""
            SELECT CAST(n.IdNoticia AS int) AS IdNoticia, CAST(n.Fecha AS datetime) AS Fecha, CAST(n.FechaMod AS datetime) AS FechaMod,
                   n.Titulo, n.DescriCorta AS Resumen, n.Noticia AS Cuerpo, n.Foto, n.Foto1, CAST(n.Plantilla AS int) AS Plantilla,
                   CAST(n.Visitas AS int) AS Visitas, n.Etiquetas,
                   CAST(CASE WHEN n.Site = 'FEP' THEN 0 ELSE 1 END AS bit) AS Circuito
            FROM SFEP_Noticias AS n
            WHERE n.IdNoticia = @Id AND {DeCualquiera};

            SELECT a.Archivo, a.Link AS Texto, a.Icono
            FROM SFEP_Noticias_Archivos AS a
            WHERE a.IdNoticia = @Id AND EXISTS (SELECT 1 FROM SFEP_Noticias AS n WHERE n.IdNoticia = @Id AND {DeCualquiera})
            ORDER BY a.IdArchivo DESC;

            DECLARE @Hastag varchar(200) = ISNULL(
                (SELECT TOP (1) h.Hastag FROM SFEP_Noticias_Hastag AS h WHERE h.IdNoticia = @Id), '1');

            SELECT TOP (@Relacionadas) {ColumnasResumen}
            FROM SFEP_Noticias AS n
            WHERE {DeCualquiera} AND n.IdNoticia <> @Id
              AND EXISTS (SELECT 1 FROM SFEP_Noticias_Hastag AS h WHERE h.IdNoticia = n.IdNoticia AND h.Hastag = @Hastag)
              AND EXISTS (SELECT 1 FROM SFEP_Noticias AS p WHERE p.IdNoticia = @Id AND p.Visible = 'S' AND p.Borrado = 'N'
                          AND ((p.Site = 'FEP' AND n.Site = 'FEP') OR (p.Site IN ('MEN', 'AMB') AND n.Site IN ('MEN', 'AMB'))))
            ORDER BY n.Fecha DESC, n.IdNoticia DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Id = id, Relacionadas = relacionadas }, cancellationToken: ct)).ConfigureAwait(false);
        var noticia = await lector.ReadSingleOrDefaultAsync<FilaDetalle>().ConfigureAwait(false);
        var adjuntos = await lector.ReadAsync<FilaAdjunto>().ConfigureAwait(false);
        var rel = await lector.ReadAsync<FilaNoticia>().ConfigureAwait(false);
        return (
            noticia is null ? null : new NoticiaDetalleFila(noticia.IdNoticia, noticia.Fecha, noticia.FechaMod, noticia.Titulo, noticia.Resumen,
                noticia.Cuerpo, noticia.Foto, noticia.Foto1, noticia.Plantilla, noticia.Visitas, noticia.Etiquetas, noticia.Circuito),
            [.. adjuntos.Select(a => new AdjuntoNoticiaFila(a.Archivo, a.Texto, a.Icono))],
            [.. rel.Select(f => f.AFila())]);
    }

    private sealed class FilaNoticia
    {
        public int IdNoticia { get; set; }
        public DateTime? Fecha { get; set; }
        public string? Titulo { get; set; }
        public string? Resumen { get; set; }
        public string? Foto { get; set; }
        public string? Link { get; set; }
        public int? TipoNoticia { get; set; }
        public int? Visitas { get; set; }
        public string? Etiquetas { get; set; }

        public NoticiaFila AFila() => new(IdNoticia, Fecha, Titulo, Resumen, Foto, Link, TipoNoticia, Visitas, Etiquetas);
    }

    private sealed class FilaDetalle
    {
        public bool Circuito { get; set; }
        public int IdNoticia { get; set; }
        public DateTime? Fecha { get; set; }
        public DateTime? FechaMod { get; set; }
        public string? Titulo { get; set; }
        public string? Resumen { get; set; }
        public string? Cuerpo { get; set; }
        public string? Foto { get; set; }
        public string? Foto1 { get; set; }
        public int? Plantilla { get; set; }
        public int? Visitas { get; set; }
        public string? Etiquetas { get; set; }
    }

    private sealed class FilaAdjunto
    {
        public string? Archivo { get; set; }
        public string? Texto { get; set; }
        public string? Icono { get; set; }
    }
}
