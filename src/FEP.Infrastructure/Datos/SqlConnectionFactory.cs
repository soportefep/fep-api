using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace FEP.Infrastructure.Datos;

/// <summary>
/// Conexiones a SQL Server con la cadena <c>ConnectionStrings:FEP</c>. La cadena NUNCA se escribe en
/// appsettings ni en el repositorio: user-secrets en desarrollo, variable de entorno <c>ConnectionStrings__FEP</c>
/// o Key Vault en servidor.
/// </summary>
internal sealed class SqlConnectionFactory(IConfiguration configuracion) : IDbConnectionFactory
{
    private readonly string? _cadena = configuracion.GetConnectionString("FEP");

    public bool Configurada => !string.IsNullOrWhiteSpace(_cadena);

    public async Task<DbConnection> AbrirAsync(CancellationToken ct = default)
    {
        if (!Configurada)
        {
            throw new InvalidOperationException(
                "Falta la cadena de conexión 'ConnectionStrings:FEP' (user-secrets o variable de entorno).");
        }

        var conexion = new SqlConnection(_cadena);
        try
        {
            await conexion.OpenAsync(ct).ConfigureAwait(false);
            // Las fechas en texto de la BD van como dd/mm/aaaa (estilo 103): ISDATE las valida igual que CONVERT las lee,
            // sea cual sea el idioma del inicio de sesión. La BD real está en compatibilidad 100 (SQL 2008), sin las
            // funciones TRY_*: ver docs/api-antigua/competicion-cuadros.md.
            await using (var formato = conexion.CreateCommand())
            {
                formato.CommandText = "SET DATEFORMAT dmy;";
                await formato.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
            }
            return conexion;
        }
        catch
        {
            await conexion.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
