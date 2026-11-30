using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Calendario.asp de la web antigua (docs/web-antigua/competicion.md, lote 1). Mismos filtros que la web
/// (<c>Visible='S'</c> y fecha de inicio; la web la dejaba fuera al agrupar por mes) con parámetros en vez de SQL
/// concatenado, y desempate por id.
/// </summary>
internal sealed class CalendarioRepository(IDbConnectionFactory conexiones) : ICalendarioRepository
{
    public async Task<IReadOnlyList<int>> AniosAsync(int federacion, CancellationToken ct)
    {
        const string sql = """
            SELECT DISTINCT CAST(ca.[Año] AS int)
            FROM SFEP_Calendario AS ca
            WHERE ca.Federacion = @Federacion AND ca.Visible = 'S'
            ORDER BY 1 DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<int>(new CommandDefinition(sql, new { Federacion = federacion }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<PruebaCalendarioFila>> PruebasAsync(int federacion, int anio, int? categoria, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(ca.IdCalendario AS int) AS Id, ca.FechaIni, ca.FechaFin, ca.Campeonato, CAST(ca.Categoria AS int) AS IdCategoria,
                   COALESCE(NULLIF(LTRIM(RTRIM(cc.TextoCategoria)), ''), cc.Categoria) AS Categoria, ca.Sede,
                   CAST(ca.IdPrueba AS int) AS IdPrueba, ca.Link
            FROM SFEP_Calendario AS ca
            INNER JOIN SFEP_Calendario_Categorias AS cc ON ca.Categoria = cc.Idcategoria
            WHERE ca.[Año] = @Anio AND ca.Federacion = @Federacion AND ca.Visible = 'S' AND ca.FechaIni IS NOT NULL
              AND (@Categoria IS NULL OR ca.Categoria = @Categoria)
            ORDER BY ca.FechaIni, ca.IdCalendario;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<PruebaCalendarioFila>(new CommandDefinition(
            sql, new { Federacion = federacion, Anio = anio, Categoria = categoria }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<ArchivoCalendarioFila?> ArchivoAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) a.Archivo, a.Fecha, a.ArchivosLicitacion, a.CalendarioLicitacion, CAST(a.HabitaSolicitud AS nvarchar(10)) AS HabitaSolicitud
            FROM SFEP_Calendario_Archivo AS a;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<ArchivoCalendarioFila>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CategoriaCalendarioFila>> CategoriasAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(cc.Idcategoria AS int) AS Id, cc.Categoria, cc.TextoCategoria
            FROM SFEP_Calendario_Categorias AS cc
            ORDER BY cc.Idcategoria;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<CategoriaCalendarioFila>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }
}
