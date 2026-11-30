using Dapper;
using FEP.Application.Contenidos;

namespace FEP.Infrastructure.Datos.Repositorios.Contenidos;

/// <summary>
/// Origen: Documentos_Multimedia.asp, Documentos_Multimedia_Fotos.asp, Documentos_Multimedia_Video.asp y Microsite.asp
/// (ver docs/web-antigua/contenidos.md, 3.4 y 3.9). Parámetros en vez de SQL concatenado (las cuatro páginas tenían
/// inyección SQL sin autenticar); solo lectura (el «previo» sumaba una visita en cada consulta); galerías de la FEP
/// (<c>Fed = 0</c>); micrositios y publicaciones visibles y no borrados (la web no los filtraba).
/// </summary>
internal sealed class MultimediaRepository(IDbConnectionFactory conexiones) : IMultimediaRepository
{
    private const string ColumnasGaleria = """
        CAST(g.IdGaleria AS int) AS IdGaleria, g.Evento, CAST(g.FechaEvento AS datetime) AS FechaEvento, CAST(g.Tipo AS nvarchar(10)) AS Tipo,
        CAST(g.Categoria AS nvarchar(50)) AS Categoria, g.Imagen, CAST(g.NumArchivos AS int) AS NumArchivos, CAST(g.Visitas AS int) AS Visitas, g.Dir
        """;

    public async Task<(int Total, IReadOnlyList<GaleriaFila> Pagina)> GaleriasAsync(FiltroGalerias filtro, CancellationToken ct)
    {
        const string donde = """
            WHERE g.Visible = 'S' AND g.Fed = 0
              AND (@Anio IS NULL OR YEAR(g.FechaEvento) = @Anio)
              AND (@Tipo IS NULL OR g.Tipo = @Tipo)
              AND (@Categoria IS NULL OR g.Categoria = @Categoria)
            """;
        const string sql = $"""
            SELECT COUNT(*) FROM SFEP_Galeria_Multimedia AS g
            {donde};

            SELECT {ColumnasGaleria}
            FROM SFEP_Galeria_Multimedia AS g
            {donde}
            ORDER BY g.FechaEvento DESC, g.IdGaleria DESC
            OFFSET @Saltar ROWS FETCH NEXT @Tomar ROWS ONLY;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            filtro.Anio,
            filtro.Tipo,
            filtro.Categoria,
            Saltar = (filtro.Pagina - 1) * filtro.Limite,
            Tomar = filtro.Limite,
        }, cancellationToken: ct)).ConfigureAwait(false);
        var total = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var filas = await lector.ReadAsync<FilaGaleria>().ConfigureAwait(false);
        return (total, [.. filas.Select(f => f.AFila())]);
    }

    public async Task<IReadOnlyList<int>> AniosGaleriasAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT DISTINCT YEAR(g.FechaEvento) AS Anio FROM SFEP_Galeria_Multimedia AS g
            WHERE g.Visible = 'S' AND g.Fed = 0 AND g.FechaEvento IS NOT NULL
            ORDER BY Anio DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<int>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<(GaleriaFila? Galeria, IReadOnlyList<ElementoGaleriaFila> Elementos)> GaleriaAsync(int id, CancellationToken ct)
    {
        const string sql = $"""
            SELECT {ColumnasGaleria}
            FROM SFEP_Galeria_Multimedia AS g
            WHERE g.IdGaleria = @Id AND g.Visible = 'S' AND g.Fed = 0;

            SELECT a.Archivo, a.Subtitulo, CAST(a.Orden AS int) AS Orden
            FROM SFEP_Galeria_Multimedia_Archivos AS a
            INNER JOIN SFEP_Galeria_Multimedia AS g ON g.IdGaleria = a.IdGaleria
            WHERE a.IdGaleria = @Id AND a.Visible = 'S' AND g.Visible = 'S' AND g.Fed = 0
            ORDER BY a.Orden, a.IdArchivo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        var galeria = await lector.ReadSingleOrDefaultAsync<FilaGaleria>().ConfigureAwait(false);
        var elementos = await lector.ReadAsync<FilaElemento>().ConfigureAwait(false);
        return (galeria?.AFila(), [.. elementos.Select(e => new ElementoGaleriaFila(e.Archivo, e.Subtitulo, e.Orden))]);
    }

    public async Task<(MicrositioFila? Micrositio, IReadOnlyList<OpcionMicrositioFila> Opciones)> MicrositioAsync(int id, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(m.IdMicrosite AS int) AS IdMicrosite, m.Microsite AS Titulo, CAST(m.FechaUlt AS datetime) AS Actualizado
            FROM SFEP_Microsites AS m
            WHERE m.IdMicrosite = @Id AND m.Visible = 'S' AND m.Borrado = 'N';

            SELECT CAST(o.IdMenu AS int) AS IdMenu, o.Menu AS Titulo, CAST(o.Tipo AS nvarchar(30)) AS Tipo, CAST(o.Orden AS int) AS Orden
            FROM SFEP_Microsites_Menus AS o
            INNER JOIN SFEP_Microsites AS m ON m.IdMicrosite = o.IdMicrosite
            WHERE o.IdMicrosite = @Id AND o.Borrado = 'N' AND o.Visible = 'S' AND m.Visible = 'S' AND m.Borrado = 'N'
            ORDER BY o.Orden, o.IdMenu;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        var micrositio = await lector.ReadSingleOrDefaultAsync<FilaMicrositio>().ConfigureAwait(false);
        var opciones = await lector.ReadAsync<FilaOpcion>().ConfigureAwait(false);
        return (
            micrositio is null ? null : new MicrositioFila(micrositio.IdMicrosite, micrositio.Titulo, micrositio.Actualizado),
            [.. opciones.Select(o => new OpcionMicrositioFila(o.IdMenu, o.Titulo, o.Tipo, o.Orden))]);
    }

    public async Task<(PostMicrositioFila? Post, IReadOnlyList<ArchivoMicrositioFila> Archivos)> PublicacionAsync(int idMicrositio, int idOpcion, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) p.Subtitulo, p.Post AS Html
            FROM SFEP_Microsites_Posts AS p
            WHERE p.IdMicrosite = @Micrositio AND p.IdMenu = @Opcion AND p.Visible = 'S' AND p.Borrado = 'N'
            ORDER BY p.IdPost;

            SELECT a.Archivo AS Texto, a.Link, a.Icono
            FROM SFEP_Microsites_Posts AS p
            INNER JOIN SFEP_Microsites_Archivos AS a ON a.IdPost = p.IdPost
            WHERE p.IdMicrosite = @Micrositio AND p.IdMenu = @Opcion AND p.Visible = 'S' AND p.Borrado = 'N'
            ORDER BY p.IdPost, a.IdArchivo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Micrositio = idMicrositio, Opcion = idOpcion }, cancellationToken: ct)).ConfigureAwait(false);
        var post = await lector.ReadSingleOrDefaultAsync<FilaPost>().ConfigureAwait(false);
        var archivos = await lector.ReadAsync<FilaArchivo>().ConfigureAwait(false);
        return (post is null ? null : new PostMicrositioFila(post.Subtitulo, post.Html), [.. archivos.Select(a => new ArchivoMicrositioFila(a.Texto, a.Link, a.Icono))]);
    }

    private sealed class FilaGaleria
    {
        public int IdGaleria { get; set; }
        public string? Evento { get; set; }
        public DateTime? FechaEvento { get; set; }
        public string? Tipo { get; set; }
        public string? Categoria { get; set; }
        public string? Imagen { get; set; }
        public int? NumArchivos { get; set; }
        public int? Visitas { get; set; }
        public string? Dir { get; set; }

        public GaleriaFila AFila() => new(IdGaleria, Evento, FechaEvento, Tipo, Categoria, Imagen, NumArchivos, Visitas, Dir);
    }

    private sealed class FilaElemento
    {
        public string? Archivo { get; set; }
        public string? Subtitulo { get; set; }
        public int? Orden { get; set; }
    }

    private sealed class FilaMicrositio
    {
        public int IdMicrosite { get; set; }
        public string? Titulo { get; set; }
        public DateTime? Actualizado { get; set; }
    }

    private sealed class FilaOpcion
    {
        public int IdMenu { get; set; }
        public string? Titulo { get; set; }
        public string? Tipo { get; set; }
        public int? Orden { get; set; }
    }

    private sealed class FilaPost
    {
        public string? Subtitulo { get; set; }
        public string? Html { get; set; }
    }

    private sealed class FilaArchivo
    {
        public string? Texto { get; set; }
        public string? Link { get; set; }
        public string? Icono { get; set; }
    }
}
