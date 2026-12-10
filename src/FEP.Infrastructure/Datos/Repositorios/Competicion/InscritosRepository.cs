using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Inscritos, Listado_Inscritos (Listado_Insc), Listado_Eliminados y Coach_Autorizados de la API antigua (ver
/// docs/api-antigua/competicion-cuadros.md). Mismos filtros y orden con parámetros; la federación de cada jugador, que el
/// ASP consultaba por fila, con OUTER APPLY. Puntos y Sunpad se leen tolerando texto (conversión tolerante / nvarchar).
/// </summary>
internal sealed class InscritosRepository(IDbConnectionFactory conexiones) : IInscritosRepository
{
    // Abreviatura de la federación de la licencia del último año del jugador (como el ASP, con JugadorUltimoAno).
    private static string Federacion(string licencia) => $"""
        (SELECT TOP (1) f.Abreviatura
         FROM JugadorUltimoAno AS u
         INNER JOIN SFEP_Licencia AS l ON l.Tipo = u.Tipo AND l.[Año] = u.Ano AND u.LicenciaJugador = l.IdLicencia
         INNER JOIN SFEP_Federaciones AS f ON l.Federacion = f.IdFederacion
         WHERE u.LicenciaJugador = {licencia})
        """;

    private static readonly string Columnas = $"""
        CAST(i.IdInsc AS int) AS IdInsc, i.FechaInscripcion, i.ModFecha, i.Genero, i.Categoria, i.Aleatorio,
        i.Wilcard_CS AS Wildcard,
        (CASE WHEN REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) END) AS PtPareja, (CASE WHEN REPLACE(LTRIM(RTRIM(CAST(i.PtJug1 AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtJug1 AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtJug1 AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtJug1 AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(i.PtJug1 AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(i.PtJug1 AS nvarchar(60)))), ',', '.')) END) AS PtJug1,
        (CASE WHEN REPLACE(LTRIM(RTRIM(CAST(i.PtJug2 AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtJug2 AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtJug2 AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtJug2 AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(i.PtJug2 AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(i.PtJug2 AS nvarchar(60)))), ',', '.')) END) AS PtJug2,
        CAST(i.Jug1_Licencia AS int) AS Jug1Licencia, i.Jug1_Nombre AS Jug1Nombre, i.Jug1_Apellido1 AS Jug1Apellido1,
        i.Jug1_DNI AS Jug1Dni, i.Jug1_Telf AS Jug1Telf, i.Jug1_Email AS Jug1Email, CAST(i.Jug1_FechaNac AS nvarchar(30)) AS Jug1FechaNac,
        {Federacion("i.Jug1_Licencia")} AS Jug1Fed,
        CAST(i.Jug2_Licencia AS int) AS Jug2Licencia, i.Jug2_Nombre AS Jug2Nombre, i.Jug2_Apellido1 AS Jug2Apellido1,
        i.Jug2_DNI AS Jug2Dni, i.Jug2_Telf AS Jug2Telf, i.Jug2_Email AS Jug2Email, CAST(i.Jug2_FechaNac AS nvarchar(30)) AS Jug2FechaNac,
        {Federacion("i.Jug2_Licencia")} AS Jug2Fed,
        CAST(i.idSunpadJug1 AS nvarchar(30)) AS IdSunpadJug1, CAST(i.SunpadJug1 AS nvarchar(30)) AS SunpadJug1,
        CAST(i.idSunpadJug2 AS nvarchar(30)) AS IdSunpadJug2, CAST(i.SunpadJug2 AS nvarchar(30)) AS SunpadJug2,
        CAST(i.IDTPV AS nvarchar(50)) AS IdTpv, CAST(i.PagoTPV AS nvarchar(10)) AS PagoTpv
        """;

    public async Task<(bool Existe, DateTime? FechaInscripcion, int? Anio)> TorneoAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = "SELECT TOP (1) CAST(1 AS bit) AS Existe, FechaInscripcion, CAST([Año] AS int) AS Anio FROM SFEP_Torneos WHERE IdPrueba = @Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaTorneo>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? (false, null, null) : (true, fila.FechaInscripcion, fila.Anio);
    }

    public Task<IReadOnlyList<InscripcionFila>> InscritosAsync(int idPrueba, string? genero, string? categoria, int? catLiga, CancellationToken ct) =>
        ConsultaAsync($"""
            SELECT {Columnas}
            FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Id AND i.Borrado = 'N'
              AND ((@CatLiga IS NULL AND i.Genero = @Genero AND i.Categoria = @Categoria) OR i.CatLiga = @CatLiga)
            ORDER BY (CASE WHEN REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) END) DESC, i.IdInsc;
            """, new { Id = idPrueba, Genero = genero, Categoria = categoria, CatLiga = catLiga }, ct);

    public Task<IReadOnlyList<InscripcionFila>> ListadoAsync(int idPrueba, string? categoria, string? genero, OrdenListadoInscritos orden, CancellationToken ct)
    {
        var sinFiltros = orden == OrdenListadoInscritos.SinFiltros;
        var ordenSql = orden switch
        {
            OrdenListadoInscritos.CategoriaGeneroPuntos => "i.Categoria, i.Genero, (CASE WHEN REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) END) DESC, i.IdInsc",
            OrdenListadoInscritos.Puntos => "(CASE WHEN REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(i.PtPareja AS nvarchar(60)))), ',', '.')) END) DESC, i.IdInsc",
            _ => "i.IdInsc",
        };
        return ConsultaAsync($"""
            SELECT {Columnas}
            FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Id AND i.Borrado = 'N'
              AND (@Categoria IS NULL OR i.Categoria = @Categoria) AND (@Genero IS NULL OR i.Genero = @Genero)
            ORDER BY {ordenSql};
            """, new { Id = idPrueba, Categoria = sinFiltros ? null : categoria, Genero = sinFiltros ? null : genero }, ct);
    }

    public Task<IReadOnlyList<InscripcionFila>> SorteoAsync(int idPrueba, CancellationToken ct) =>
        // Con «SorteoPrevias.*» delante, el ASP leía del sorteo el id, el género, la categoría, el código y la wildcard.
        ConsultaAsync($"""
            SELECT {Columnas.Replace("CAST(i.IdInsc AS int) AS IdInsc", "CAST(s.IdInsc AS int) AS IdInsc", StringComparison.Ordinal)
                            .Replace("i.Genero, i.Categoria, i.Aleatorio,", "s.Genero, s.Categoria, s.Aleatorio,", StringComparison.Ordinal)
                            .Replace("i.Wilcard_CS AS Wildcard", "s.Wildcard AS Wildcard", StringComparison.Ordinal)}
            FROM SFEP_Torneos_SorteoPrevias AS s
            INNER JOIN SFEP_Inscripciones AS i ON s.IdInsc = i.IdInsc
            WHERE s.IdTorneo = @Id
            ORDER BY s.Genero, s.Categoria, s.Posicion, s.IdInsc;
            """, new { Id = idPrueba }, ct);

    public Task<IReadOnlyList<InscripcionFila>> EliminadasAsync(int idPrueba, CancellationToken ct) =>
        ConsultaAsync($"""
            SELECT {Columnas}
            FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Id AND i.Borrado = 'S'
            ORDER BY i.FechaInscripcion DESC, i.IdInsc DESC;
            """, new { Id = idPrueba }, ct);

    public async Task<IReadOnlyList<CoachFila>> CoachesAsync(int idPrueba, int? anio, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(l.IdLicencia AS int) AS IdLicencia, fi.NombreCompleto
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Licencia AS l ON i.Coach = l.IdLicencia
            INNER JOIN SFEP_Fichas AS fi ON l.IdFicha = fi.IdFicha
            WHERE i.IdPrueba = @Id AND i.Coach <> 0 AND l.Tipo = 'T' AND l.[Año] = @Anio AND l.Tramitado = 'S'
            GROUP BY fi.NombreCompleto, l.IdLicencia
            ORDER BY l.IdLicencia, fi.NombreCompleto;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCoach>(new CommandDefinition(sql, new { Id = idPrueba, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CoachFila(f.IdLicencia, f.NombreCompleto))];
    }

    private async Task<IReadOnlyList<InscripcionFila>> ConsultaAsync(string sql, object parametros, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaInscripcion>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new InscripcionFila(
            f.IdInsc, f.FechaInscripcion, f.ModFecha, f.Genero, f.Categoria, f.Aleatorio, f.Wildcard, f.PtPareja, f.PtJug1, f.PtJug2,
            f.Jug1Licencia, f.Jug1Nombre, f.Jug1Apellido1, f.Jug1Dni, f.Jug1Telf, f.Jug1Email, f.Jug1FechaNac, f.Jug1Fed,
            f.Jug2Licencia, f.Jug2Nombre, f.Jug2Apellido1, f.Jug2Dni, f.Jug2Telf, f.Jug2Email, f.Jug2FechaNac, f.Jug2Fed,
            f.IdSunpadJug1, f.SunpadJug1, f.IdSunpadJug2, f.SunpadJug2, f.IdTpv, f.PagoTpv))];
    }

    private sealed class FilaTorneo
    {
        public bool Existe { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public int? Anio { get; set; }
    }

    private sealed class FilaCoach
    {
        public int IdLicencia { get; set; }
        public string? NombreCompleto { get; set; }
    }

    private sealed class FilaInscripcion
    {
        public int IdInsc { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public DateTime? ModFecha { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Aleatorio { get; set; }
        public string? Wildcard { get; set; }
        public decimal? PtPareja { get; set; }
        public decimal? PtJug1 { get; set; }
        public decimal? PtJug2 { get; set; }
        public int? Jug1Licencia { get; set; }
        public string? Jug1Nombre { get; set; }
        public string? Jug1Apellido1 { get; set; }
        public string? Jug1Dni { get; set; }
        public string? Jug1Telf { get; set; }
        public string? Jug1Email { get; set; }
        public string? Jug1FechaNac { get; set; }
        public string? Jug1Fed { get; set; }
        public int? Jug2Licencia { get; set; }
        public string? Jug2Nombre { get; set; }
        public string? Jug2Apellido1 { get; set; }
        public string? Jug2Dni { get; set; }
        public string? Jug2Telf { get; set; }
        public string? Jug2Email { get; set; }
        public string? Jug2FechaNac { get; set; }
        public string? Jug2Fed { get; set; }
        public string? IdSunpadJug1 { get; set; }
        public string? SunpadJug1 { get; set; }
        public string? IdSunpadJug2 { get; set; }
        public string? SunpadJug2 { get; set; }
        public string? IdTpv { get; set; }
        public string? PagoTpv { get; set; }
    }
}
