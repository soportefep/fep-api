using Dapper;
using FEP.Application.Contenidos;

namespace FEP.Infrastructure.Datos.Repositorios.Contenidos;

/// <summary>
/// Origen: Documentos_*.asp (documentos por categoría) y Documentos_Circulares.asp (ver docs/web-antigua/contenidos.md,
/// 3.2 y 3.3). Mismos filtros y orden, con desempate; siempre <c>site = 'FEP'</c>; filtros y paginación de circulares
/// en el servidor (la web lo hacía en el navegador).
/// </summary>
internal sealed class DocumentosWebRepository(IDbConnectionFactory conexiones) : IDocumentosWebRepository
{
    public async Task<IReadOnlyList<DocumentoCategoriaFila>> DocumentosAsync(string pagina, bool porRevision, CancellationToken ct)
    {
        var orden = porRevision ? "d.Revision DESC, d.TextoArchivo, d.Archivo" : "d.TextoArchivo, d.Archivo";
        var sql = $"""
            SELECT d.TextoArchivo AS Texto, d.Archivo, d.Icono, CAST(d.Revision AS nvarchar(100)) AS Revision
            FROM SFEP_Web_Apartados_Archivos AS d
            WHERE d.Pagina = @Pagina AND d.Site = 'FEP'
            ORDER BY {orden};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaDocumento>(new CommandDefinition(sql, new { Pagina = pagina }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new DocumentoCategoriaFila(f.Texto, f.Archivo, f.Icono, f.Revision))];
    }

    public async Task<(int Total, IReadOnlyList<CircularFila> Pagina)> CircularesAsync(FiltroCirculares filtro, CancellationToken ct)
    {
        // El texto busca en la referencia y en el asunto; «%», «_» y «[» del usuario se buscan tal cual.
        const string donde = """
            WHERE c.Borrado = 'N' AND c.Visible = 'S'
              AND (@Anio IS NULL OR YEAR(c.Fecha) = @Anio)
              AND (@Mes IS NULL OR MONTH(c.Fecha) = @Mes)
              AND (@Texto IS NULL OR c.Nombre LIKE '%' + @Texto + '%' ESCAPE '\' OR c.Contenido LIKE '%' + @Texto + '%' ESCAPE '\')
            """;
        const string sql = $"""
            SELECT COUNT(*) FROM SFEP_Circulares AS c
            {donde};

            SELECT CAST(c.IDCircular AS int) AS IdCircular, c.Nombre, c.Contenido, CAST(c.Fecha AS datetime) AS Fecha, c.Linka
            FROM SFEP_Circulares AS c
            {donde}
            ORDER BY c.Fecha DESC, c.Nombre DESC, c.IDCircular DESC
            OFFSET @Saltar ROWS FETCH NEXT @Tomar ROWS ONLY;
            """;
        var texto = filtro.Texto?.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal).Replace("[", "\\[", StringComparison.Ordinal);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            filtro.Anio,
            filtro.Mes,
            Texto = texto,
            Saltar = (filtro.Pagina - 1) * filtro.Limite,
            Tomar = filtro.Limite,
        }, cancellationToken: ct)).ConfigureAwait(false);
        var total = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var filas = await lector.ReadAsync<FilaCircular>().ConfigureAwait(false);
        return (total, [.. filas.Select(f => new CircularFila(f.IdCircular, f.Nombre, f.Contenido, f.Fecha, f.Linka))]);
    }

    public async Task<IReadOnlyList<int>> AniosCircularesAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT DISTINCT YEAR(c.Fecha) AS Anio FROM SFEP_Circulares AS c
            WHERE c.Borrado = 'N' AND c.Visible = 'S' AND c.Fecha IS NOT NULL
            ORDER BY Anio DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<int>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }

    private sealed class FilaDocumento
    {
        public string? Texto { get; set; }
        public string? Archivo { get; set; }
        public string? Icono { get; set; }
        public string? Revision { get; set; }
    }

    private sealed class FilaCircular
    {
        public int IdCircular { get; set; }
        public string? Nombre { get; set; }
        public string? Contenido { get; set; }
        public DateTime? Fecha { get; set; }
        public string? Linka { get; set; }
    }
}
