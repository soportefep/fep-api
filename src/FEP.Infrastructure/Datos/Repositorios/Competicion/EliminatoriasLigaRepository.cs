using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Ligas_Calendario, Ligas_DetalleEliminatoria, Ligas_EquiposEliminatoria, Ligas_ActaEliminatoria y
/// Ligas_AccesoActa de la API antigua (ver docs/api-antigua/ligas.md). Mismos filtros con parámetros (el ASP concatenaba
/// el SQL, incluso la jornada sin limpiar); «la primera fila» del ASP, que no ordenaba, es aquí la de menor id; lo que
/// el ASP consultaba eliminatoria a eliminatoria o equipo a equipo, en la misma ida a la BD.
/// </summary>
internal sealed class EliminatoriasLigaRepository(IDbConnectionFactory conexiones) : IEliminatoriasLigaRepository
{
    private const string ColumnasResultado = """
        CAST(r.Avance AS int) AS Avance, CAST(r.PartidosEquipo1 AS int) AS PartidosEquipo1, CAST(r.PartidosEquipo2 AS int) AS PartidosEquipo2,
        CAST(r.GanaPareja1 AS nvarchar(10)) AS GanaPareja1, CAST(r.Resultado AS nvarchar(200)) AS Resultado,
        CAST(r.Verificado_Estado AS nvarchar(10)) AS VerificadoEstado, CAST(r.Verificado_Fecha AS datetime) AS VerificadoFecha,
        CAST(r.Verificado_Quien AS int) AS VerificadoQuien
        """;

    private const string ColumnasPartido = """
        CAST(p.Partido AS int) AS Partido,
        CAST(p.Equipo1_Lic1 AS int) AS Lic1Local, CAST(p.Equipo1_Lic2 AS int) AS Lic2Local,
        CAST(p.Equipo2_Lic1 AS int) AS Lic1Visitante, CAST(p.Equipo2_Lic2 AS int) AS Lic2Visitante,
        CAST(p.Set1_Equipo1 AS int) AS Set1Local, CAST(p.Set1_Equipo2 AS int) AS Set1Visitante,
        CAST(p.Set2_Equipo1 AS int) AS Set2Local, CAST(p.Set2_Equipo2 AS int) AS Set2Visitante,
        CAST(p.Set3_Equipo1 AS int) AS Set3Local, CAST(p.Set3_Equipo2 AS int) AS Set3Visitante,
        CAST(p.Obs_Equipo1 AS nvarchar(200)) AS ObsLocal, CAST(p.Obs_Equipo2 AS nvarchar(200)) AS ObsVisitante,
        CAST(p.GanaPareja1 AS int) AS GanaPareja1
        """;

    // Equipos de una eliminatoria: Cuadros ⋈ Equipos (por género, número, torneo y federación) ⋈ Torneos.
    private const string EquiposDeEliminatoria = """
        SELECT CAST(c.Avance AS int) AS Avance, CAST(c.Posicion AS int) AS Posicion, CAST(e.NumEquipo AS int) AS NumEquipo,
               CAST(e.Equipo AS nvarchar(200)) AS Equipo
        FROM SFEP_Torneos_Equipos AS e
        INNER JOIN SFEP_Torneos_Cuadros AS c
            ON e.NumEquipo = c.Pareja AND e.Genero = c.Genero AND e.Torneo = c.IdTorneo AND e.IdFederacion = c.IdFederacion
        INNER JOIN SFEP_Torneos AS t ON c.IdTorneo = t.IdTorneo AND c.IdFederacion = t.IdFederacion
        """;

    public async Task<int?> GrupoPorDefectoAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(l.IdCat AS int)
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Ligas AS l ON t.IdPrueba = l.IdPrueba
            WHERE t.IdPrueba = @Id AND l.Borrado = 'N' AND l.Visible = 'S'
            ORDER BY l.IdCat;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<int?> JornadaProximaAsync(int idPrueba, int idGrupo, DateTime ahora, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(j.Jornada AS int)
            FROM SFEP_Torneos_Ligas_Jornadas AS j
            WHERE j.IdPrueba = @Id AND j.Categoria = @Grupo AND j.FechaIni > @Ahora
            ORDER BY j.FechaIni, j.Jornada, j.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(
            sql, new { Id = idPrueba, Grupo = idGrupo, Ahora = ahora }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<CalendarioLigaFilas> CalendarioAsync(int idPrueba, int idGrupo, int jornada, CancellationToken ct)
    {
        const string sql = $"""
            SELECT TOP (1) Torneo FROM SFEP_Torneos WHERE IdPrueba = @Id;

            SELECT CAST(l.IdCat AS int) AS IdCat, l.Categoria, l.Genero, l.TipoCuadro, CAST(l.Fase AS int) AS Fase
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Ligas AS l ON t.IdPrueba = l.IdPrueba
            WHERE t.IdPrueba = @Id AND l.Borrado = 'N' AND l.Visible = 'S'
            ORDER BY l.Genero, l.Categoria, l.IdCat;

            SELECT CAST(c.Jornada AS int)
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdTorneo = c.IdTorneo AND t.IdFederacion = c.IdFederacion
            WHERE t.IdPrueba = @Id AND RTRIM(c.Categoria) = @Texto
            GROUP BY c.Jornada
            ORDER BY c.Jornada;

            SELECT CAST(c.Avance AS int)
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdFederacion = c.IdFederacion AND t.IdTorneo = c.IdTorneo
            WHERE c.Categoria = @Texto AND c.Jornada = @Jornada AND t.IdPrueba = @Id
            GROUP BY c.Avance
            ORDER BY c.Avance;

            {EquiposDeEliminatoria}
            WHERE c.Categoria = @Texto AND c.Jornada = @Jornada AND t.IdPrueba = @Id
            ORDER BY c.Avance, c.Posicion, c.Id;

            SELECT {ColumnasResultado}
            FROM SFEP_Torneos_Resultados AS r
            WHERE r.IdPrueba = @Id AND r.Categoria = @Texto
              AND r.Avance IN (SELECT c.Avance FROM SFEP_Torneos AS t
                               INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdFederacion = c.IdFederacion AND t.IdTorneo = c.IdTorneo
                               WHERE c.Categoria = @Texto AND c.Jornada = @Jornada AND t.IdPrueba = @Id)
            ORDER BY r.Avance, r.Id;

            SELECT CAST(h.Avance AS int) AS Avance, CAST(h.Dia AS datetime) AS Dia, CAST(h.opcion1 AS datetime) AS Opcion1,
                   CAST(h.opcion2 AS datetime) AS Opcion2
            FROM SFEP_Torneos_Horarios AS h
            WHERE h.IdPrueba = @Id AND h.Categoria = @Texto
              AND h.Avance IN (SELECT c.Avance FROM SFEP_Torneos AS t
                               INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdFederacion = c.IdFederacion AND t.IdTorneo = c.IdTorneo
                               WHERE c.Categoria = @Texto AND c.Jornada = @Jornada AND t.IdPrueba = @Id)
            ORDER BY h.Avance, h.Id;

            SELECT TOP (1) CAST(j.FechaIni AS datetime) AS FechaIni, CAST(j.FechaFin AS datetime) AS FechaFin
            FROM SFEP_Torneos_Ligas_Jornadas AS j
            WHERE j.Categoria = @Grupo AND j.Jornada = @Jornada
            ORDER BY j.Id;

            SELECT CAST(e.NumEquipo AS int) AS NumEquipo, CAST(e.Equipo AS nvarchar(200)) AS Equipo,
                   CAST(CASE WHEN EXISTS (
                       SELECT 1 FROM SFEP_Torneos AS t2
                       INNER JOIN SFEP_Torneos_Cuadros AS c ON t2.IdTorneo = c.IdTorneo AND t2.IdFederacion = c.IdFederacion
                       WHERE t2.IdPrueba = @Id AND c.Categoria = @Texto AND c.Jornada = @Jornada AND c.Pareja = e.NumEquipo)
                   THEN 1 ELSE 0 END AS bit) AS Juega
            FROM SFEP_Torneos_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON e.Torneo = t.IdTorneo AND e.IdFederacion = t.IdFederacion
            WHERE t.IdPrueba = @Id AND e.Categoria = @Grupo
            ORDER BY e.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Id = idPrueba, Grupo = idGrupo, Texto = Texto(idGrupo), Jornada = jornada }, cancellationToken: ct)).ConfigureAwait(false);
        var torneo = await lector.ReadSingleOrDefaultAsync<string?>().ConfigureAwait(false);
        var grupos = await lector.ReadAsync<FilaGrupo>().ConfigureAwait(false);
        var jornadas = await lector.ReadAsync<int?>().ConfigureAwait(false);
        var avances = await lector.ReadAsync<int>().ConfigureAwait(false);
        var equipos = await lector.ReadAsync<FilaEmparejamiento>().ConfigureAwait(false);
        var resultados = await lector.ReadAsync<FilaResultado>().ConfigureAwait(false);
        var horarios = await lector.ReadAsync<FilaHorario>().ConfigureAwait(false);
        var fechas = await lector.ReadSingleOrDefaultAsync<FilaFechasJornada>().ConfigureAwait(false);
        var equiposGrupo = await lector.ReadAsync<FilaEquipoJornada>().ConfigureAwait(false);
        return new CalendarioLigaFilas(
            torneo,
            [.. grupos.Select(g => new GrupoLigaFila(g.IdCat, g.Categoria, g.Genero, g.TipoCuadro, g.Fase))],
            [.. jornadas],
            [.. avances],
            [.. equipos.Select(e => e.AFila())],
            [.. resultados.Select(r => r.AFila())],
            [.. horarios.Select(h => new HorarioEliminatoriaFila(h.Avance, h.Dia, h.Opcion1, h.Opcion2))],
            fechas?.FechaIni,
            fechas?.FechaFin,
            [.. equiposGrupo.Select(e => new EquipoJornadaFila(e.NumEquipo, e.Equipo, e.Juega))]);
    }

    public async Task<IReadOnlyList<EmparejamientoLigaFila>> EquiposEliminatoriaAsync(int idPrueba, int jornada, int avance, string grupo, CancellationToken ct)
    {
        const string sql = $"""
            {EquiposDeEliminatoria}
            WHERE t.IdPrueba = @Id AND c.Jornada = @Jornada AND c.Avance = @Avance AND c.Categoria = @Texto
            ORDER BY c.Posicion, c.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaEmparejamiento>(new CommandDefinition(
            sql, new { Id = idPrueba, Jornada = jornada, Avance = avance, Texto = grupo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.AFila())];
    }

    public async Task<DetalleEliminatoriaFilas> DetalleEliminatoriaAsync(int idPrueba, int jornada, int avance, int idGrupo, CancellationToken ct)
    {
        // Los partidos, con el nombre de los cuatro jugadores: si una licencia no tiene ficha, el partido no sale (el ASP
        // hacía INNER JOIN con SFEP_Fichas); con fichas repetidas, la primera.
        const string sql = $"""
            SELECT TOP (1) CAST(l.Categoria AS nvarchar(100)) AS Categoria, CAST(l.PartidosElim AS int) AS PartidosElim
            FROM SFEP_Torneos_Ligas AS l WHERE l.IdCat = @Grupo;

            {EquiposDeEliminatoria}
            WHERE t.IdPrueba = @Id AND c.Jornada = @Jornada AND c.Avance = @Avance AND c.Categoria = @Texto
            ORDER BY c.Posicion, c.Id;

            SELECT TOP (1) {ColumnasResultado}
            FROM SFEP_Torneos_Resultados AS r
            WHERE r.IdPrueba = @Id AND r.Categoria = @Texto AND r.Avance = @Avance
            ORDER BY r.Id;

            SELECT {ColumnasPartido},
                   ISNULL(f1.Nombre, '') + ' ' + ISNULL(f1.Apellido1, '') AS Jugador1Local, ISNULL(f2.Nombre, '') + ' ' + ISNULL(f2.Apellido1, '') AS Jugador2Local,
                   ISNULL(f3.Nombre, '') + ' ' + ISNULL(f3.Apellido1, '') AS Jugador1Visitante, ISNULL(f4.Nombre, '') + ' ' + ISNULL(f4.Apellido1, '') AS Jugador2Visitante
            FROM SFEP_Torneos_ResultadosEquipos AS p
            CROSS APPLY (SELECT TOP (1) Nombre, Apellido1 FROM SFEP_Fichas WHERE LicenciaJugador = p.Equipo1_Lic1 ORDER BY IdFicha) AS f1
            CROSS APPLY (SELECT TOP (1) Nombre, Apellido1 FROM SFEP_Fichas WHERE LicenciaJugador = p.Equipo1_Lic2 ORDER BY IdFicha) AS f2
            CROSS APPLY (SELECT TOP (1) Nombre, Apellido1 FROM SFEP_Fichas WHERE LicenciaJugador = p.Equipo2_Lic1 ORDER BY IdFicha) AS f3
            CROSS APPLY (SELECT TOP (1) Nombre, Apellido1 FROM SFEP_Fichas WHERE LicenciaJugador = p.Equipo2_Lic2 ORDER BY IdFicha) AS f4
            WHERE p.IdPrueba = @Id AND p.Categoria = @Texto AND p.Cuadro = 'Liga' AND p.Avance = @Avance AND p.Partido BETWEEN 1 AND 6
            ORDER BY p.Partido, p.Id;

            SELECT TOP (1) CAST(h.Dia AS datetime)
            FROM SFEP_Torneos_Horarios AS h
            WHERE h.IdPrueba = @Id AND h.Categoria = @Texto AND h.Avance = @Avance
            ORDER BY h.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Id = idPrueba, Grupo = idGrupo, Texto = Texto(idGrupo), Jornada = jornada, Avance = avance }, cancellationToken: ct)).ConfigureAwait(false);
        var grupo = await lector.ReadSingleOrDefaultAsync<FilaGrupoEliminatoria>().ConfigureAwait(false);
        var equipos = await lector.ReadAsync<FilaEmparejamiento>().ConfigureAwait(false);
        var resultado = await lector.ReadSingleOrDefaultAsync<FilaResultado>().ConfigureAwait(false);
        var partidos = await lector.ReadAsync<FilaPartido>().ConfigureAwait(false);
        var dia = await lector.ReadSingleOrDefaultAsync<DateTime?>().ConfigureAwait(false);
        return new DetalleEliminatoriaFilas(
            grupo is not null, grupo?.Categoria, grupo?.PartidosElim,
            [.. equipos.Select(e => e.AFila())], resultado?.AFila(), [.. partidos.Select(p => p.AFila())], dia);
    }

    public async Task<ActaEliminatoriaFilas> ActaAsync(int idPrueba, int avance, int idGrupo, CancellationToken ct)
    {
        // El cuadro, sin jornada ni equipos (como el ASP); el nombre de cada equipo, de SFEP_Torneos_Equipos por su número.
        // Los partidos, sin Cuadro = 'Liga' y sin fichas (como el ASP).
        const string sql = $"""
            SELECT TOP (1) Torneo FROM SFEP_Torneos WHERE IdPrueba = @Id;

            SELECT TOP (1) CAST(l.Categoria AS nvarchar(100)) AS Categoria, CAST(l.PartidosElim AS int) AS PartidosElim
            FROM SFEP_Torneos_Ligas AS l WHERE l.IdCat = @Grupo;

            SELECT CAST(c.Avance AS int) AS Avance, CAST(c.Posicion AS int) AS Posicion, CAST(c.Pareja AS int) AS NumEquipo,
                   (SELECT TOP (1) CAST(e.Equipo AS nvarchar(200))
                    FROM SFEP_Torneos AS t2
                    INNER JOIN SFEP_Torneos_Equipos AS e ON t2.IdTorneo = e.Torneo AND t2.IdFederacion = e.IdFederacion
                    WHERE t2.IdPrueba = @Id AND e.NumEquipo = c.Pareja
                    ORDER BY e.Id) AS Equipo
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdTorneo = c.IdTorneo AND t.IdFederacion = c.IdFederacion
            WHERE t.IdPrueba = @Id AND c.Categoria = @Texto AND c.Avance = @Avance AND c.Pareja IS NOT NULL
            ORDER BY c.Posicion, c.Id;

            SELECT TOP (1) {ColumnasResultado}
            FROM SFEP_Torneos_Resultados AS r
            WHERE r.IdPrueba = @Id AND r.Avance = @Avance AND r.Categoria = @Texto
            ORDER BY r.Id;

            SELECT {ColumnasPartido}
            FROM SFEP_Torneos_ResultadosEquipos AS p
            WHERE p.IdPrueba = @Id AND p.Categoria = @Texto AND p.Avance = @Avance AND p.Partido BETWEEN 1 AND 6
            ORDER BY p.Partido, p.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Id = idPrueba, Grupo = idGrupo, Texto = Texto(idGrupo), Avance = avance }, cancellationToken: ct)).ConfigureAwait(false);
        var torneo = await lector.ReadSingleOrDefaultAsync<string?>().ConfigureAwait(false);
        var grupo = await lector.ReadSingleOrDefaultAsync<FilaGrupoEliminatoria>().ConfigureAwait(false);
        var cuadro = (await lector.ReadAsync<FilaEmparejamiento>().ConfigureAwait(false)).ToList();
        var resultado = await lector.ReadSingleOrDefaultAsync<FilaResultado>().ConfigureAwait(false);
        var partidos = await lector.ReadAsync<FilaPartido>().ConfigureAwait(false);

        // Posicion 1 → local; cualquier otra → visitante (gana la última, como el ASP).
        var local = cuadro.LastOrDefault(c => c.Posicion == 1);
        var visitante = cuadro.LastOrDefault(c => c.Posicion != 1);
        return new ActaEliminatoriaFilas(
            torneo, grupo?.Categoria, grupo?.PartidosElim,
            local?.NumEquipo, local?.Equipo, visitante?.NumEquipo, visitante?.Equipo,
            resultado?.AFila(), [.. partidos.Select(p => p.AFila())]);
    }

    private static string Texto(int idGrupo) => idGrupo.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private sealed class FilaGrupo
    {
        public int IdCat { get; set; }
        public string? Categoria { get; set; }
        public string? Genero { get; set; }
        public string? TipoCuadro { get; set; }
        public int? Fase { get; set; }
    }

    private sealed class FilaGrupoEliminatoria
    {
        public string? Categoria { get; set; }
        public int? PartidosElim { get; set; }
    }

    private sealed class FilaEmparejamiento
    {
        public int Avance { get; set; }
        public int? Posicion { get; set; }
        public int NumEquipo { get; set; }
        public string? Equipo { get; set; }

        public EmparejamientoLigaFila AFila() => new(Avance, Posicion, NumEquipo, Equipo);
    }

    private sealed class FilaResultado
    {
        public int Avance { get; set; }
        public int? PartidosEquipo1 { get; set; }
        public int? PartidosEquipo2 { get; set; }
        public string? GanaPareja1 { get; set; }
        public string? Resultado { get; set; }
        public string? VerificadoEstado { get; set; }
        public DateTime? VerificadoFecha { get; set; }
        public int? VerificadoQuien { get; set; }

        public ResultadoEliminatoriaFila AFila() =>
            new(Avance, PartidosEquipo1, PartidosEquipo2, GanaPareja1, Resultado, VerificadoEstado, VerificadoFecha, VerificadoQuien);
    }

    private sealed class FilaHorario
    {
        public int Avance { get; set; }
        public DateTime? Dia { get; set; }
        public DateTime? Opcion1 { get; set; }
        public DateTime? Opcion2 { get; set; }
    }

    private sealed class FilaFechasJornada
    {
        public DateTime? FechaIni { get; set; }
        public DateTime? FechaFin { get; set; }
    }

    private sealed class FilaEquipoJornada
    {
        public int NumEquipo { get; set; }
        public string? Equipo { get; set; }
        public bool Juega { get; set; }
    }

    private sealed class FilaPartido
    {
        public int Partido { get; set; }
        public int? Lic1Local { get; set; }
        public int? Lic2Local { get; set; }
        public int? Lic1Visitante { get; set; }
        public int? Lic2Visitante { get; set; }
        public int? Set1Local { get; set; }
        public int? Set1Visitante { get; set; }
        public int? Set2Local { get; set; }
        public int? Set2Visitante { get; set; }
        public int? Set3Local { get; set; }
        public int? Set3Visitante { get; set; }
        public string? ObsLocal { get; set; }
        public string? ObsVisitante { get; set; }
        public int? GanaPareja1 { get; set; }
        public string? Jugador1Local { get; set; }
        public string? Jugador2Local { get; set; }
        public string? Jugador1Visitante { get; set; }
        public string? Jugador2Visitante { get; set; }

        public PartidoEliminatoriaFila AFila() => new(
            Partido, Lic1Local, Lic2Local, Lic1Visitante, Lic2Visitante, Set1Local, Set1Visitante, Set2Local, Set2Visitante,
            Set3Local, Set3Visitante, ObsLocal, ObsVisitante, GanaPareja1, Jugador1Local, Jugador2Local, Jugador1Visitante, Jugador2Visitante);
    }
}
