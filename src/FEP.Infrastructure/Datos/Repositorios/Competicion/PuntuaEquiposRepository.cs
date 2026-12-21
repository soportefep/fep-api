using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Quién puntúa en un equipo (<see cref="PuntuaEquipo"/>): <c>SFEP_Inscripciones_Equipos_Jugadores.Puntua</c> y
/// <c>PuntuaVariable</c>, y el plazo <c>SFEP_Torneos.FechaFijarPuntua</c>. Lectura tolerante (sin TRY_CONVERT: la BD está en
/// compatibilidad 100) y con parámetros.
/// </summary>
internal sealed class PuntuaEquiposRepository(IDbConnectionFactory conexiones) : IPuntuaEquiposRepository
{
    private static string Texto(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    public async Task<PlazoPuntuaFila?> PlazoAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT t.IdPrueba AS IdTorneo, {Fecha("t.FechaFijarPuntua")} AS FechaLimite
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N' AND t.Visible = 'S';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPlazo>(
            new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.IdTorneo, f.FechaLimite);
    }

    public async Task<EquipoPuntuaFila?> EquipoAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT e.IdEquipo AS Id, t.IdPrueba AS IdTorneo, {Texto("t.Torneo", 400)} AS Torneo, {Texto("e.Aleatorio", 100)} AS Codigo,
                   {Texto("e.NombreEquipo", 200)} AS NombreEquipo, {Texto("t.ClaseEquipos", 100)} AS ClaseEquipos,
                   {Texto("c.Club", 300)} AS Club, {Texto("fe.Federacion", 200)} AS Federacion, {Entero("e.NumEquipo")} AS NumEquipo,
                   {Fecha("t.FechaFijarPuntua")} AS FechaLimite,
                   (SELECT MAX({Entero("d.NumJugadoresPuntuan")}) FROM SFEP_Torneos_Desglose AS d
                    WHERE d.IdPrueba = e.IdPrueba AND d.Borrado = 'N' AND d.Visible = 'S'
                      AND {Texto("d.Genero", 10)} = {Texto("e.Genero", 10)}) AS Puntuan
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = e.Equipo
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Equipo")}
            WHERE e.IdEquipo = @Id AND e.Borrado = 'N' AND t.Borrado = 'N';

            SELECT {Entero("j.NumLicencia")} AS Licencia,
                   LTRIM(RTRIM(COALESCE({Texto("j.Nombre", 100)}, N'') + N' ' + COALESCE({Texto("j.Apellido1", 100)}, N'') + N' '
                       + COALESCE({Texto("j.Apellido2", 100)}, N''))) AS Nombre,
                   {Decimal("j.Puntos")} AS Puntos, {Texto("j.Puntua", 10)} AS Puntua, {Texto("j.PuntuaVariable", 10)} AS Variable
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo = @Id AND j.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        var e = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).FirstOrDefault();
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false)).ToList();
        return e is null ? null : new(
            e.Id, e.IdTorneo, e.Torneo, e.Codigo, e.NombreEquipo, e.ClaseEquipos, e.Club, e.Federacion, e.NumEquipo, e.FechaLimite, e.Puntuan,
            [.. jugadores.Where(j => j.Licencia is > 0)
                .GroupBy(j => j.Licencia!.Value).Select(g => g.First())
                .Select(j => new JugadorPuntuaFila(j.Licencia!.Value, j.Nombre, j.Puntos, j.Puntua, j.Variable))]);
    }

    public async Task GuardarAsync(int idEquipo, IReadOnlyCollection<int> licencias, CancellationToken ct)
    {
        // Solo las filas que se pueden cambiar; las licencias van como parámetros (Dapper expande la lista).
        var lista = licencias.Count == 0 ? [0] : licencias.ToArray();
        var sql = $"""
            UPDATE SFEP_Inscripciones_Equipos_Jugadores
            SET Puntua = CASE WHEN {Entero("NumLicencia")} IN @Licencias THEN 'S' ELSE 'N' END
            WHERE IdEquipo = @IdEquipo AND Borrado = 'N' AND {Texto("PuntuaVariable", 10)} = N'S';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, new { IdEquipo = idEquipo, Licencias = lista }, cancellationToken: ct))
            .ConfigureAwait(false);
    }

    private sealed class FilaPlazo
    {
        public int IdTorneo { get; set; }
        public DateTime? FechaLimite { get; set; }
    }

    private sealed class FilaEquipo
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Codigo { get; set; }
        public string? NombreEquipo { get; set; }
        public string? ClaseEquipos { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? NumEquipo { get; set; }
        public DateTime? FechaLimite { get; set; }
        public int? Puntuan { get; set; }
    }

    private sealed class FilaJugador
    {
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public decimal? Puntos { get; set; }
        public string? Puntua { get; set; }
        public string? Variable { get; set; }
    }
}
