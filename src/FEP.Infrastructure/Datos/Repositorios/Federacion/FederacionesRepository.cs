using Dapper;
using FEP.Application.Federacion;

namespace FEP.Infrastructure.Datos.Repositorios.Federacion;

/// <summary>
/// Origen: <c>federaciones.asp</c> de la API antigua. Solo columnas no sensibles: esta tabla guarda también claves de
/// integradores y de pasarelas, que esta consulta no lee nunca.
/// </summary>
internal sealed class FederacionesRepository(IDbConnectionFactory conexiones) : IFederacionesRepository
{
    public async Task<IReadOnlyList<FederacionFila>> ObtenerFederacionesAsync(CancellationToken ct)
    {
        const string sql = """
            SELECT f.IdFederacion AS Id, f.Federacion AS Nombre, f.Abreviatura, f.Comunidad AS IdComunidad, f.Web
            FROM SFEP_Federaciones AS f
            WHERE f.IdFederacion < 100
            ORDER BY f.IdFederacion;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<FederacionFila>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false)];
    }
}
