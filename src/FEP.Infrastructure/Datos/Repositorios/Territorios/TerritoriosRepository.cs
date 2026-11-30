using Dapper;
using FEP.Application.Territorios;

namespace FEP.Infrastructure.Datos.Repositorios.Territorios;

/// <summary>
/// Origen: <c>paises.asp</c>, <c>comunidades.asp</c> y <c>provincias.asp</c> de la API antigua. Mismos filtros; orden
/// siempre definido (el ASP no ordenaba países ni comunidades) y parámetros en lugar de SQL concatenado.
/// </summary>
internal sealed class TerritoriosRepository(IDbConnectionFactory conexiones) : ITerritoriosRepository
{
    public async Task<IReadOnlyList<Pais>> ObtenerPaisesAsync(CancellationToken ct)
    {
        const string sql = "SELECT p.IdPais AS Id, p.Pais AS Nombre FROM SFEP_Paises AS p ORDER BY p.IdPais;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<Pais>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<Comunidad>> ObtenerComunidadesAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT c.IdComunidad AS Id, c.Comunidad AS Nombre
            FROM SFEP_Comunidades AS c
            WHERE c.IdComunidad < 20
            ORDER BY c.IdComunidad;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<Comunidad>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<Provincia>> ObtenerProvinciasAsync(int? idComunidad, CancellationToken ct)
    {
        const string sql = """
            SELECT p.IdProvincia AS Id, p.Provincia AS Nombre, p.IdComunidad
            FROM SFEP_Provincias AS p
            WHERE p.IdProvincia > 0
              AND (@IdComunidad IS NULL OR p.IdComunidad = @IdComunidad)
            ORDER BY p.IdProvincia, p.Provincia;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<Provincia>(new CommandDefinition(sql, new { IdComunidad = idComunidad }, cancellationToken: ct)).ConfigureAwait(false)];
    }
}
