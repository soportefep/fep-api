using Dapper;
using FEP.Application.Contenidos;

namespace FEP.Infrastructure.Datos.Repositorios.Contenidos;

/// <summary>
/// Origen: index.asp, include\Menus.inc, BarraLateral.inc, PiePagina.inc y API\Produccion\Documentos.asp (ver
/// docs/web-antigua/contenidos.md). Mismos filtros con parámetros; desempate por id donde el ASP no lo tenía; el menú en
/// una consulta (el ASP hacía una por opción, dos veces por página).
/// </summary>
internal sealed class ContenidosRepository(IDbConnectionFactory conexiones) : IContenidosRepository
{
    private async Task<IReadOnlyList<T>> ListaAsync<T>(string sql, object? parametros, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<T>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<DocumentoFederacionFila>> DocumentosFederacionAsync(int federacion, CancellationToken ct)
    {
        const string sql = """
            SELECT a.Archivo, a.Descripcion, CAST(a.Calendario AS nvarchar(10)) AS Calendario
            FROM SFEP_Federaciones_Archivos AS a
            WHERE a.Federacion = @Federacion
            ORDER BY a.QuienMod DESC, a.IdArchivo;
            """;
        var filas = await ListaAsync<FilaDocumento>(sql, new { Federacion = federacion }, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new DocumentoFederacionFila(f.Archivo, f.Descripcion, f.Calendario))];
    }

    public async Task<IReadOnlyList<NoticiaDestacadaFila>> NoticiasDestacadasAsync(int limite, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (@Limite) CAST(n.IdNoticia AS int) AS IdNoticia, CAST(n.Fecha AS datetime) AS Fecha, n.Titulo,
                   n.DescriCorta AS Resumen, n.Foto, n.Link, n.Ventana, CAST(n.Orden AS int) AS Orden
            FROM SFEP_Noticias AS n
            WHERE n.Visible = 'S' AND n.Borrado = 'N' AND n.Destacada = 'S' AND n.Site = 'FEP' AND n.Orden <> 0
            ORDER BY n.Orden, n.IdNoticia DESC;
            """;
        var filas = await ListaAsync<FilaNoticia>(sql, new { Limite = limite }, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new NoticiaDestacadaFila(f.IdNoticia, f.Fecha, f.Titulo, f.Resumen, f.Foto, f.Link, f.Ventana, f.Orden))];
    }

    public async Task<IReadOnlyList<BannerFila>> BannersAsync(TipoBanner tipo, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(b.IdBanner AS int) AS IdBanner, b.Banner AS Titulo, b.Texto, b.Imagen, b.Link, b.Ventana, CAST(b.Orden AS int) AS Orden
            FROM SFEP_Banners AS b
            WHERE b.Borrado = 'N' AND RTRIM(b.Tipo) = @Tipo AND b.Visible = 'S' AND b.Portal = 'FEP'
            ORDER BY b.Orden, b.IdBanner;
            """;
        var filas = await ListaAsync<FilaBanner>(sql, new { Tipo = tipo.ToString() }, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new BannerFila(f.IdBanner, f.Titulo, f.Texto, f.Imagen, f.Link, f.Ventana, f.Orden))];
    }

    public async Task<IReadOnlyList<AvisoFila>> AvisosAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(a.IdAviso AS int) AS IdAviso, CAST(a.Fecha AS datetime) AS Fecha, a.Aviso AS Texto, a.Link, a.Ventana
            FROM SFEP_Avisos AS a
            WHERE a.Visible = 'S' AND a.Borrado = 'N' AND (a.Portal = 'FEP' OR a.Portal = 'AMB')
            ORDER BY a.Fecha DESC, a.IdAviso DESC;
            """;
        var filas = await ListaAsync<FilaAviso>(sql, null, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new AvisoFila(f.IdAviso, f.Fecha, f.Texto, f.Link, f.Ventana))];
    }

    public async Task<IReadOnlyList<PatrocinadorFila>> PatrocinadoresAsync(CancellationToken ct)
    {
        // Nivel (1 principal, 2 patrocinador, 3 producto homologado) es una columna nueva (docs/sql/patrocinadores-nivel.sql).
        // Mientras sistemas no la cree, la consulta sigue funcionando y el nivel sale vacío: la parte que la nombra va en
        // sp_executesql, porque SQL Server rechaza el lote entero si una columna no existe, aunque esté en la rama que no se ejecuta.
        const string sql = """
            IF COL_LENGTH('dbo.SFEP_Patrocinadores', 'Nivel') IS NOT NULL
                EXEC sp_executesql N'
                    SELECT CAST(p.IdPatrocinador AS int) AS IdPatrocinador, p.Patrocinador AS Nombre, p.Logo, p.Link,
                           CAST(p.Orden AS int) AS Orden, CAST(p.Tipo AS nvarchar(10)) AS Tipo, CAST(p.Nivel AS int) AS Nivel
                    FROM SFEP_Patrocinadores AS p
                    WHERE p.Borrado = ''N'' AND p.Ver = ''S'' AND p.Federacion = 0
                    ORDER BY p.Orden, p.IdPatrocinador;';
            ELSE
                SELECT CAST(p.IdPatrocinador AS int) AS IdPatrocinador, p.Patrocinador AS Nombre, p.Logo, p.Link,
                       CAST(p.Orden AS int) AS Orden, CAST(p.Tipo AS nvarchar(10)) AS Tipo, CAST(NULL AS int) AS Nivel
                FROM SFEP_Patrocinadores AS p
                WHERE p.Borrado = 'N' AND p.Ver = 'S' AND p.Federacion = 0
                ORDER BY p.Orden, p.IdPatrocinador;
            """;
        var filas = await ListaAsync<FilaPatrocinador>(sql, null, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new PatrocinadorFila(f.IdPatrocinador, f.Nombre, f.Logo, f.Link, f.Orden, f.Tipo, f.Nivel))];
    }

    public async Task<IReadOnlyList<FotoGaleriaFila>> UltimasFotosAsync(int limite, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (@Limite) CAST(g.IdGaleria AS int) AS IdGaleria, a.Archivo, a.Subtitulo, CAST(g.FechaEvento AS datetime) AS FechaEvento,
                   CAST(a.FechaMod AS datetime) AS FechaModificacion
            FROM SFEP_Galeria_Multimedia AS g
            INNER JOIN SFEP_Galeria_Multimedia_Archivos AS a ON g.IdGaleria = a.IdGaleria
            WHERE g.Tipo = 'FOT' AND g.Fed = 0 AND g.Visible = 'S' AND a.Visible = 'S'
            ORDER BY a.FechaMod DESC, a.IdArchivo DESC;
            """;
        var filas = await ListaAsync<FilaFoto>(sql, new { Limite = limite }, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new FotoGaleriaFila(f.IdGaleria, f.Archivo, f.Subtitulo, f.FechaEvento, f.FechaModificacion))];
    }

    public async Task<IReadOnlyList<OpcionMenuFila>> MenuAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(m.IdOpcion AS int) AS IdOpcion, m.Opcion AS Texto, CAST(m.Orden AS int) AS Orden, m.Link, m.Ventana, m.Icono,
                   CAST(m.Nivel AS int) AS Nivel, CAST(m.Origen AS int) AS Origen
            FROM SFEP_Web_Menu AS m
            WHERE m.Site = 'FEP' AND m.Nivel IN (1, 2)
            ORDER BY m.Nivel, m.Orden, m.IdOpcion;
            """;
        var filas = await ListaAsync<FilaMenu>(sql, null, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new OpcionMenuFila(f.IdOpcion, f.Texto, f.Orden, f.Link, f.Ventana, f.Icono, f.Nivel, f.Origen))];
    }

    public async Task<IReadOnlyList<RedSocialFila>> RedesSocialesAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT r.Red AS Nombre, r.URLRED AS Url, r.Icono, CAST(r.Orden AS int) AS Orden
            FROM SFEP_Web_RS AS r
            ORDER BY r.Orden, r.Red;
            """;
        var filas = await ListaAsync<FilaRed>(sql, null, ct).ConfigureAwait(false);
        return [.. filas.Select(f => new RedSocialFila(f.Nombre, f.Url, f.Icono, f.Orden))];
    }

    private sealed class FilaDocumento
    {
        public string? Archivo { get; set; }
        public string? Descripcion { get; set; }
        public string? Calendario { get; set; }
    }

    private sealed class FilaNoticia
    {
        public int IdNoticia { get; set; }
        public DateTime? Fecha { get; set; }
        public string? Titulo { get; set; }
        public string? Resumen { get; set; }
        public string? Foto { get; set; }
        public string? Link { get; set; }
        public string? Ventana { get; set; }
        public int? Orden { get; set; }
    }

    private sealed class FilaBanner
    {
        public int IdBanner { get; set; }
        public string? Titulo { get; set; }
        public string? Texto { get; set; }
        public string? Imagen { get; set; }
        public string? Link { get; set; }
        public string? Ventana { get; set; }
        public int? Orden { get; set; }
    }

    private sealed class FilaAviso
    {
        public int IdAviso { get; set; }
        public DateTime? Fecha { get; set; }
        public string? Texto { get; set; }
        public string? Link { get; set; }
        public string? Ventana { get; set; }
    }

    private sealed class FilaPatrocinador
    {
        public int IdPatrocinador { get; set; }
        public string? Nombre { get; set; }
        public string? Logo { get; set; }
        public string? Link { get; set; }
        public int? Orden { get; set; }
        public string? Tipo { get; set; }
        public int? Nivel { get; set; }
    }

    private sealed class FilaFoto
    {
        public int IdGaleria { get; set; }
        public string? Archivo { get; set; }
        public string? Subtitulo { get; set; }
        public DateTime? FechaEvento { get; set; }
        public DateTime? FechaModificacion { get; set; }
    }

    private sealed class FilaMenu
    {
        public int IdOpcion { get; set; }
        public string? Texto { get; set; }
        public int? Orden { get; set; }
        public string? Link { get; set; }
        public string? Ventana { get; set; }
        public string? Icono { get; set; }
        public int? Nivel { get; set; }
        public int? Origen { get; set; }
    }

    private sealed class FilaRed
    {
        public string? Nombre { get; set; }
        public string? Url { get; set; }
        public string? Icono { get; set; }
        public int? Orden { get; set; }
    }
}
