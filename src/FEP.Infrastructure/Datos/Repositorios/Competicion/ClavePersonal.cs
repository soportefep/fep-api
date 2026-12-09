using System.Data.Common;
using Dapper;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Comprobación de la clave personal de una licencia (<c>SFEP_Fichas.ClaveMod</c>, la de «Solicita tu clave»), común a
/// «Busco pareja» y a los certificados. Solo dice sí o no: la clave nunca sale de la BD. Distingue mayúsculas, sin los
/// espacios de los lados, y una ficha sin clave nunca vale.
/// </summary>
internal static class ClavePersonal
{
    private const string Sql = """
        SELECT CASE WHEN EXISTS (
            SELECT 1 FROM SFEP_Fichas AS f
            WHERE f.LicenciaJugador = @Licencia AND f.ClaveMod IS NOT NULL
              AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) <> N''
              AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) COLLATE Latin1_General_BIN = @Clave COLLATE Latin1_General_BIN
        ) THEN 1 ELSE 0 END;
        """;

    public static async Task<bool> CorrectaAsync(DbConnection conexion, int licencia, string clave, CancellationToken ct)
    {
        var parametros = new { Licencia = licencia, Clave = new DbString { Value = clave, IsAnsi = false, Length = 100 } };
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(Sql, parametros, cancellationToken: ct)).ConfigureAwait(false) == 1;
    }
}
