using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Inscripciones de parejas para eliminarlas. Origen: Camp_Parejas_ModInscripcion.asp y Camp_Parejas_ModInscripcionOK.asp.
/// Lectura tolerante (sin TRY_CONVERT: la BD está en compatibilidad 100) y todo con parámetros.
/// </summary>
internal sealed class InscripcionesParejasRepository(IDbConnectionFactory conexiones) : IInscripcionesParejasRepository
{
    /// <summary>Lo que escribía el ASP en <c>ModQuien</c> al eliminar desde la web.</summary>
    private const int ModQuienWeb = 48;

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    private static string Nombre(int n) =>
        $"LTRIM(RTRIM(COALESCE(CAST(i.Jug{n}_Nombre AS nvarchar(200)), N'') + N' ' + COALESCE(CAST(i.Jug{n}_Apellido1 AS nvarchar(200)), N'') + N' ' + COALESCE(CAST(i.Jug{n}_Apellido2 AS nvarchar(200)), N'')))";

    public async Task<InscripcionParejaFila?> ParejaAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SELECT i.IdInsc AS Id, t.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                   {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   LTRIM(RTRIM(CAST(i.Aleatorio AS nvarchar(100)))) AS Codigo, {Nombre(1)} AS Jugador1, {Nombre(2)} AS Jugador2
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            WHERE i.IdInsc = @Id AND i.Borrado = 'N' AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QuerySingleOrDefaultAsync<Fila>(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.Id, f.IdTorneo, f.Torneo, f.FechaInicio, f.FinInscripcion, f.Codigo, [f.Jugador1 ?? "", f.Jugador2 ?? ""]);
    }

    public async Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
    {
        // Como Camp_Parejas_ModInscripcionOK.asp: Borrado 'S', ModFecha y ModQuien 48. ModFecha se escribe según su tipo en la
        // BD: si es texto, como el ASP (dd/mm/aaaa hh:mm:ss); si es fecha, como fecha.
        const string sql = """
            DECLARE @Tipo sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                     WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones') AND c.name = N'ModFecha');
            IF @Tipo IN (N'char', N'nchar', N'varchar', N'nvarchar')
                UPDATE SFEP_Inscripciones SET Borrado = 'S', ModFecha = @FechaTexto, ModQuien = @Quien WHERE IdInsc = @Id AND Borrado = 'N';
            ELSE
                UPDATE SFEP_Inscripciones SET Borrado = 'S', ModFecha = @Fecha, ModQuien = @Quien WHERE IdInsc = @Id AND Borrado = 'N';
            """;
        var parametros = new
        {
            Id = id,
            Quien = ModQuienWeb,
            Fecha = ahora,
            FechaTexto = new DbString { Value = ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    private sealed class Fila
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Codigo { get; set; }
        public string? Jugador1 { get; set; }
        public string? Jugador2 { get; set; }
    }
}
