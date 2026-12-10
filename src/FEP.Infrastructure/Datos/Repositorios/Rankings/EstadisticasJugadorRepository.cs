using Dapper;
using FEP.Application.Rankings;

namespace FEP.Infrastructure.Datos.Repositorios.Rankings;

/// <summary>
/// Origen: <c>Estadisticas.asp</c> de la web actual (ver docs/api-antigua/rankings.md, «Estadísticas de jugador»). Las
/// mismas tablas, uniones y filtros, con parámetros y en una sola ida a la BD: el ASP hacía 3 consultas por torneo y
/// borraba y rellenaba <c>SFEP_estadisticasWeb</c> en cada visita; aquí no se escribe nada. Las columnas de tipo dudoso
/// se leen como texto y después se convierten (<c>TRY_CONVERT</c>): así no fallan aunque sean text/ntext.
/// </summary>
internal sealed class EstadisticasJugadorRepository(IDbConnectionFactory conexiones) : IEstadisticasJugadorRepository
{
    public async Task<EstadisticasJugadorFilas?> EstadisticasAsync(int licencia, CancellationToken ct)
    {
        // Periodo: los 12 meses anteriores a la última actualización del ranking único (como fechainicio en el ASP).
        const string sql = """
            DECLARE @Desde datetime = DATEADD(year, -1, COALESCE(
                (SELECT TOP (1) COALESCE(TRY_CONVERT(datetime, CAST(t.FechaAct AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(t.FechaAct AS nvarchar(30)))) FROM SFEP_Ranking_Tipos AS t
                 WHERE t.IdFederacion = 0 AND t.TipoRanking = 10000),
                GETDATE()));

            DECLARE @Parejas TABLE (IdPrueba int NOT NULL, FechaFin datetime NULL, IdTorneo int NULL, IdFederacion int NULL,
                                    NumPareja int NOT NULL, Genero nvarchar(10) NULL, Categoria nvarchar(60) NULL);
            INSERT INTO @Parejas (IdPrueba, FechaFin, IdTorneo, IdFederacion, NumPareja, Genero, Categoria)
            SELECT DISTINCT CAST(tor.IdPrueba AS int), tor.FechaFin, TRY_CONVERT(int, TRY_CONVERT(float, CAST(tor.IdTorneo AS nvarchar(100)))), TRY_CONVERT(int, TRY_CONVERT(float, CAST(tor.IdFederacion AS nvarchar(100)))),
                   TRY_CONVERT(int, TRY_CONVERT(float, CAST(tj.NumPareja AS nvarchar(100)))), CAST(tj.Genero AS nvarchar(10)), CAST(tj.Categoria AS nvarchar(60))
            FROM SFEP_RankingTorneos AS rt
            INNER JOIN SFEP_Torneos AS tor ON rt.IdPrueba = tor.IdPrueba
            INNER JOIN SFEP_Torneos_Jugadores AS tj ON tj.Torneo = tor.IdTorneo AND tj.IdFederacion = tor.IdFederacion
            WHERE rt.Ranking IN (10000, 10001) AND rt.Federacion = 0 AND rt.IdJugador = @Licencia AND tor.FechaFin > @Desde
              AND tj.IdFicha = @Licencia AND TRY_CONVERT(int, TRY_CONVERT(float, CAST(tj.NumPareja AS nvarchar(100)))) IS NOT NULL;

            -- 1. Ficha y clubes de su última licencia de jugador.
            SELECT TOP (1) CAST(fi.LicenciaJugador AS int) AS Licencia, CAST(fi.Nombre AS nvarchar(100)) AS Nombre,
                   CAST(fi.Apellido1 AS nvarchar(100)) AS Apellido1, CAST(fi.Apellido2 AS nvarchar(100)) AS Apellido2,
                   CAST(fi.NombreCompleto AS nvarchar(300)) AS NombreCompleto, COALESCE(TRY_CONVERT(datetime, CAST(fi.FechaNac AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(fi.FechaNac AS nvarchar(30)))) AS FechaNac,
                   CAST(fi.Foto AS nvarchar(5)) AS Foto, CAST(ca.Club AS nvarchar(200)) AS ClubAutonomico, CAST(cn.Club AS nvarchar(200)) AS ClubNacional
            FROM SFEP_Fichas AS fi
            LEFT JOIN SFEP_Licencia AS l ON l.IdLicencia = fi.LicenciaJugador AND l.Tipo = 'J'
            LEFT JOIN SFEP_Clubes AS ca ON l.ClubLicencia = ca.IdClub
            LEFT JOIN SFEP_Clubes AS cn ON l.ClubNacional = cn.IdClub
            WHERE fi.LicenciaJugador = @Licencia AND ISNULL(CAST(fi.Fallecido AS nvarchar(5)), N'N') <> N'S'
            ORDER BY l.[Año] DESC;

            -- 2. Su pareja en cada torneo (el compañero: misma pareja, género y categoría).
            SELECT p.IdPrueba, p.FechaFin, p.NumPareja,
                   (SELECT TOP (1) LTRIM(RTRIM(CONCAT(RTRIM(fi.Nombre), ' ', RTRIM(fi.Apellido1), ' ', RTRIM(fi.Apellido2))))
                    FROM SFEP_Torneos_Jugadores AS tj
                    INNER JOIN SFEP_Fichas AS fi ON tj.IdFicha = fi.LicenciaJugador
                    WHERE tj.Torneo = p.IdTorneo AND tj.IdFederacion = p.IdFederacion AND TRY_CONVERT(int, TRY_CONVERT(float, CAST(tj.NumPareja AS nvarchar(100)))) = p.NumPareja
                      AND tj.IdFicha <> @Licencia AND tj.Genero = p.Genero AND tj.Categoria = p.Categoria) AS Companero
            FROM @Parejas AS p;

            -- 3. Partidos de esas parejas.
            SELECT CAST(r.IdPrueba AS int) AS IdPrueba, TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.IdPareja1 AS nvarchar(100)))) AS IdPareja1, TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.IdPareja2 AS nvarchar(100)))) AS IdPareja2,
                   CAST(r.GanaPareja1 AS nvarchar(5)) AS GanaPareja1, CAST(r.GanaPareja2 AS nvarchar(5)) AS GanaPareja2,
                   TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.Set1Jug1 AS nvarchar(100)))) AS Set1Jug1, TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.Set1Jug2 AS nvarchar(100)))) AS Set1Jug2,
                   TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.Set2Jug1 AS nvarchar(100)))) AS Set2Jug1, TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.Set2Jug2 AS nvarchar(100)))) AS Set2Jug2,
                   TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.Set3Jug1 AS nvarchar(100)))) AS Set3Jug1, TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.Set3Jug2 AS nvarchar(100)))) AS Set3Jug2
            FROM SFEP_Torneos_Resultados AS r
            INNER JOIN @Parejas AS p ON r.IdPrueba = p.IdPrueba
                AND (TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.IdPareja1 AS nvarchar(100)))) = p.NumPareja OR TRY_CONVERT(int, TRY_CONVERT(float, CAST(r.IdPareja2 AS nvarchar(100)))) = p.NumPareja);

            -- 4. Nivel y ronda en los cuadros de esos torneos.
            SELECT TRY_CONVERT(int, TRY_CONVERT(float, CAST(c.Nivel AS nvarchar(100)))) AS Nivel, TRY_CONVERT(int, TRY_CONVERT(float, CAST(c.Avance AS nvarchar(100)))) AS Avance, CAST(tor.IdPrueba AS int) AS IdPrueba
            FROM SFEP_Torneos AS tor
            INNER JOIN SFEP_RankingTorneos AS rt ON tor.IdPrueba = rt.IdPrueba
            INNER JOIN SFEP_Torneos_Cuadros AS c ON tor.IdFederacion = c.IdFederacion AND tor.IdTorneo = c.IdTorneo
            INNER JOIN SFEP_Torneos_Jugadores AS tj ON c.IdFederacion = tj.IdFederacion AND c.IdTorneo = tj.Torneo
                AND c.Genero = tj.Genero AND c.Categoria = tj.Categoria AND c.Pareja = tj.NumPareja AND rt.IdJugador = tj.IdFicha
            WHERE rt.Ranking IN (10000, 10001) AND rt.Federacion = 0 AND rt.IdJugador = @Licencia AND tor.FechaFin > @Desde
              AND TRY_CONVERT(int, TRY_CONVERT(float, CAST(c.Nivel AS nvarchar(100)))) IS NOT NULL AND TRY_CONVERT(int, TRY_CONVERT(float, CAST(c.Avance AS nvarchar(100)))) IS NOT NULL;

            -- 5. Últimas 12 actualizaciones del ranking único.
            SELECT TOP (12) COALESCE(TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)))) AS Fecha, TRY_CONVERT(int, TRY_CONVERT(float, CAST(h.Posicion AS nvarchar(100)))) AS Posicion,
                   TRY_CONVERT(decimal(18, 4), TRY_CONVERT(float, CAST(h.Puntos AS nvarchar(100)))) AS Puntos
            FROM SFEP_Ranking_Historico AS h
            WHERE h.Licencia = @Licencia AND h.Ranking IN (10000, 10001) AND h.Federacion = 0
              AND COALESCE(TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)))) IS NOT NULL
            ORDER BY COALESCE(TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)))) DESC;

            -- 6. Campeonatos por equipos de la FEP (desde 2013) en los que juega o puntúa.
            SELECT CAST(tor.IdPrueba AS int) AS IdPrueba, TRY_CONVERT(int, TRY_CONVERT(float, CAST(tor.[Año] AS nvarchar(100)))) AS Anio, CAST(tor.Torneo AS nvarchar(300)) AS Torneo,
                   tor.FechaFin, CAST(j.Juega AS nvarchar(5)) AS Juega, CAST(j.Puntua AS nvarchar(5)) AS Puntua
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Inscripciones_Equipos_Jugadores AS j ON e.IdEquipo = j.IdEquipo
            INNER JOIN SFEP_Torneos AS tor ON e.IdPrueba = tor.IdPrueba
            WHERE tor.IdFederacion = 0 AND TRY_CONVERT(int, TRY_CONVERT(float, CAST(tor.[Año] AS nvarchar(100)))) > 2012 AND j.NumLicencia = @Licencia
              AND (CAST(j.Juega AS nvarchar(5)) = N'S' OR CAST(j.Puntua AS nvarchar(5)) = N'S')
            ORDER BY TRY_CONVERT(int, TRY_CONVERT(float, CAST(tor.[Año] AS nvarchar(100)))) DESC, tor.FechaFin DESC;

            -- 7. Mejor puesto de todo el histórico del ranking único (el más reciente si lo repite).
            SELECT TOP (1) COALESCE(TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)))) AS Fecha, TRY_CONVERT(int, TRY_CONVERT(float, CAST(h.Posicion AS nvarchar(100)))) AS Posicion,
                   TRY_CONVERT(decimal(18, 4), TRY_CONVERT(float, CAST(h.Puntos AS nvarchar(100)))) AS Puntos
            FROM SFEP_Ranking_Historico AS h
            WHERE h.Licencia = @Licencia AND h.Ranking IN (10000, 10001) AND h.Federacion = 0
              AND TRY_CONVERT(int, TRY_CONVERT(float, CAST(h.Posicion AS nvarchar(100)))) > 0 AND COALESCE(TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)))) IS NOT NULL
            ORDER BY TRY_CONVERT(int, TRY_CONVERT(float, CAST(h.Posicion AS nvarchar(100)))), COALESCE(TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)), 103), TRY_CONVERT(datetime, CAST(h.Fecha AS nvarchar(30)))) DESC;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct))
            .ConfigureAwait(false);

        var ficha = await lector.ReadSingleOrDefaultAsync<FilaFicha>().ConfigureAwait(false);
        var parejas = (await lector.ReadAsync<FilaPareja>().ConfigureAwait(false)).ToList();
        var partidos = (await lector.ReadAsync<FilaPartido>().ConfigureAwait(false)).ToList();
        var cuadros = (await lector.ReadAsync<FilaCuadro>().ConfigureAwait(false)).ToList();
        var historico = (await lector.ReadAsync<FilaHistorico>().ConfigureAwait(false)).ToList();
        var equipos = (await lector.ReadAsync<FilaEquipos>().ConfigureAwait(false)).ToList();
        var mejor = await lector.ReadSingleOrDefaultAsync<FilaHistorico>().ConfigureAwait(false);
        if (ficha is null)
        {
            return null;
        }

        return new EstadisticasJugadorFilas(
            new(ficha.Licencia, ficha.Nombre, ficha.Apellido1, ficha.Apellido2, ficha.NombreCompleto, ficha.FechaNac, ficha.Foto,
                ficha.ClubAutonomico, ficha.ClubNacional),
            [.. parejas.Select(p => new ParejaTorneoFila(p.IdPrueba, p.FechaFin, p.NumPareja, p.Companero))],
            [.. partidos.Select(p => new PartidoFila(
                p.IdPrueba, p.IdPareja1, p.IdPareja2, p.GanaPareja1, p.GanaPareja2, p.Set1Jug1, p.Set1Jug2, p.Set2Jug1, p.Set2Jug2, p.Set3Jug1, p.Set3Jug2))],
            [.. cuadros.Where(c => c.Nivel is not null && c.Avance is not null).Select(c => new ResultadoCuadroFila(c.Nivel!.Value, c.Avance!.Value, c.IdPrueba))],
            [.. historico.Where(h => h.Fecha is not null).Select(h => new HistoricoRankingFila(h.Fecha!.Value, h.Posicion, h.Puntos))],
            [.. equipos.Select(e => new TorneoEquiposFila(e.IdPrueba, e.Anio, e.Torneo, e.FechaFin, e.Juega, e.Puntua))],
            mejor is { Fecha: { } fm } ? new HistoricoRankingFila(fm, mejor.Posicion, mejor.Puntos) : null);
    }

    // Filas de Dapper (propiedades con set).

    private sealed class FilaFicha
    {
        public int Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? NombreCompleto { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Foto { get; set; }
        public string? ClubAutonomico { get; set; }
        public string? ClubNacional { get; set; }
    }

    private sealed class FilaPareja
    {
        public int IdPrueba { get; set; }
        public DateTime? FechaFin { get; set; }
        public int NumPareja { get; set; }
        public string? Companero { get; set; }
    }

    private sealed class FilaPartido
    {
        public int IdPrueba { get; set; }
        public int? IdPareja1 { get; set; }
        public int? IdPareja2 { get; set; }
        public string? GanaPareja1 { get; set; }
        public string? GanaPareja2 { get; set; }
        public int? Set1Jug1 { get; set; }
        public int? Set1Jug2 { get; set; }
        public int? Set2Jug1 { get; set; }
        public int? Set2Jug2 { get; set; }
        public int? Set3Jug1 { get; set; }
        public int? Set3Jug2 { get; set; }
    }

    private sealed class FilaCuadro
    {
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public int? IdPrueba { get; set; }
    }

    private sealed class FilaHistorico
    {
        public DateTime? Fecha { get; set; }
        public int? Posicion { get; set; }
        public decimal? Puntos { get; set; }
    }

    private sealed class FilaEquipos
    {
        public int IdPrueba { get; set; }
        public int? Anio { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Juega { get; set; }
        public string? Puntua { get; set; }
    }
}
