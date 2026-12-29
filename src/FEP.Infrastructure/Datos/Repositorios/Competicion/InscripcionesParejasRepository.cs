using System.Globalization;
using Dapper;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Inscripciones de parejas para eliminarlas o, en menores, cambiar sus coach. Origen: Camp_Parejas_ModInscripcion.asp,
/// Camp_Parejas_ModInscripcionOK.asp y Torneo_CambiarInscripcion.asp de la web del circuito.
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

    private static string Tecnico(string licencia) =>
        $"(SELECT TOP (1) LTRIM(RTRIM(COALESCE(f.Nombre, '') + ' ' + COALESCE(f.Apellido1, '') + ' ' + COALESCE(f.Apellido2, ''))) FROM SFEP_Fichas AS f WHERE f.LicenciaTecnico = {licencia})";

    /// <summary>
    /// Sin código: silla e inclusivo (no se cobran en la web) o categoría de 0 € sin un pago anotado. La cuota sin escribir no es 0 €.
    /// </summary>
    private const string SinCodigo = """
        CASE WHEN LTRIM(RTRIM(CAST(t.Circuito AS nvarchar(50)))) IN (N'SILLA', N'INCLUSIVO') THEN 1
             WHEN LTRIM(RTRIM(CAST(i.PagoTPV AS nvarchar(20)))) IN (N'0000', N'000', N'0') THEN 0
             WHEN (SELECT TOP (1) CASE WHEN REPLACE(LTRIM(RTRIM(CAST(d.Cuota AS nvarchar(60)))), ',', '.') LIKE '0%'
                                        AND REPLACE(LTRIM(RTRIM(CAST(d.Cuota AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0.]%' THEN 1 ELSE 0 END
                   FROM SFEP_Torneos_Desglose AS d
                   WHERE d.IdPrueba = i.IdPrueba AND d.Genero = i.Genero AND (d.Borrado IS NULL OR d.Borrado <> 'S')
                   ORDER BY CASE WHEN d.Tipo = i.Categoria THEN 0 ELSE 1 END) = 1 THEN 1
             ELSE 0 END
        """;

    public async Task<InscripcionParejaFila?> ParejaAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SELECT i.IdInsc AS Id, t.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                   {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   LTRIM(RTRIM(CAST(i.Aleatorio AS nvarchar(100)))) AS Codigo, {Nombre(1)} AS Jugador1, {Nombre(2)} AS Jugador2,
                   CAST(t.ModalidadTorneo AS nvarchar(50)) AS Modalidad, i.Coach, i.Coach2,
                   CASE WHEN i.Coach > 0 THEN {Tecnico("i.Coach")} END AS CoachNombre, CASE WHEN i.Coach2 > 0 THEN {Tecnico("i.Coach2")} END AS Coach2Nombre,
                   CAST({SinCodigo} AS bit) AS SinCodigo,
                   LTRIM(RTRIM(CAST(i.Jug1_Email AS nvarchar(200)))) AS Email1, LTRIM(RTRIM(CAST(i.Jug2_Email AS nvarchar(200)))) AS Email2,
                   LTRIM(RTRIM(CAST(i.Genero AS nvarchar(10)))) AS Genero, LTRIM(RTRIM(CAST(i.Categoria AS nvarchar(50)))) AS Categoria,
                   LTRIM(RTRIM(CAST(i.IdTPV AS nvarchar(20)))) AS Pedido,
                   CAST(CASE WHEN LTRIM(RTRIM(CAST(i.PagoTPV AS nvarchar(20)))) IN (N'0000', N'000', N'0') THEN 1 ELSE 0 END AS bit) AS Pagada,
                   (SELECT TOP (1) {Decimal("d.Cuota")} FROM SFEP_Torneos_Desglose AS d
                    WHERE d.IdPrueba = i.IdPrueba AND d.Genero = i.Genero AND (d.Borrado IS NULL OR d.Borrado <> 'S')
                    ORDER BY CASE WHEN d.Tipo = i.Categoria THEN 0 ELSE 1 END) AS Cuota
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            WHERE i.IdInsc = @Id AND i.Borrado = 'N' AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QuerySingleOrDefaultAsync<Fila>(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        if (f is null)
        {
            return null;
        }

        var coach = new[] { (Licencia: f.Coach ?? 0, Nombre: f.CoachNombre), (Licencia: f.Coach2 ?? 0, Nombre: f.Coach2Nombre) }
            .Where(c => c.Licencia > 0)
            .Select(c => new CoachParejaDto(c.Licencia, string.IsNullOrWhiteSpace(c.Nombre) ? null : string.Join(' ', c.Nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries))))
            .ToList();
        return new(f.Id, f.IdTorneo, f.Torneo, f.FechaInicio, f.FinInscripcion, f.Codigo, [f.Jugador1 ?? "", f.Jugador2 ?? ""], f.Modalidad, coach, f.SinCodigo,
            [.. new[] { f.Email1, f.Email2 }.OfType<string>().Where(e => e.Length > 0)], f.Genero, f.Categoria, f.Cuota, f.Pagada, f.Pedido);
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

    public Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct) =>
        new AltaInscripcionesRepository(conexiones).TecnicoAsync(licencia, anio, ct);

    public async Task<bool> CambiarCoachAsync(int id, int coach, int coach2, DateTime ahora, CancellationToken ct)
    {
        // Como Torneo_CambiarInscripcion.asp: cambia los dos coach y apunta en la lista del torneo a quien falte (48, el usuario de
        // la web). Tampoco quita de la lista al que deja la pareja: puede llevar a otra. ModFecha, según su tipo, como al eliminar.
        var sql = $"""
            DECLARE @Tipo sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                     WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones') AND c.name = N'ModFecha');
            IF @Tipo IN (N'char', N'nchar', N'varchar', N'nvarchar')
                UPDATE SFEP_Inscripciones SET Coach = @Coach, Coach2 = @Coach2, ModFecha = @FechaTexto WHERE IdInsc = @Id AND Borrado = 'N';
            ELSE
                UPDATE SFEP_Inscripciones SET Coach = @Coach, Coach2 = @Coach2, ModFecha = @Fecha WHERE IdInsc = @Id AND Borrado = 'N';
            """;
        var apuntar = $"""
            INSERT INTO SFEP_Torneos_Coach (IdPrueba, Coach, Tecnico, Fechains, Borrado, FechaMod, QuienMod)
            SELECT i.IdPrueba, @Licencia, COALESCE({Tecnico("@Licencia")}, ''), @Fecha, 'N', @Fecha, {ModQuienWeb.ToString(CultureInfo.InvariantCulture)}
            FROM SFEP_Inscripciones AS i
            WHERE i.IdInsc = @Id
              AND NOT EXISTS (SELECT 1 FROM SFEP_Torneos_Coach AS c WHERE c.IdPrueba = i.IdPrueba AND c.Coach = @Licencia AND c.Borrado = 'N');
            """;
        var parametros = new
        {
            Id = id,
            Coach = coach,
            Coach2 = coach2,
            Fecha = ahora,
            FechaTexto = new DbString { Value = ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        if (await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false) < 1)
        {
            return false;
        }

        foreach (var licencia in new[] { coach, coach2 }.Where(c => c > 0))
        {
            await conexion.ExecuteAsync(new CommandDefinition(apuntar, new { Id = id, Licencia = licencia, Fecha = ahora }, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        }
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return true;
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
        public string? Modalidad { get; set; }
        public int? Coach { get; set; }
        public int? Coach2 { get; set; }
        public string? CoachNombre { get; set; }
        public string? Coach2Nombre { get; set; }
        public string? Email1 { get; set; }
        public string? Email2 { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Pedido { get; set; }
        public bool Pagada { get; set; }
        public decimal? Cuota { get; set; }
        public bool SinCodigo { get; set; }
    }
}
