using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace FEP.Infrastructure.Tests.Soporte;

/// <summary>
/// SQL Server temporal en Docker con el esquema de pruebas y los datos inventados. Se crea una vez para todos los
/// tests de la colección <see cref="ColeccionBaseDatos"/> y se destruye al terminar. Nunca toca la BD real.
/// </summary>
public sealed partial class BaseDatosPruebas : IAsyncLifetime
{
    /// <summary>Imagen oficial de SQL Server 2022 para Linux.</summary>
    private const string Imagen = "mcr.microsoft.com/mssql/server:2022-latest";

    /// <summary>Nombre de la BD de pruebas. SUPUESTO: la real usa la intercalación Modern_Spanish_CI_AS.</summary>
    public const string NombreBd = "FEP_Pruebas";

    private MsSqlContainer? _contenedor;

    /// <summary>Cadena de conexión a la BD de pruebas (solo válida mientras dura la colección de tests).</summary>
    public string CadenaConexion { get; private set; } = "";

    public async Task InitializeAsync()
    {
        if (!Docker.Disponible)
        {
            return;
        }

        _contenedor = new MsSqlBuilder(Imagen).Build();
        await _contenedor.StartAsync();

        var servidor = new SqlConnectionStringBuilder(_contenedor.GetConnectionString()) { InitialCatalog = "master" };
        await EjecutarAsync(servidor.ConnectionString, $"CREATE DATABASE {NombreBd} COLLATE Modern_Spanish_CI_AS;");

        CadenaConexion = new SqlConnectionStringBuilder(servidor.ConnectionString) { InitialCatalog = NombreBd }.ConnectionString;

        foreach (var carpeta in new[] { "esquema", "datos-prueba" })
        {
            var scripts = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "db", carpeta), "*.sql").Order(StringComparer.Ordinal);
            foreach (var script in scripts)
            {
                foreach (var lote in SeparadorGo().Split(await File.ReadAllTextAsync(script)).Where(l => !string.IsNullOrWhiteSpace(l)))
                {
                    await EjecutarAsync(CadenaConexion, lote);
                }
            }
        }
    }

    public async Task DisposeAsync()
    {
        if (_contenedor is not null)
        {
            await _contenedor.DisposeAsync();
        }
    }

    /// <summary>Ejecuta un lote SQL sin resultados.</summary>
    public static async Task EjecutarAsync(string cadena, string sql)
    {
        await using var conexion = new SqlConnection(cadena);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(sql, conexion);
        await comando.ExecuteNonQueryAsync();
    }

    /// <summary>Ejecuta una consulta y devuelve el primer valor.</summary>
    public async Task<object?> EscalarAsync(string sql, params SqlParameter[] parametros)
    {
        await using var conexion = new SqlConnection(CadenaConexion);
        await conexion.OpenAsync();
        await using var comando = new SqlCommand(sql, conexion);
        comando.Parameters.AddRange(parametros);
        var valor = await comando.ExecuteScalarAsync();
        return valor is DBNull ? null : valor;
    }

    /// <summary>Línea con solo «GO» (separador de lotes de SQL Server Management Studio).</summary>
    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex SeparadorGo();
}

/// <summary>Los tests de BD comparten un único SQL Server temporal (arrancarlo tarda unos segundos).</summary>
[CollectionDefinition(Nombre)]
public sealed class ColeccionBaseDatos : ICollectionFixture<BaseDatosPruebas>
{
    public const string Nombre = "BaseDatos";
}
