using System.Data.Common;
using Dapper;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Comprobación de la clave personal de una licencia (<c>SFEP_Fichas.ClaveMod</c>, la de «Solicita tu clave»), común a
/// «Busco pareja», los certificados y la firma de las autorizaciones. Solo dice sí o no: la clave nunca sale de la BD.
/// Distingue mayúsculas, sin los espacios de los lados, y una ficha sin clave nunca vale. En los torneos de silla la
/// licencia es la de silla (<c>LicenciaSilla</c>), como en Camp_Equipos_Firmar_Acceso.asp y Camp_Parejas_AccesoClausulas.asp.
/// </summary>
internal static class ClavePersonal
{
    private const string Sql = """
        SELECT CASE WHEN EXISTS (
            SELECT 1 FROM SFEP_Fichas AS f
            WHERE ((@Silla = 0 AND f.LicenciaJugador = @Licencia) OR (@Silla = 1 AND f.LicenciaSilla = @Licencia))
              AND f.ClaveMod IS NOT NULL
              AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) <> N''
              AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) COLLATE Latin1_General_BIN = @Clave COLLATE Latin1_General_BIN
        ) THEN 1 ELSE 0 END;
        """;

    public static async Task<bool> CorrectaAsync(DbConnection conexion, int licencia, string clave, CancellationToken ct, bool silla = false)
    {
        var parametros = new { Licencia = licencia, Silla = silla ? 1 : 0, Clave = new DbString { Value = clave, IsAnsi = false, Length = 100 } };
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(Sql, parametros, cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    /// <summary>
    /// Lo mismo con la licencia de técnico (<c>LicenciaTecnico</c>, si <paramref name="tecnico"/>) o de juez-árbitro
    /// (<c>LicenciaArbitro</c>) de la ficha, cuya clave es la misma <c>ClaveMod</c>; como Camp_Equipos_Firmar_Coach_Acceso.asp
    /// y Camp_Equipos_Firmar_Arbitros_Acceso.asp.
    /// </summary>
    public static async Task<bool> CorrectaOtraAsync(DbConnection conexion, bool tecnico, int licencia, string clave, CancellationToken ct)
    {
        var sql = Sql.Replace("((@Silla = 0 AND f.LicenciaJugador = @Licencia) OR (@Silla = 1 AND f.LicenciaSilla = @Licencia))",
            tecnico ? "f.LicenciaTecnico = @Licencia" : "f.LicenciaArbitro = @Licencia", StringComparison.Ordinal);
        var parametros = new { Licencia = licencia, Clave = new DbString { Value = clave, IsAnsi = false, Length = 100 } };
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false) == 1;
    }
}
