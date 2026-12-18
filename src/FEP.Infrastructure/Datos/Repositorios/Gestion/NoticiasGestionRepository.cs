using System.Data;
using System.Data.Common;
using Dapper;
using FEP.Application.Gestion;

namespace FEP.Infrastructure.Datos.Repositorios.Gestion;

/// <summary>
/// Noticias de la gestión (antes gestion/Noticias*.asp y noticias/api.asp). Mismas tablas y mismos valores que el SFEP,
/// con parámetros, filtrado siempre por la web (<c>Site</c>) del usuario y cada escritura en una transacción. Las columnas
/// que la gestión antigua ha guardado como texto se leen con <see cref="SqlTolerante"/>; el cuerpo, como nvarchar(max)
/// (puede ser <c>text</c>). Compatible con SQL 2008.
/// </summary>
internal sealed class NoticiasGestionRepository(IDbConnectionFactory conexiones) : INoticiasGestionRepository
{
    private sealed class Actual
    {
        public string? Titulo { get; init; }

        public string? Foto { get; init; }

        public int? Tipo { get; init; }

        public int? Plantilla { get; init; }
    }

    private const string Viva = "n.Site = @Site AND n.Borrado = 'N'";

    private static readonly string ColumnasFila = $"""
        CAST(n.IdNoticia AS int) AS IdNoticia, CAST(n.Fecha AS datetime) AS Fecha, CAST(n.Titulo AS nvarchar(500)) AS Titulo,
        CAST(n.Foto AS nvarchar(200)) AS Foto, CAST(n.Visible AS nvarchar(1)) AS Visible, CAST(n.Destacada AS nvarchar(1)) AS Destacada,
        {SqlTolerante.Entero("n.Orden")} AS Orden, CAST(n.Etiquetas AS nvarchar(500)) AS Etiquetas,
        CAST(n.DescriCorta AS nvarchar(2000)) AS Resumen
        """;

    // ---------- Lectura ----------

    public async Task<IReadOnlyList<int>> AniosAsync(string site, CancellationToken ct) =>
        await ListaAsync<int>($"SELECT DISTINCT YEAR(n.Fecha) FROM SFEP_Noticias AS n WHERE {Viva} AND n.Fecha IS NOT NULL ORDER BY 1 DESC;",
            new { Site = site }, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<NoticiaGestionFila>> DelAnioAsync(string site, int anio, CancellationToken ct) =>
        await ListaAsync<NoticiaGestionFila>($"""
            SELECT {ColumnasFila} FROM SFEP_Noticias AS n
            WHERE {Viva} AND n.Fecha >= @Desde AND n.Fecha < @Hasta
            ORDER BY n.Fecha DESC, n.IdNoticia DESC;
            """, new { Site = site, Desde = new DateTime(anio, 1, 1), Hasta = new DateTime(anio + 1, 1, 1) }, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<NoticiaGestionFila>> DestacadasAsync(string site, CancellationToken ct) =>
        await ListaAsync<NoticiaGestionFila>($"""
            SELECT {ColumnasFila} FROM SFEP_Noticias AS n
            WHERE {Viva} AND n.Destacada = 'S'
            ORDER BY {SqlTolerante.Entero("n.Orden")}, n.Fecha DESC;
            """, new { Site = site }, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<NoticiaGestionFila>> CandidatasBannerAsync(int fija, CancellationToken ct) =>
        await ListaAsync<NoticiaGestionFila>($"""
            SELECT TOP (40) {ColumnasFila} FROM SFEP_Noticias AS n
            WHERE (n.Site = 'FEP' AND n.Borrado = 'N' AND n.Visible = 'S' AND ISNULL(n.Foto, '') <> '') OR n.IdNoticia = @Fija
            ORDER BY n.Fecha DESC, n.IdNoticia DESC;
            """, new { Fija = fija }, ct).ConfigureAwait(false);

    public async Task<NoticiaEdicionFila?> NoticiaAsync(int id, string site, CancellationToken ct)
    {
        var sql = $"""
            SELECT CAST(n.IdNoticia AS int) AS IdNoticia, CAST(n.Fecha AS datetime) AS Fecha, CAST(n.Titulo AS nvarchar(500)) AS Titulo,
                   CAST(n.DescriCorta AS nvarchar(2000)) AS Resumen, CAST(n.Foto AS nvarchar(200)) AS Foto, CAST(n.Link AS nvarchar(500)) AS Link,
                   CAST(n.Destacada AS nvarchar(1)) AS Destacada, {SqlTolerante.Entero("n.Orden")} AS Orden, CAST(n.Visible AS nvarchar(1)) AS Visible,
                   {SqlTolerante.Entero("n.TipoNoticia")} AS TipoNoticia, CAST(n.Etiquetas AS nvarchar(500)) AS Etiquetas,
                   {SqlTolerante.Entero("n.Torneo")} AS Torneo, {SqlTolerante.Entero("n.Apartado")} AS Apartado,
                   {SqlTolerante.Entero("n.Microsite")} AS Microsite, CAST(n.MujerYPadel AS nvarchar(1)) AS MujerYPadel,
                   CAST(n.Adaptado AS nvarchar(1)) AS Adaptado, CAST(n.Noticia AS nvarchar(max)) AS Cuerpo,
                   (SELECT TOP (1) CAST(t.Torneo AS nvarchar(300)) FROM SFEP_Torneos AS t WHERE t.IdPrueba = {SqlTolerante.Entero("n.Torneo")}) AS TorneoTexto,
                   (SELECT TOP (1) CAST(h.Hastag AS nvarchar(200)) FROM SFEP_Noticias_Hastag AS h WHERE h.IdNoticia = n.IdNoticia ORDER BY h.Hastag) AS Hashtag
            FROM SFEP_Noticias AS n
            WHERE n.IdNoticia = @Id AND {Viva};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<NoticiaEdicionFila>(new CommandDefinition(sql, new { Id = id, Site = site }, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DocumentoNoticiaFila>> DocumentosAsync(int id, CancellationToken ct) =>
        await ListaAsync<DocumentoNoticiaFila>("""
            SELECT CAST(a.IdArchivo AS int) AS IdArchivo, CAST(a.Archivo AS nvarchar(500)) AS Archivo, CAST(a.Link AS nvarchar(300)) AS Link,
                   CAST(a.Icono AS nvarchar(10)) AS Icono
            FROM SFEP_Noticias_Archivos AS a WHERE a.IdNoticia = @Id ORDER BY a.IdArchivo;
            """, new { Id = id }, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<TorneoCatalogoFila>> TorneosAsync(int federacion, DateTime desde, CancellationToken ct) =>
        await ListaAsync<TorneoCatalogoFila>($"""
            SELECT CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.Torneo AS nvarchar(300)) AS Torneo, {SqlTolerante.Fecha("t.FechaInicio")} AS FechaInicio,
                   {SqlTolerante.Fecha("t.FechaFin")} AS FechaFin, CAST(t.Ciudad AS nvarchar(100)) AS Ciudad
            FROM SFEP_Torneos AS t
            WHERE t.IdFederacion = @Federacion AND {SqlTolerante.Fecha("t.FechaFin")} >= @Desde
            ORDER BY {SqlTolerante.Fecha("t.FechaFin")} DESC, t.IdPrueba DESC;
            """, new { Federacion = federacion, Desde = desde }, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<OpcionCatalogoFila>> ApartadosAsync(string site, CancellationToken ct) =>
        await ListaAsync<OpcionCatalogoFila>("""
            SELECT CAST(w.IdApartado AS int) AS Id, CAST(w.Apartado AS nvarchar(300)) AS Texto
            FROM SFEP_Web AS w WHERE w.Site = @Site ORDER BY w.Apartado;
            """, new { Site = site }, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<OpcionCatalogoFila>> MicrositesAsync(CancellationToken ct) =>
        await ListaAsync<OpcionCatalogoFila>("""
            SELECT CAST(m.IdMicrosite AS int) AS Id, CAST(m.Microsite AS nvarchar(300)) AS Texto
            FROM SFEP_Microsites AS m WHERE UPPER(ISNULL(CAST(m.Borrado AS nvarchar(5)), 'N')) <> 'S' ORDER BY m.IdMicrosite DESC;
            """, null, ct).ConfigureAwait(false);

    public async Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct) =>
        await ListaAsync<string>("""
            SELECT LTRIM(RTRIM(CAST(e.Etiqueta AS nvarchar(100)))) FROM SFEP_Noticias_Etiquetas AS e
            WHERE e.Etiqueta IS NOT NULL ORDER BY 1;
            """, null, ct).ConfigureAwait(false);

    // Por la web de la noticia: la gestión antigua no siempre rellena el Site del hashtag.
    public async Task<IReadOnlyList<string>> HashtagsAsync(string site, CancellationToken ct) =>
        await ListaAsync<string>("""
            SELECT TOP (80) LTRIM(RTRIM(CAST(h.Hastag AS nvarchar(200))))
            FROM SFEP_Noticias_Hastag AS h INNER JOIN SFEP_Noticias AS n ON n.IdNoticia = h.IdNoticia
            WHERE n.Site = @Site AND h.Hastag IS NOT NULL
            GROUP BY LTRIM(RTRIM(CAST(h.Hastag AS nvarchar(200))))
            ORDER BY MAX(h.IdNoticia) DESC;
            """, new { Site = site }, ct).ConfigureAwait(false);

    public async Task<bool> TorneoDeFederacionAsync(int idPrueba, int federacion, CancellationToken ct) =>
        (await ListaAsync<int>("SELECT 1 FROM SFEP_Torneos AS t WHERE t.IdPrueba = @Id AND t.IdFederacion = @Federacion;",
            new { Id = idPrueba, Federacion = federacion }, ct).ConfigureAwait(false)).Count > 0;

    public async Task<string?> LinkApartadoAsync(int idApartado, string site, CancellationToken ct) =>
        (await ListaAsync<string?>("SELECT ISNULL(CAST(w.Link AS nvarchar(500)), N'') FROM SFEP_Web AS w WHERE w.IdApartado = @Id AND w.Site = @Site;",
            new { Id = idApartado, Site = site }, ct).ConfigureAwait(false)).FirstOrDefault();

    public async Task<bool> MicrositeExisteAsync(int idMicrosite, CancellationToken ct) =>
        (await ListaAsync<int>("SELECT 1 FROM SFEP_Microsites AS m WHERE m.IdMicrosite = @Id;", new { Id = idMicrosite }, ct).ConfigureAwait(false)).Count > 0;

    public async Task<bool> PublicadaConFotoAsync(int id, CancellationToken ct) =>
        (await ListaAsync<int>("""
            SELECT 1 FROM SFEP_Noticias AS n
            WHERE n.IdNoticia = @Id AND n.Site = 'FEP' AND n.Borrado = 'N' AND n.Visible = 'S' AND ISNULL(n.Foto, '') <> '';
            """, new { Id = id }, ct).ConfigureAwait(false)).Count > 0;

    // ---------- Escritura ----------

    public async Task<(EstadoEscrituraNoticia Estado, int Id)> GuardarAsync(NoticiaAGuardar n, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);

        var id = n.Id;
        var plantilla = n.Plantilla;
        var foto = n.FotoNueva;
        if (id == 0)
        {
            // IdNoticia no es autonumérico: se calcula con la tabla bloqueada hasta el final de la transacción.
            id = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT ISNULL(MAX(IdNoticia), 0) + 1 FROM SFEP_Noticias WITH (UPDLOCK, HOLDLOCK);", transaction: tx, cancellationToken: ct)).ConfigureAwait(false);
        }
        else
        {
            var actual = await conexion.QueryFirstOrDefaultAsync<Actual>(new CommandDefinition($"""
                SELECT CAST(n.Foto AS nvarchar(200)) AS Foto, {SqlTolerante.Entero("n.TipoNoticia")} AS Tipo, {SqlTolerante.Entero("n.Plantilla")} AS Plantilla
                FROM SFEP_Noticias AS n WITH (UPDLOCK) WHERE n.IdNoticia = @Id AND {Viva};
                """, new { Id = id, n.Site }, tx, cancellationToken: ct)).ConfigureAwait(false);
            if (actual is null)
            {
                return (EstadoEscrituraNoticia.NoExiste, 0);
            }
            if (foto.Length == 0)
            {
                foto = actual.Foto?.Trim() ?? "";
            }
            // Una noticia antigua con plantilla 1, 2 o 3 enseña sus fotos Foto1/Foto2: se le deja la suya.
            if (n.Tipo == 2 && actual.Tipo == 2 && actual.Plantilla is { } p)
            {
                plantilla = p;
            }
        }

        var link = n.LinkPropio is { } propio ? propio + id.ToString(System.Globalization.CultureInfo.InvariantCulture) : n.Link;
        var valores = new
        {
            Id = id, n.Fecha, Ano = n.Fecha.Year.ToString(System.Globalization.CultureInfo.InvariantCulture), n.Titulo, n.Resumen, n.Cuerpo, Foto = foto, Link = link, n.TextoLink, n.Ventana,
            Visible = n.Visible ? "S" : "N", n.Tipo, n.Etiquetas, Plantilla = plantilla, Quien = n.Usuario, n.Ahora, n.Torneo, n.Apartado,
            n.Microsite, n.Site, Myd = n.Myd ? "S" : "N", Adaptado = n.Adaptado ? "S" : "N",
        };
        var sql = n.Id == 0
            ? """
                INSERT INTO SFEP_Noticias (IdNoticia, Fecha, Ano, Titulo, DescriCorta, Noticia, Foto, Link, TextoLink, Ventana,
                    Destacada, Orden, Visible, Borrado, TipoNoticia, Etiquetas, Visitas, Plantilla, Foto1, Foto1G, Foto2, Foto2G,
                    QuienMod, FechaMod, Torneo, Apartado, Microsite, Site, MujerYPadel, Adaptado)
                VALUES (@Id, @Fecha, @Ano, @Titulo, @Resumen, @Cuerpo, @Foto, @Link, @TextoLink, @Ventana,
                    'N', 0, @Visible, 'N', @Tipo, @Etiquetas, 0, @Plantilla, '', '', '', '',
                    @Quien, @Ahora, @Torneo, @Apartado, @Microsite, @Site, @Myd, @Adaptado);
                """
            : """
                UPDATE SFEP_Noticias SET Fecha = @Fecha, Ano = @Ano, Titulo = @Titulo, DescriCorta = @Resumen, Noticia = @Cuerpo, Foto = @Foto,
                    Link = @Link, TextoLink = @TextoLink, Ventana = @Ventana, Visible = @Visible, TipoNoticia = @Tipo, Etiquetas = @Etiquetas,
                    Plantilla = @Plantilla, QuienMod = @Quien, FechaMod = @Ahora, Torneo = @Torneo, Apartado = @Apartado,
                    Microsite = @Microsite, MujerYPadel = @Myd, Adaptado = @Adaptado
                WHERE IdNoticia = @Id;
                """;
        await conexion.ExecuteAsync(new CommandDefinition(sql, valores, tx, cancellationToken: ct)).ConfigureAwait(false);

        await ColocarAsync(conexion, tx, n.Site, id, n.Orden, ct).ConfigureAwait(false);

        // El SFEP antiguo podía guardar dos hashtags y la pantalla enseña el primero: si no cambia, se dejan como estaban.
        var hashtag = await conexion.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT TOP (1) LTRIM(RTRIM(CAST(h.Hastag AS nvarchar(200)))) FROM SFEP_Noticias_Hastag AS h WHERE h.IdNoticia = @Id ORDER BY h.Hastag;",
            new { Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false) ?? "";
        if (!string.Equals(hashtag, n.Hashtag, StringComparison.OrdinalIgnoreCase))
        {
            await conexion.ExecuteAsync(new CommandDefinition("DELETE FROM SFEP_Noticias_Hastag WHERE IdNoticia = @Id;", new { Id = id }, tx, cancellationToken: ct))
                .ConfigureAwait(false);
            if (n.Hashtag.Length > 0)
            {
                await conexion.ExecuteAsync(new CommandDefinition("INSERT INTO SFEP_Noticias_Hastag (Hastag, IdNoticia, Site) VALUES (@Hashtag, @Id, @Site);",
                    new { n.Hashtag, Id = id, n.Site }, tx, cancellationToken: ct)).ConfigureAwait(false);
            }
        }

        // Documentos: la lista que llega es la buena. Los que ya no están se quitan (el archivo se queda en el disco, como
        // en el SFEP); a los que siguen se les cambia el texto; los nuevos ya se han subido.
        var existentes = (await conexion.QueryAsync<int>(new CommandDefinition(
            "SELECT CAST(a.IdArchivo AS int) FROM SFEP_Noticias_Archivos AS a WHERE a.IdNoticia = @Id;", new { Id = id }, tx, cancellationToken: ct))
            .ConfigureAwait(false)).ToHashSet();
        if (n.Docs.Any(d => d.Id > 0 && !existentes.Contains(d.Id)))
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return (EstadoEscrituraNoticia.DocumentoAjeno, 0);
        }
        var siguen = n.Docs.Where(d => d.Id > 0).Select(d => d.Id).ToHashSet();
        foreach (var quitar in existentes.Where(e => !siguen.Contains(e)))
        {
            await conexion.ExecuteAsync(new CommandDefinition("DELETE FROM SFEP_Noticias_Archivos WHERE IdArchivo = @Archivo AND IdNoticia = @Id;",
                new { Archivo = quitar, Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }
        foreach (var d in n.Docs)
        {
            await conexion.ExecuteAsync(new CommandDefinition(d.Id > 0
                    ? "UPDATE SFEP_Noticias_Archivos SET Link = @Texto WHERE IdArchivo = @Archivo AND IdNoticia = @Id;"
                    : "INSERT INTO SFEP_Noticias_Archivos (IdNoticia, Icono, Archivo, Link, Site) VALUES (@Id, @Icono, @Nombre, @Texto, @Site);",
                new { d.Texto, Archivo = d.Id, Id = id, d.Icono, Nombre = d.Archivo, n.Site }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return (EstadoEscrituraNoticia.Correcto, id);
    }

    public async Task<EstadoEscrituraNoticia> CambiarVisibleAsync(int id, string site, bool visible, int usuario, DateTime ahora, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var actual = await conexion.QueryFirstOrDefaultAsync<Actual>(new CommandDefinition($"""
            SELECT CAST(n.Titulo AS nvarchar(500)) AS Titulo, CAST(n.Foto AS nvarchar(200)) AS Foto FROM SFEP_Noticias AS n WITH (UPDLOCK)
            WHERE n.IdNoticia = @Id AND {Viva};
            """, new { Id = id, Site = site }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (actual is null)
        {
            return EstadoEscrituraNoticia.NoExiste;
        }
        if (visible && (string.IsNullOrWhiteSpace(actual.Titulo) || string.IsNullOrWhiteSpace(actual.Foto)))
        {
            return EstadoEscrituraNoticia.Incompleta;
        }
        await conexion.ExecuteAsync(new CommandDefinition("UPDATE SFEP_Noticias SET Visible = @Visible, QuienMod = @Quien, FechaMod = @Ahora WHERE IdNoticia = @Id;",
            new { Visible = visible ? "S" : "N", Quien = usuario, Ahora = ahora, Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (!visible)
        {
            await ColocarAsync(conexion, tx, site, id, 0, ct).ConfigureAwait(false);
        }
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return EstadoEscrituraNoticia.Correcto;
    }

    public async Task<EstadoEscrituraNoticia> EliminarAsync(int id, string site, int usuario, DateTime ahora, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var filas = await conexion.ExecuteAsync(new CommandDefinition($"""
            UPDATE n SET Borrado = 'S', Visible = 'N', Destacada = 'N', Orden = 0, QuienMod = @Quien, FechaMod = @Ahora
            FROM SFEP_Noticias AS n WHERE n.IdNoticia = @Id AND {Viva};
            """, new { Quien = usuario, Ahora = ahora, Id = id, Site = site }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (filas == 0)
        {
            return EstadoEscrituraNoticia.NoExiste;
        }
        await ColocarAsync(conexion, tx, site, id, 0, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return EstadoEscrituraNoticia.Correcto;
    }

    public async Task<EstadoEscrituraNoticia> OrdenarAsync(string site, IReadOnlyList<int> ids, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var actuales = (await conexion.QueryAsync<int>(new CommandDefinition($"""
            SELECT CAST(n.IdNoticia AS int) FROM SFEP_Noticias AS n WITH (UPDLOCK) WHERE {Viva} AND n.Destacada = 'S';
            """, new { Site = site }, tx, cancellationToken: ct)).ConfigureAwait(false)).ToHashSet();
        if (!actuales.SetEquals(ids) || actuales.Count != ids.Count)
        {
            return EstadoEscrituraNoticia.Conflicto;
        }
        await NumerarAsync(conexion, tx, ids, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return EstadoEscrituraNoticia.Correcto;
    }

    /// <summary>
    /// Pone la noticia en la posición <paramref name="pos"/> de las destacadas de su web (0 = la quita) y numera todas 1, 2,
    /// 3… Sustituye a los cálculos con <c>SFEP_AuxNoticias</c> del SFEP, que mezclaban las webs.
    /// </summary>
    private static async Task ColocarAsync(DbConnection conexion, DbTransaction tx, string site, int id, int pos, CancellationToken ct)
    {
        var otras = (await conexion.QueryAsync<int>(new CommandDefinition($"""
            SELECT CAST(n.IdNoticia AS int) FROM SFEP_Noticias AS n WITH (UPDLOCK)
            WHERE {Viva} AND n.Destacada = 'S' AND n.IdNoticia <> @Id
            ORDER BY {SqlTolerante.Entero("n.Orden")}, n.Fecha DESC;
            """, new { Site = site, Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false)).ToList();
        if (pos <= 0)
        {
            await conexion.ExecuteAsync(new CommandDefinition("UPDATE SFEP_Noticias SET Destacada = 'N', Orden = 0 WHERE IdNoticia = @Id;",
                new { Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }
        await NumerarAsync(conexion, tx, NoticiasGestion.Colocar(otras, id, pos), ct).ConfigureAwait(false);
    }

    private static async Task NumerarAsync(DbConnection conexion, DbTransaction tx, IReadOnlyList<int> ids, CancellationToken ct)
    {
        for (var i = 0; i < ids.Count; i++)
        {
            await conexion.ExecuteAsync(new CommandDefinition("""
                UPDATE SFEP_Noticias SET Destacada = 'S', Orden = @Orden
                WHERE IdNoticia = @Id AND (Orden <> @Orden OR Orden IS NULL OR ISNULL(Destacada, '') <> 'S');
                """, new { Orden = i + 1, Id = ids[i] }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private async Task<IReadOnlyList<T>> ListaAsync<T>(string sql, object? parametros, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<T>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false)];
    }
}
