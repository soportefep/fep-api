using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Cuadro.asp y Partidos.asp (Enfrentamientos) de la API antigua (ver docs/api-antigua/competicion-cuadros.md).
/// Mismas tablas, filtros y órdenes con parámetros, en UNA ida a la BD: el ASP hacía hasta tres consultas por línea del
/// cuadro (jugadores, parejas del grupo, menor avance) y una por cabeza de serie.
/// </summary>
internal sealed class CuadrosRepository(IDbConnectionFactory conexiones) : ICuadrosRepository
{
    // Las líneas del cuadro se unen al torneo por IdTorneo + IdFederacion, como en el ASP.
    private const string Torneo = """
        DECLARE @IdTorneo int, @IdFed int;
        SELECT TOP (1) @IdTorneo = IdTorneo, @IdFed = IdFederacion FROM SFEP_Torneos WHERE IdPrueba = @Id;
        """;

    private const string Cuadro = """
        c.IdTorneo = @IdTorneo AND c.IdFederacion = @IdFed AND c.Genero = @Genero AND c.Categoria = @Categoria AND c.Nivel = @Nivel
        """;

    public async Task<bool> ExisteAsync(ClaveCuadro clave, CancellationToken ct)
    {
        var sql = $"""
            {Torneo}
            SELECT CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Cuadros AS c WHERE {Cuadro} AND c.Cuadro = @Fase) THEN 1 ELSE 0 END;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<bool>(new CommandDefinition(sql, Parametros(clave), cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<string, object?>?> DesgloseAsync(ClaveCuadro clave, CancellationToken ct)
    {
        const string sql = "SELECT TOP (1) * FROM SFEP_Torneos_Desglose WHERE IdPrueba = @Id AND Tipo = @Categoria AND Genero = @Genero ORDER BY Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync(new CommandDefinition(sql, Parametros(clave), cancellationToken: ct)).ConfigureAwait(false);
        return filas.Cast<IDictionary<string, object>>().FirstOrDefault() is { } fila
            ? fila.ToDictionary(c => c.Key, c => (object?)c.Value, StringComparer.OrdinalIgnoreCase)
            : null;
    }

    public async Task<CuadroDatos> DatosAsync(ClaveCuadro clave, int? idCatLiga, bool horariosOcultos, CancellationToken ct)
    {
        // Consolación: sus líneas y la primera ronda (mayor avance) del cuadro final.
        var deLaFase = clave.EsConsola
            ? "(x.Cuadro = 'Consola' OR (x.Cuadro = 'Final' AND x.Avance = @MaxFinal))"
            : "x.Cuadro = @Fase";
        var ordenLineas = clave.EsLiguilla ? "c.Avance, c.Posicion" : "c.Avance DESC, c.Posicion";
        var horariosVisibles = horariosOcultos && !clave.EsLiguilla && !clave.EsConsola ? "1 = 1" : "h.Visible = 'S'";
        var ordenHorarios = clave.EsConsola ? "h.Avance DESC, h.Posicion" : "h.Cuadro, h.Avance DESC, h.Posicion";
        var ordenResultados = clave.EsConsola ? "r.Avance DESC, r.Posicion" : "r.Avance, r.Cuadro, r.Posicion";

        var sql = $"""
            {Torneo}
            DECLARE @MaxFinal int = ISNULL((SELECT MAX(c.Avance) FROM SFEP_Torneos_Cuadros AS c WHERE {Cuadro} AND c.Cuadro = 'Final'), 0);
            DECLARE @MaxFase int = ISNULL((SELECT MAX(c.Avance) FROM SFEP_Torneos_Cuadros AS c WHERE {Cuadro} AND c.Cuadro = @Fase), 0);

            SELECT t.Liga, t.TipoTorneo,
                   (SELECT TOP (1) l.Categoria FROM SFEP_Torneos_Ligas AS l WHERE l.IdCat = @IdCat ORDER BY l.IdCat) AS CategoriaLiga,
                   CAST(CASE WHEN n.Existe IS NULL THEN 0 ELSE 1 END AS bit) AS TieneNombre, n.Nombre,
                   ISNULL((SELECT MAX(c.Avance) FROM SFEP_Torneos_Cuadros AS c WHERE {Cuadro} AND c.Cuadro = @CuadroTitulo), 0) AS AvanceMaxTitulo,
                   @MaxFinal AS AvanceMaxFinal, @MaxFase AS AvanceMaxFase,
                   (SELECT MIN(c.Avance) FROM SFEP_Torneos_Cuadros AS c WHERE {Cuadro} AND c.Cuadro = @Fase) AS AvanceMinFase,
                   (SELECT COUNT(*) FROM (SELECT c.Pareja FROM SFEP_Torneos_Cuadros AS c WHERE {Cuadro} AND c.Cuadro = @Fase GROUP BY c.Pareja) AS p) AS ParejasDistintas
            FROM SFEP_Torneos AS t
            OUTER APPLY (SELECT TOP (1) 1 AS Existe, cn.Nombre FROM SFEP_Torneos_Cuadros_Nombres AS cn
                         WHERE cn.IdPrueba = @Id AND cn.Nivel = @Nivel AND cn.Categoria = @Categoria AND cn.Genero = @Genero AND cn.Cuadro = @Fase
                         ORDER BY cn.Id) AS n
            WHERE t.IdPrueba = @Id;

            SELECT CAST(c.Avance AS int) AS Avance, CAST(c.Posicion AS int) AS Posicion, CAST(c.Pareja AS int) AS Pareja,
                   CAST(c.CDS AS nvarchar(10)) AS Cds, c.Letra, c.Exento
            FROM SFEP_Torneos_Cuadros AS c
            WHERE {Cuadro} AND {deLaFase.Replace("x.", "c.", StringComparison.Ordinal)}
            ORDER BY {ordenLineas}, c.Id;

            SELECT CAST(j.NumPareja AS int) AS NumPareja, CAST(j.OrdenPareja AS int) AS OrdenPareja, j.Jugador, CAST(j.IdFicha AS int) AS IdFicha
            FROM SFEP_Torneos_Jugadores AS j
            WHERE j.Torneo = @IdTorneo AND j.IdFederacion = @IdFed AND j.Genero = @Genero AND j.Categoria = @Categoria
            ORDER BY j.NumPareja, j.OrdenPareja, j.Id;

            SELECT CAST(e.NumEquipo AS int) AS NumEquipo, e.Equipo
            FROM SFEP_Torneos_Equipos AS e
            WHERE e.Torneo = @IdTorneo AND e.IdFederacion = @IdFed
            ORDER BY e.NumEquipo, e.Id;

            SELECT CAST(c.CDS AS nvarchar(10)) AS Cds, CAST(SUM(j.Puntos) AS decimal(18, 4)) AS Puntos
            FROM SFEP_Torneos_Cuadros AS c
            INNER JOIN SFEP_Torneos_Jugadores AS j
                ON j.Categoria = c.Categoria AND c.Pareja = j.NumPareja AND c.IdTorneo = j.Torneo AND c.IdFederacion = j.IdFederacion AND c.Genero = j.Genero
            WHERE {Cuadro} AND c.Avance = @MaxFase AND c.Cuadro = @CuadroTitulo
            GROUP BY c.CDS
            HAVING c.CDS <> ''
            ORDER BY c.CDS;

            -- Jugadores de cada cabeza de serie: como el ASP, SIN filtrar por cuadro.
            SELECT CAST(c.CDS AS nvarchar(10)) AS Cds, j.Jugador, CAST(j.OrdenPareja AS int) AS OrdenPareja
            FROM SFEP_Torneos_Cuadros AS c
            INNER JOIN SFEP_Torneos_Jugadores AS j
                ON j.Categoria = c.Categoria AND c.Pareja = j.NumPareja AND c.IdTorneo = j.Torneo AND c.IdFederacion = j.IdFederacion AND c.Genero = j.Genero
            WHERE {Cuadro} AND c.Avance = @MaxFase AND c.CDS <> ''
            ORDER BY c.CDS, j.OrdenPareja, c.Id, j.Id;

            SELECT CAST(lq.Posicion AS int) AS Posicion, CAST(lq.Pareja AS nvarchar(300)) AS Pareja,
                   CAST(lq.Puntos AS decimal(18, 4)) AS Puntos, CAST(lq.PG AS decimal(18, 4)) AS PG, CAST(lq.PP AS decimal(18, 4)) AS PP,
                   CAST(lq.SetG AS decimal(18, 4)) AS SetG, CAST(lq.SetP AS decimal(18, 4)) AS SetP,
                   CAST(lq.JG AS decimal(18, 4)) AS JG, CAST(lq.JP AS decimal(18, 4)) AS JP
            FROM SFEP_Torneos_Liguilla AS lq
            WHERE @Liguilla = 1 AND lq.IdPrueba = @Id AND lq.Genero = @Genero AND lq.[Categoría] = @Categoria AND lq.Nivel = @Nivel
            ORDER BY lq.Posicion, lq.Id;

            SELECT CAST(h.IdPartido AS int) AS IdPartido, CAST(h.Avance AS int) AS Avance, CAST(h.Posicion AS int) AS Posicion,
                   h.Dia, CAST(h.Lugar AS nvarchar(300)) AS Lugar, CAST(h.Obs AS nvarchar(300)) AS Obs, h.VS AS Vs
            FROM SFEP_Torneos_Horarios AS h
            WHERE h.IdPrueba = @Id AND h.Nivel = @Nivel AND h.Categoria = @Categoria AND h.Genero = @Genero AND {horariosVisibles}
              AND {deLaFase.Replace("x.", "h.", StringComparison.Ordinal)}
            ORDER BY {ordenHorarios}, h.Id;

            SELECT CAST(r.IdPartido AS int) AS IdPartido, CAST(r.Avance AS int) AS Avance, CAST(r.Posicion AS int) AS Posicion,
                   CAST(r.Resultado AS nvarchar(300)) AS Resultado, r.GanaPareja1, r.GanaPareja2,
                   CAST(r.ObsEquipo1 AS nvarchar(300)) AS ObsEquipo1, CAST(r.ObsEquipo2 AS nvarchar(300)) AS ObsEquipo2
            FROM SFEP_Torneos_Resultados AS r
            WHERE r.IdPrueba = @Id AND r.Categoria = @Categoria AND r.Genero = @Genero AND r.Nivel = @Nivel
              AND {deLaFase.Replace("x.", "r.", StringComparison.Ordinal)}
            ORDER BY {ordenResultados}, r.Id;
            """;

        var parametros = new DynamicParameters(Parametros(clave));
        parametros.Add("IdCat", idCatLiga);
        parametros.Add("CuadroTitulo", clave.Fase is "FINAL" or "CONSOLA" ? "Final" : clave.Fase);
        parametros.Add("Liguilla", clave.EsLiguilla ? 1 : 0);

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        var cabecera = await lector.ReadSingleOrDefaultAsync<FilaCabecera>().ConfigureAwait(false) ?? new FilaCabecera();
        var lineas = (await lector.ReadAsync<FilaLinea>().ConfigureAwait(false)).Select(f => new LineaCuadroFila(f.Avance, f.Posicion, f.Pareja, f.Cds, f.Letra, f.Exento)).ToList();
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false)).Select(f => new JugadorParejaFila(f.NumPareja, f.OrdenPareja, f.Jugador, f.IdFicha)).ToList();
        var equipos = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).Select(f => new EquipoFila(f.NumEquipo, f.Equipo)).ToList();
        var cabezas = (await lector.ReadAsync<FilaCabeza>().ConfigureAwait(false)).Select(f => new CabezaSerieFila(f.Cds, f.Puntos)).ToList();
        var jugadoresCabezas = (await lector.ReadAsync<FilaJugadorCabeza>().ConfigureAwait(false)).Select(f => new JugadorCabezaSerieFila(f.Cds, f.Jugador, f.OrdenPareja)).ToList();
        var clasificacion = (await lector.ReadAsync<FilaLiguilla>().ConfigureAwait(false))
            .Select(f => new LiguillaFila(f.Posicion, f.Pareja, f.Puntos, f.PG, f.PP, f.SetG, f.SetP, f.JG, f.JP)).ToList();
        var horarios = (await lector.ReadAsync<FilaHorario>().ConfigureAwait(false))
            .Select(f => new HorarioFila(f.IdPartido, f.Avance, f.Posicion, f.Dia, f.Lugar, f.Obs, f.Vs)).ToList();
        var resultados = (await lector.ReadAsync<FilaResultado>().ConfigureAwait(false))
            .Select(f => new ResultadoFila(f.IdPartido, f.Avance, f.Posicion, f.Resultado, f.GanaPareja1, f.GanaPareja2, f.ObsEquipo1, f.ObsEquipo2)).ToList();

        return new CuadroDatos(
            cabecera.Liga, cabecera.TipoTorneo, cabecera.CategoriaLiga, cabecera.TieneNombre, cabecera.Nombre,
            cabecera.AvanceMaxTitulo, cabecera.AvanceMaxFinal, cabecera.AvanceMaxFase, cabecera.AvanceMinFase, cabecera.ParejasDistintas,
            lineas, jugadores, equipos, cabezas, jugadoresCabezas, clasificacion, horarios, resultados);
    }

    private static object Parametros(ClaveCuadro clave) =>
        new { Id = clave.IdPrueba, clave.Genero, clave.Categoria, clave.Fase, clave.Nivel };

    private sealed class FilaCabecera
    {
        public string? Liga { get; set; }
        public string? TipoTorneo { get; set; }
        public string? CategoriaLiga { get; set; }
        public bool TieneNombre { get; set; }
        public string? Nombre { get; set; }
        public int? AvanceMaxTitulo { get; set; }
        public int? AvanceMaxFinal { get; set; }
        public int? AvanceMaxFase { get; set; }
        public int? AvanceMinFase { get; set; }
        public int ParejasDistintas { get; set; }
    }

    private sealed class FilaLinea
    {
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public int? Pareja { get; set; }
        public string? Cds { get; set; }
        public string? Letra { get; set; }
        public string? Exento { get; set; }
    }

    private sealed class FilaJugador
    {
        public int NumPareja { get; set; }
        public int? OrdenPareja { get; set; }
        public string? Jugador { get; set; }
        public int? IdFicha { get; set; }
    }

    private sealed class FilaEquipo
    {
        public int NumEquipo { get; set; }
        public string? Equipo { get; set; }
    }

    private sealed class FilaCabeza
    {
        public string? Cds { get; set; }
        public decimal? Puntos { get; set; }
    }

    private sealed class FilaJugadorCabeza
    {
        public string? Cds { get; set; }
        public string? Jugador { get; set; }
        public int? OrdenPareja { get; set; }
    }

    private sealed class FilaLiguilla
    {
        public int? Posicion { get; set; }
        public string? Pareja { get; set; }
        public decimal? Puntos { get; set; }
        public decimal? PG { get; set; }
        public decimal? PP { get; set; }
        public decimal? SetG { get; set; }
        public decimal? SetP { get; set; }
        public decimal? JG { get; set; }
        public decimal? JP { get; set; }
    }

    private sealed class FilaHorario
    {
        public int? IdPartido { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public DateTime? Dia { get; set; }
        public string? Lugar { get; set; }
        public string? Obs { get; set; }
        public string? Vs { get; set; }
    }

    private sealed class FilaResultado
    {
        public int? IdPartido { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public string? Resultado { get; set; }
        public string? GanaPareja1 { get; set; }
        public string? GanaPareja2 { get; set; }
        public string? ObsEquipo1 { get; set; }
        public string? ObsEquipo2 { get; set; }
    }
}
