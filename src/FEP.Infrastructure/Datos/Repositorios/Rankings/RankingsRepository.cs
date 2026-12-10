using Dapper;
using FEP.Application.Rankings;

namespace FEP.Infrastructure.Datos.Repositorios.Rankings;

/// <summary>
/// Origen: RankingFed, CategoriasRanking, RankingFinal, RankingTorneo, RankingHistorial, Ranking_FEP y FCP_RnkUnico de la
/// API antigua (ver docs/api-antigua/rankings.md). Reproducen sus filtros, uniones y orden con parámetros (el ASP
/// concatenaba el SQL). Los números se convierten en SQL a int/decimal porque el tipo real de las columnas está por
/// confirmar (ver db/esquema/030-rankings.sql). Nunca escribe: RankingHistorial se calcula en memoria.
/// </summary>
internal sealed class RankingsRepository(IDbConnectionFactory conexiones) : IRankingsRepository
{
    private const string ColumnasTipo = """
        CAST(t.TipoRanking AS int) AS TipoRanking, CAST(t.IdFederacion AS int) AS IdFederacion,
        t.Ranking, t.Modalidad, t.Genero, t.Categoria, TRY_CONVERT(datetime, t.FechaAct, 103) AS FechaAct, TRY_CONVERT(int, t.Jugadores) AS Jugadores,
        TRY_CONVERT(int, t.Pruebas) AS Pruebas, CAST(t.ArchivoPDF AS nvarchar(400)) AS ArchivoPdf, TRY_CONVERT(int, t.TorneosAverage) AS TorneosAverage
        """;

    private const string FiltroTipoVisible = "t.Visible = 'S' AND t.Borrado = 'N' AND t.SumaDeRankings = 'N'";

    private const string ColumnasPuntos = """
        CAST(rf.TorneosJugador AS int) AS TorneosJugador, CAST(rf.PuntosTotal AS decimal(18, 4)) AS PuntosTotal,
        CAST(rf.Torneos AS int) AS Torneos, CAST(rf.Puntos AS decimal(18, 4)) AS Puntos
        """;

    public async Task<IReadOnlyList<RankingTipoFila>> TiposAsync(int idFederacion, CancellationToken ct)
    {
        var sql = $"""
            SELECT {ColumnasTipo}
            FROM SFEP_Ranking_Tipos AS t
            WHERE t.IdFederacion = @Federacion AND {FiltroTipoVisible}
            ORDER BY t.Modalidad, t.Categoria, t.TipoRanking;
            """;
        return await ListaAsync<FilaTipo, RankingTipoFila>(sql, new { Federacion = idFederacion }, f => f.ARecord(), ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<RankingTipoFila>> TiposDeJugadorAsync(int licencia, CancellationToken ct)
    {
        var sql = $"""
            SELECT {ColumnasTipo}
            FROM SFEP_RankingFinal AS rf
            INNER JOIN SFEP_Ranking_Tipos AS t ON rf.TipoRanking = t.TipoRanking AND rf.IdFederacion = t.IdFederacion
            WHERE rf.NumLicencia = @Licencia AND {FiltroTipoVisible}
            ORDER BY t.TipoRanking, t.IdFederacion;
            """;
        return await ListaAsync<FilaTipo, RankingTipoFila>(sql, new { Licencia = licencia }, f => f.ARecord(), ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PuestoFila>> ClasificacionAsync(
        int idFederacion, IReadOnlyCollection<int> tipos, int? provinciaClub, int? provinciaFicha, CancellationToken ct)
    {
        // Como RankingFinal.asp: la licencia del último año del jugador (vista JugadorUltimoAno) da su club, y el club
        // su provincia. Desempate estable por tipo y licencia (el ASP dejaba el orden de los empates al azar).
        var sql = $"""
            SELECT CAST(rf.TipoRanking AS int) AS TipoRanking, CAST(rf.NumLicencia AS int) AS NumLicencia,
                   CAST(rf.Posicion AS int) AS Posicion, fi.NombreCompleto, CAST(fi.DNI AS nvarchar(30)) AS Dni,
                   TRY_CONVERT(int, rf.Sube) AS Sube, TRY_CONVERT(int, rf.JornadasPuesto) AS JornadasPuesto,
                   CAST(fi.Foto AS nvarchar(5)) AS Foto,
                   {ColumnasPuntos}
            FROM SFEP_RankingFinal AS rf
            INNER JOIN JugadorUltimoAno AS u ON rf.NumLicencia = u.LicenciaJugador
            INNER JOIN SFEP_Licencia AS l ON u.Ano = l.[Año] AND l.Tipo = u.Tipo AND u.LicenciaJugador = l.IdLicencia
            LEFT JOIN SFEP_Clubes AS c ON l.ClubLicencia = c.IdClub
            INNER JOIN SFEP_Fichas AS fi ON rf.NumLicencia = fi.LicenciaJugador
            WHERE rf.IdFederacion = @Federacion AND rf.TipoRanking IN @Tipos AND rf.PuntosTotal > 0
              AND (@ProvinciaClub IS NULL OR c.Provincia = @ProvinciaClub)
              AND (@ProvinciaFicha IS NULL OR fi.Provincia = @ProvinciaFicha)
            ORDER BY rf.Posicion, rf.Puntos DESC, rf.TipoRanking, rf.NumLicencia;   -- como CargarRnkAbs.asp: con el puesto sin calcular (0), por puntos
            """;
        return await ListaAsync<FilaPuesto, PuestoFila>(
            sql,
            new { Federacion = idFederacion, Tipos = tipos, ProvinciaClub = provinciaClub, ProvinciaFicha = provinciaFicha },
            f => f.ARecord(),
            ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<PuestoFepFila>> ClasificacionFepAsync(int tipo, CancellationToken ct)
    {
        // Sin filtros de visible ni borrado, como Ranking_FEP.asp.
        var sql = $"""
            SELECT t.Ranking, t.FechaAct, CAST(rf.NumLicencia AS int) AS NumLicencia, CAST(rf.Posicion AS int) AS Posicion,
                   rf.Nombre, rf.Apellido1, rf.Apellido2, {ColumnasPuntos}
            FROM SFEP_RankingFinal AS rf
            INNER JOIN SFEP_Ranking_Tipos AS t ON t.TipoRanking = rf.TipoRanking AND rf.IdFederacion = t.IdFederacion
            WHERE t.TipoRanking = @Tipo AND t.IdFederacion = 0
            ORDER BY rf.Posicion, rf.NumLicencia;
            """;
        return await ListaAsync<FilaPuestoFep, PuestoFepFila>(sql, new { Tipo = tipo }, f => f.ARecord(), ct).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<PuestoUnicoFila> Puestos, IReadOnlyList<TorneoSumandoFila> Torneos)> RankingUnicoAsync(int tipo, CancellationToken ct)
    {
        // FCP_RnkUnico.asp hacía una consulta de torneos por jugador; aquí, todos los del ranking en una.
        const string sql = """
            SELECT CAST(rf.Posicion AS int) AS Posicion, CAST(rf.NumLicencia AS int) AS NumLicencia,
                   CAST(fi.NumTerritorial AS nvarchar(30)) AS NumTerritorial, fi.NombreCompleto,
                   CAST(rf.TorneosJugador AS int) AS TorneosJugador, CAST(rf.PuntosTotal AS decimal(18, 4)) AS PuntosTotal,
                   CAST(rf.Torneos AS int) AS Torneos, CAST(rf.Puntos AS decimal(18, 4)) AS Puntos
            FROM SFEP_RankingFinal AS rf
            INNER JOIN SFEP_Fichas AS fi ON rf.IdFicha = fi.IdFicha
            WHERE rf.IdFederacion = 0 AND rf.TipoRanking = @Tipo AND rf.Puntos > 0
            ORDER BY rf.Posicion, rf.NumLicencia;

            SELECT CAST(rt.IdJugador AS int) AS IdJugador, tor.Torneo, tor.FechaFin,
                   CAST(rt.Puntos AS decimal(18, 4)) AS Puntos, rt.Obs
            FROM SFEP_RankingTorneos AS rt
            INNER JOIN SFEP_Torneos AS tor ON rt.IdPrueba = tor.IdPrueba
            WHERE rt.Ranking = @Tipo AND rt.Federacion = 0 AND rt.EstaSumando = 'S'
              AND rt.IdJugador IN (SELECT rf.NumLicencia FROM SFEP_RankingFinal AS rf
                                   WHERE rf.IdFederacion = 0 AND rf.TipoRanking = @Tipo AND rf.Puntos > 0)
            ORDER BY rt.IdJugador, tor.FechaFin DESC, rt.IdPrueba;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Tipo = tipo }, cancellationToken: ct)).ConfigureAwait(false);
        var puestos = (await lector.ReadAsync<FilaPuestoUnico>().ConfigureAwait(false)).Select(f => f.ARecord()).ToList();
        var torneos = (await lector.ReadAsync<FilaTorneoSumando>().ConfigureAwait(false)).Select(f => f.ARecord()).ToList();
        return (puestos, torneos);
    }

    public async Task<IReadOnlyList<PuntosTorneoFila>> PuntosTorneoAsync(int idPrueba, int idFederacion, int tipo, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(fi.LicenciaJugador AS int) AS Licencia, fi.NombreCompleto, rt.Ronda, rt.Extra,
                   CAST(rt.Puntos AS decimal(18, 4)) AS Puntos, rt.Obs
            FROM SFEP_RankingTorneos AS rt
            INNER JOIN SFEP_Fichas AS fi ON rt.IdJugador = fi.LicenciaJugador
            WHERE rt.IdPrueba = @Prueba AND rt.Federacion = @Federacion AND rt.Ranking = @Tipo
            ORDER BY rt.Puntos DESC, fi.LicenciaJugador;
            """;
        return await ListaAsync<FilaPuntosTorneo, PuntosTorneoFila>(
            sql, new { Prueba = idPrueba, Federacion = idFederacion, Tipo = tipo }, f => f.ARecord(), ct).ConfigureAwait(false);
    }

    public async Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(l.Federacion AS int)
            FROM SFEP_Licencia AS l
            WHERE l.IdLicencia = @Licencia AND l.Tipo = 'J'
            ORDER BY l.[Año] DESC, l.Id DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<(IReadOnlyList<HistorialFila> Filas, int TorneosAverage)> HistorialAsync(int licencia, int tipo, int idFederacion, CancellationToken ct)
    {
        // Lo que RankingHistorial.asp metía en SFEP_Aux_RankingsListados, sin escribir: los resultados del jugador y si el
        // torneo cuenta para ese ranking (SFEP_Torneos_Rankings con SumaRanking), y los torneos de su average.
        const string sql = """
            SELECT CAST(rt.IdPrueba AS int) AS IdPrueba, CAST(tor.[Año] AS int) AS Anio, tor.Torneo, tor.FechaFin,
                   rt.Ronda, rt.Extra, CAST(rt.Puntos AS decimal(18, 4)) AS Puntos, rt.Obs,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Rankings AS tr
                                          WHERE tr.IdPrueba = rt.IdPrueba AND tr.Ranking = @Tipo AND tr.SumaRanking IS NOT NULL)
                             THEN 1 ELSE 0 END AS bit) AS Cuenta
            FROM SFEP_RankingTorneos AS rt
            INNER JOIN SFEP_Torneos AS tor ON rt.IdPrueba = tor.IdPrueba
            WHERE rt.IdJugador = @Licencia AND rt.Ranking = @Tipo AND rt.Federacion = @Federacion
            ORDER BY tor.FechaFin DESC, rt.IdPrueba;

            SELECT TOP (1) CAST(rf.Torneos AS int)
            FROM SFEP_RankingFinal AS rf
            WHERE rf.NumLicencia = @Licencia AND rf.IdFederacion = @Federacion AND rf.TipoRanking = @Tipo;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Licencia = licencia, Tipo = tipo, Federacion = idFederacion }, cancellationToken: ct)).ConfigureAwait(false);
        var filas = (await lector.ReadAsync<FilaHistorial>().ConfigureAwait(false)).Select(f => f.ARecord()).ToList();
        var torneos = await lector.ReadSingleOrDefaultAsync<int?>().ConfigureAwait(false);
        return (filas, torneos ?? 0);
    }

    private async Task<IReadOnlyList<TRecord>> ListaAsync<TFila, TRecord>(string sql, object parametros, Func<TFila, TRecord> mapear, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<TFila>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(mapear)];
    }

    // Filas de Dapper (propiedades con set) → records de la capa de aplicación.

    private sealed class FilaTipo
    {
        public int TipoRanking { get; set; }
        public int IdFederacion { get; set; }
        public string? Ranking { get; set; }
        public string? Modalidad { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }

        public DateTime? FechaAct { get; set; }
        public int? Jugadores { get; set; }
        public int? Pruebas { get; set; }
        public string? ArchivoPdf { get; set; }
        public int? TorneosAverage { get; set; }

        public RankingTipoFila ARecord() =>
            new(TipoRanking, IdFederacion, Ranking, Modalidad, Genero, Categoria, FechaAct, Jugadores, Pruebas, ArchivoPdf, TorneosAverage);
    }

    private sealed class FilaPuesto
    {
        public int TipoRanking { get; set; }
        public int NumLicencia { get; set; }
        public int? Posicion { get; set; }
        public string? NombreCompleto { get; set; }
        public string? Dni { get; set; }
        public int? TorneosJugador { get; set; }
        public decimal? PuntosTotal { get; set; }
        public int? Torneos { get; set; }
        public decimal? Puntos { get; set; }

        public int? Sube { get; set; }
        public int? JornadasPuesto { get; set; }
        public string? Foto { get; set; }

        public PuestoFila ARecord() =>
            new(TipoRanking, NumLicencia, Posicion, NombreCompleto, Dni, TorneosJugador, PuntosTotal, Torneos, Puntos, Sube, JornadasPuesto, Foto);
    }

    private sealed class FilaPuestoFep
    {
        public string? Ranking { get; set; }
        public DateTime? FechaAct { get; set; }
        public int NumLicencia { get; set; }
        public int? Posicion { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public int? TorneosJugador { get; set; }
        public decimal? PuntosTotal { get; set; }
        public int? Torneos { get; set; }
        public decimal? Puntos { get; set; }

        public PuestoFepFila ARecord() =>
            new(Ranking, FechaAct, NumLicencia, Posicion, Nombre, Apellido1, Apellido2, TorneosJugador, PuntosTotal, Torneos, Puntos);
    }

    private sealed class FilaPuestoUnico
    {
        public int? Posicion { get; set; }
        public int NumLicencia { get; set; }
        public string? NumTerritorial { get; set; }
        public string? NombreCompleto { get; set; }
        public int? TorneosJugador { get; set; }
        public decimal? PuntosTotal { get; set; }
        public int? Torneos { get; set; }
        public decimal? Puntos { get; set; }

        public PuestoUnicoFila ARecord() => new(Posicion, NumLicencia, NumTerritorial, NombreCompleto, TorneosJugador, PuntosTotal, Torneos, Puntos);
    }

    private sealed class FilaTorneoSumando
    {
        public int IdJugador { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaFin { get; set; }
        public decimal? Puntos { get; set; }
        public string? Obs { get; set; }

        public TorneoSumandoFila ARecord() => new(IdJugador, Torneo, FechaFin, Puntos, Obs);
    }

    private sealed class FilaPuntosTorneo
    {
        public int Licencia { get; set; }
        public string? NombreCompleto { get; set; }
        public string? Ronda { get; set; }
        public string? Extra { get; set; }
        public decimal? Puntos { get; set; }
        public string? Obs { get; set; }

        public PuntosTorneoFila ARecord() => new(Licencia, NombreCompleto, Ronda, Extra, Puntos, Obs);
    }

    private sealed class FilaHistorial
    {
        public int IdPrueba { get; set; }
        public int? Anio { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Ronda { get; set; }
        public string? Extra { get; set; }
        public decimal? Puntos { get; set; }
        public string? Obs { get; set; }
        public bool Cuenta { get; set; }

        public HistorialFila ARecord() => new(IdPrueba, Anio, Torneo, FechaFin, Ronda, Extra, Puntos, Obs, Cuenta);
    }
}
