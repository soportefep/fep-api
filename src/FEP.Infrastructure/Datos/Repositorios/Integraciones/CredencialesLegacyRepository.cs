using Dapper;
using FEP.Application.Integraciones;

namespace FEP.Infrastructure.Datos.Repositorios.Integraciones;

/// <summary>
/// Comprueba <c>Org_id</c> + <c>Secret_Key</c> contra <c>SFEP_Federaciones</c>, como hacían todas las operaciones de la
/// API antigua, pero con parámetros (el ASP concatenaba el SQL). Solo devuelve el identificador de la federación: la
/// clave nunca sale de la BD.
/// </summary>
internal sealed class CredencialesLegacyRepository(IDbConnectionFactory conexiones) : ICredencialesLegacy
{
    public async Task<int?> ValidarAsync(string? orgId, string? secretKey, CancellationToken ct)
    {
        var org = orgId?.Trim();
        var clave = secretKey?.Trim();
        if (string.IsNullOrEmpty(org) || string.IsNullOrEmpty(clave))
        {
            return null;
        }

        const string sql = """
            SELECT TOP (1) f.IdFederacion
            FROM SFEP_Federaciones AS f
            WHERE f.Org_id = @Org AND f.Secret_Key = @Clave;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(sql, new { Org = org, Clave = clave }, cancellationToken: ct))
            .ConfigureAwait(false);
    }
}
