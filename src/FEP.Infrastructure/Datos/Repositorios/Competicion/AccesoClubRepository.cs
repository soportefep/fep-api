using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Zona del club en un torneo por equipos. Origen: Camp_Equipos_Nuevo.asp (la clave <c>CodigoAcceso</c> de
/// <c>SFEP_TorneosEquipos_Acesso</c>) y Camp_Equipos_Equipo.asp (los equipos con su <c>idacceso</c>). Lectura tolerante (sin
/// TRY_CONVERT: la BD está en compatibilidad 100) y todo con parámetros. Nunca se leen los datos del responsable, el pago
/// ni los documentos de la preinscripción, ni el contacto del capitán/a.
/// </summary>
internal sealed class AccesoClubRepository(IDbConnectionFactory conexiones) : IAccesoClubRepository
{
    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    private static string Texto(string columna) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar(30))))";

    public async Task<PreinscripcionesTorneo?> PreinscripcionesAsync(int idTorneo, CancellationToken ct)
    {
        const string sql = """
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT CAST(t.Torneo AS nvarchar(400)) AS Torneo, CAST(t.Visible AS nvarchar(10)) AS Visible,
                   (CASE WHEN ISDATE(CAST(t.FechaInicio AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInicio, 103) END) AS FechaInicio,
                   (CASE WHEN ISDATE(CAST(t.FechaInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInscripcion, 103) END) AS FinInscripcion
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';

            SELECT a.IdAcceso, CAST(a.NombreClub AS nvarchar(300)) AS Club, LTRIM(RTRIM(CAST(a.CodigoAcceso AS nvarchar(100)))) AS Clave
            FROM SFEP_TorneosEquipos_Acesso AS a
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = a.IdPrueba
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N' AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        var t = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var clubes = (await lector.ReadAsync<FilaClub>().ConfigureAwait(false)).Select(c => new PreinscripcionClubFila(c.IdAcceso, c.Club, c.Clave)).ToList();
        return t is null ? null : new(t.Torneo, t.Visible, t.FechaInicio, t.FinInscripcion, clubes);
    }

    public async Task<IReadOnlyList<InscripcionEquipoFila>> EquiposAsync(int idTorneo, int idAcceso, CancellationToken ct)
    {
        // De quién es cada equipo: del club de la preinscripción (o de su federación; en los provinciales, donde una federación
        // tiene varias, de quien la hizo). No vale idacceso: la web actual guarda en él el número del intento de acceso
        // (SFEP_Inscripciones_Equipos_Accesos), que puede coincidir con la preinscripción de otro club. Solo en los de empresas,
        // que comparten club, se guarda ahí la preinscripción. Los clubes escritos a mano («no lo encuentro») también comparten
        // código: cada uno ve solo los equipos que creó su responsable.
        var sql = $"""
            SET NOCOUNT ON;
            SELECT e.IdEquipo AS Id, CAST(e.Genero AS nvarchar(10)) AS Genero, CAST(e.NombreEquipo AS nvarchar(200)) AS NombreEquipo,
                   CAST(c.Club AS nvarchar(300)) AS Club, CAST(fe.Federacion AS nvarchar(200)) AS Federacion,
                   {Entero("e.NumEquipo")} AS NumEquipo, CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos,
                   CAST(e.Capitan AS nvarchar(300)) AS Capitan,
                   CAST(CASE WHEN LTRIM(RTRIM(CAST(e.Grupo2 AS nvarchar(60)))) <> '' THEN 1 ELSE 0 END AS bit) AS Copa
            INTO #Equipos
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = e.Equipo
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Equipo")}
            INNER JOIN SFEP_TorneosEquipos_Acesso AS a ON a.IdAcceso = @Acceso AND a.IdPrueba = e.IdPrueba
            WHERE e.IdPrueba = @Torneo AND e.Borrado = 'N' AND t.Borrado = 'N'
              AND ((t.Empresas = 'S' AND {Entero("e.idacceso")} = @Acceso)
                   -- La Copa: sus equipos son de la federación que los creó (Grupo2), y solo los ve ella.
                   OR (COALESCE(t.Empresas, 'N') <> 'S' AND COALESCE({Texto("e.Grupo2")}, N'') <> N'' AND {Entero("e.Grupo2")} = a.IdFederacion
                       AND COALESCE({Texto("a.IdClub")}, N'') IN (N'', N'0'))
                   OR (COALESCE(t.Empresas, 'N') <> 'S' AND t.ClaseEquipos = 'CLUBES' AND e.Equipo = a.IdClub
                       AND (a.IdClub <> '{PreinscripcionClub.ClubNoEsta}' OR {Texto("e.Quien")} = {Texto("a.DNI")}))
                   OR (COALESCE(t.Empresas, 'N') <> 'S' AND COALESCE(t.ClaseEquipos, '') <> 'CLUBES' AND {Entero("e.Equipo")} = a.IdFederacion
                       AND (t.ClaseEquipos = 'AUTONOMICA' OR {Texto("e.Quien")} = {Texto("a.DNI")})));

            SELECT * FROM #Equipos ORDER BY COALESCE(NumEquipo, 2147483647), Id;

            SELECT j.IdEquipo, LTRIM(RTRIM(COALESCE(CAST(j.Nombre AS nvarchar(200)), N'') + N' ' + COALESCE(CAST(j.Apellido1 AS nvarchar(200)), N'')
                   + N' ' + COALESCE(CAST(j.Apellido2 AS nvarchar(200)), N''))) AS Jugador
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN #Equipos AS e ON e.Id = j.IdEquipo
            WHERE j.Borrado = 'N'
            ORDER BY j.IdTJ;

            DROP TABLE #Equipos;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(
            new CommandDefinition(sql, new { Torneo = idTorneo, Acceso = idAcceso }, cancellationToken: ct)).ConfigureAwait(false);
        var equipos = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).ToList();
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false)).ToLookup(j => j.IdEquipo);
        return [.. equipos.Select(f => new InscripcionEquipoFila(
            f.Id, idTorneo, null, null, null, null, f.Genero, f.NombreEquipo, f.Club, f.Federacion, f.NumEquipo, f.ClaseEquipos,
            f.Capitan, f.Copa, [.. jugadores[f.Id].Select(j => j.Jugador).OfType<string>()]))];
    }

    private sealed class FilaEquipo
    {
        public int Id { get; set; }
        public string? Genero { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? NumEquipo { get; set; }
        public string? ClaseEquipos { get; set; }
        public string? Capitan { get; set; }
        public bool Copa { get; set; }
    }

    private sealed class FilaTorneo
    {
        public string? Torneo { get; set; }
        public string? Visible { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FinInscripcion { get; set; }
    }

    private sealed class FilaClub
    {
        public int IdAcceso { get; set; }
        public string? Club { get; set; }
        public string? Clave { get; set; }
    }

    private sealed class FilaJugador
    {
        public int IdEquipo { get; set; }
        public string? Jugador { get; set; }
    }
}
