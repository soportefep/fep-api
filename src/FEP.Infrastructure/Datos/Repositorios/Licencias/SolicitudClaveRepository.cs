using Dapper;
using FEP.Application.Licencias;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// «Solicita tu clave» (Licencias_SolicitaClave.asp y cargaremail.asp): la ficha por su licencia de jugador, silla,
/// técnico o árbitro, y su clave personal (<c>ClaveMod</c>). Todo con parámetros; la columna de la licencia sale de una
/// lista cerrada, nunca de lo que llega.
/// </summary>
internal sealed class SolicitudClaveRepository(IDbConnectionFactory conexiones) : ISolicitudClaveRepository
{
    public async Task<FichaClaveFila?> FichaAsync(char tipo, int licencia, CancellationToken ct)
    {
        var columna = tipo switch
        {
            'J' => "LicenciaJugador",
            'S' => "LicenciaSilla",
            'T' => "LicenciaTecnico",
            'A' => "LicenciaArbitro",
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de licencia J, S, T o A."),
        };
        // FechaNac puede ser texto (dd/mm/aaaa) o fecha: si es fecha, se pasa a texto dd/mm/aaaa (estilo 103).
        var sql = $"""
            SELECT TOP (1) f.IdFicha, CAST(f.Nombre AS nvarchar(200)) AS Nombre, CAST(f.DNI AS nvarchar(40)) AS Dni,
                   CASE WHEN CAST(SQL_VARIANT_PROPERTY(CAST(f.FechaNac AS sql_variant), 'BaseType') AS nvarchar(30)) IN (N'datetime', N'smalldatetime', N'date', N'datetime2')
                        THEN CONVERT(nvarchar(10), f.FechaNac, 103) ELSE CAST(f.FechaNac AS nvarchar(30)) END AS FechaNac,
                   CAST(f.Email AS nvarchar(300)) AS Email
            FROM SFEP_Fichas AS f
            WHERE f.{columna} = @Licencia
            ORDER BY f.IdFicha DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<FichaClaveFila>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<string> ClaveAsync(int idFicha, string nueva, CancellationToken ct)
    {
        const string sql = """
            UPDATE SFEP_Fichas SET ClaveMod = @Nueva, Foto = 'N'
            WHERE IdFicha = @Id AND (ClaveMod IS NULL OR LTRIM(RTRIM(CAST(ClaveMod AS nvarchar(100)))) = N'');
            SELECT LTRIM(RTRIM(CAST(ClaveMod AS nvarchar(100)))) FROM SFEP_Fichas WHERE IdFicha = @Id;
            """;
        var parametros = new { Id = idFicha, Nueva = new DbString { Value = nueva, IsAnsi = true, Length = 50 } };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<string>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false) ?? nueva;
    }
}
