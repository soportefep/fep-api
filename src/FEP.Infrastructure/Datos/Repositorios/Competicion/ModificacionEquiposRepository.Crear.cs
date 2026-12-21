using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Crear un equipo. Origen: Camp_Equipos_Equipo.asp (lectura) y Camp_Equipos_Equipo_Intro.asp con <c>accion=crear</c>. El
/// equipo se inserta vacío y lo demás (capitán/a, técnicos, jugadores, puntos, numeración e historial) se guarda igual que al
/// modificarlo, todo en la misma transacción.
/// </summary>
internal sealed partial class ModificacionEquiposRepository : ICreacionEquiposRepository
{
    /// <summary>Ligas que en el ASP tienen su propio formulario (Camp_Equipos_Ligas_Nuevo.asp).</summary>
    private const string TorneosLiga = "20200, 21449";

    /// <summary>
    /// Los equipos no eliminados del club (o la federación) de la preinscripción <c>@Acceso</c>, con el mismo criterio que
    /// «Equipos de mi club» (<see cref="AccesoClubRepository"/>): <c>idacceso</c> no vale, la web actual guarda otra cosa en él.
    /// </summary>
    private static readonly string DelClub = $"""
        FROM SFEP_Inscripciones_Equipos AS e
        INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
        INNER JOIN SFEP_TorneosEquipos_Acesso AS a ON a.IdAcceso = @Acceso AND a.IdPrueba = e.IdPrueba
        WHERE e.IdPrueba = @Torneo AND e.Borrado = 'N'
          AND ((t.ClaseEquipos = 'CLUBES' AND e.Equipo = a.IdClub
                AND (a.IdClub <> '{PreinscripcionClub.ClubNoEsta}' OR {Texto("e.Quien", 30)} = {Texto("a.DNI", 30)}))
               OR (COALESCE(t.ClaseEquipos, '') <> 'CLUBES' AND {Entero("e.Equipo")} = a.IdFederacion
                   AND (t.ClaseEquipos = 'AUTONOMICA' OR {Texto("e.Quien", 30)} = {Texto("a.DNI", 30)})))
        """;

    /// <summary>La Copa (<c>t</c>): por el circuito COPA o, en las de antes, por su número (<see cref="TorneosCopa"/>).</summary>
    private static readonly string EsCopa = $"t.IdPrueba IN ({TorneosCopa.Numeros}) OR {Texto("t.Circuito", 60)} = N'COPA'";

    /// <summary>Si la gestión ya ha mandado la clave (pone la fecha del envío en <c>MandadoMail</c>).</summary>
    private static string Enviada(string a) => $"COALESCE({Texto(a + ".MandadoMail", 60)}, N'') NOT IN (N'', N'N')";

    public async Task<TorneoEquipoNuevoFila?> TorneoAsync(int idTorneo, int idAcceso, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT TOP (1) CAST(t.Torneo AS nvarchar(400)) AS Torneo, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos,
                   CAST(CASE WHEN {EsCopa} THEN 1 ELSE 0 END AS bit) AS Copa,
                   CAST(CASE WHEN t.IdPrueba IN ({TorneosLiga}) THEN 1 ELSE 0 END AS bit) AS OtroProceso,
                   CAST(CASE WHEN {Silla} THEN 1 ELSE 0 END AS bit) AS Silla,
                   {Texto("t.ModalidadTorneo", 100)} AS Modalidad,
                   CAST(t.Empresas AS nvarchar(10)) AS Empresas, CAST(t.TecnicoCapitan AS nvarchar(10)) AS TecnicoCapitan,
                   CASE WHEN t.ClaseEquipos = 'CLUBES' AND NOT ({EsCopa}) THEN {Texto("a.IdClub", 20)} ELSE {Texto("a.IdFederacion", 20)} END AS Equipo,   -- en la Copa, la federación: el club lo elige ella
                   COALESCE(CAST(c.Club AS nvarchar(300)), CAST(a.NombreClub AS nvarchar(300))) AS Club,
                   CAST(fe.Federacion AS nvarchar(200)) AS Federacion, {Entero("fe.Comunidad")} AS ComunidadFederacion,
                   {Texto("a.DNI", 30)} AS DniResponsable, CAST(a.Email AS nvarchar(300)) AS EmailResponsable,
                   CAST(CASE WHEN {Enviada("a")} THEN 1 ELSE 0 END AS bit) AS ClaveEnviada
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_TorneosEquipos_Acesso AS a ON a.IdPrueba = t.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = a.IdClub AND c.IdClub <> '{PreinscripcionClub.ClubNoEsta}'   -- ese no es un club: vale el nombre escrito
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("a.IdFederacion")}
            WHERE t.IdPrueba = @Torneo AND t.Borrado = 'N' AND a.IdAcceso = @Acceso AND a.Borrado = 'N';

            SELECT {Texto("d.Genero", 10)} AS Genero, {Entero("d.NumJugMin")} AS NumJugMin, {Entero("d.NumJugMax")} AS NumJugMax,
                   {Entero("d.NumJugadoresPuntuan")} AS NumJugadoresPuntuan, {Entero("d.AnoMin")} AS AnoMin, {Entero("d.AnoMax")} AS AnoMax,
                   CAST(d.Comunitarios AS nvarchar(10)) AS Comunitarios, CAST(d.Residentes AS nvarchar(10)) AS Residentes,
                   CAST(d.Extranjeros AS nvarchar(10)) AS Extranjeros
            FROM SFEP_Torneos_Desglose AS d
            WHERE d.IdPrueba = @Torneo AND d.Borrado = 'N' AND d.Visible = 'S';

            -- Lo que preinscribió el club, sumando todas sus solicitudes con la clave enviada.
            SELECT COALESCE({Entero("x.EquiposMasc")}, 0) AS M, COALESCE({Entero("x.EquiposFem")}, 0) AS F, COALESCE({Entero("x.EquiposMix")}, 0) AS X
            FROM SFEP_TorneosEquipos_Acesso AS x
            INNER JOIN SFEP_TorneosEquipos_Acesso AS a ON a.IdAcceso = @Acceso AND a.IdPrueba = x.IdPrueba
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = x.IdPrueba
            WHERE x.IdPrueba = @Torneo AND x.Borrado = 'N' AND {Enviada("x")}
              AND (x.IdAcceso = a.IdAcceso
                   OR (t.ClaseEquipos = 'CLUBES' AND x.IdClub = a.IdClub
                       AND (a.IdClub <> '{PreinscripcionClub.ClubNoEsta}' OR {Texto("x.DNI", 30)} = {Texto("a.DNI", 30)}))
                   OR (COALESCE(t.ClaseEquipos, '') <> 'CLUBES' AND x.IdFederacion = a.IdFederacion
                       AND (t.ClaseEquipos = 'AUTONOMICA' OR {Texto("x.DNI", 30)} = {Texto("a.DNI", 30)})));

            SELECT {Texto("e.Genero", 10)} AS Genero, COUNT(*) AS Equipos {DelClub} GROUP BY {Texto("e.Genero", 10)};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(
            new CommandDefinition(sql, new { Torneo = idTorneo, Acceso = idAcceso }, cancellationToken: ct)).ConfigureAwait(false);
        var f = (await lector.ReadAsync<FilaTorneoNuevo>().ConfigureAwait(false)).FirstOrDefault();
        var desglose = (await lector.ReadAsync<FilaDesgloseGenero>().ConfigureAwait(false)).ToList();
        var solicitudes = (await lector.ReadAsync<FilaSolicitud>().ConfigureAwait(false)).ToList();
        var creados = (await lector.ReadAsync<FilaCreados>().ConfigureAwait(false)).ToList();
        int Creados(string g) => creados.Where(c => string.Equals(c.Genero, g, StringComparison.OrdinalIgnoreCase)).Sum(c => c.Equipos);
        // Las que da de alta la gestión pueden no decir cuántos equipos: entonces no hay límite. En la Copa tampoco, como el ASP.
        CupoGeneroFila[]? cupos = f?.Copa == true || solicitudes.Count == 0 || solicitudes.Any(s => s.M + s.F + s.X == 0) ? null
            : [new("M", solicitudes.Sum(s => s.M), Creados("M")), new("F", solicitudes.Sum(s => s.F), Creados("F")), new("X", solicitudes.Sum(s => s.X), Creados("X"))];
        return f is null ? null : new(
            f.Torneo, f.FinInscripcion, f.ClaseEquipos, f.Copa, f.OtroProceso, f.Empresas, f.TecnicoCapitan, f.Equipo, f.Club, f.Federacion,
            f.ComunidadFederacion, f.DniResponsable, f.EmailResponsable,
            [.. desglose.Select(d => new DesgloseGeneroFila(d.Genero, new(d.NumJugMin, d.NumJugMax, d.NumJugadoresPuntuan, d.AnoMin, d.AnoMax, d.Comunitarios, d.Residentes, d.Extranjeros)))],
            cupos, f.ClaveEnviada, f.Silla, f.Modalidad);
    }

    public async Task<EquipoCreadoFila?> CrearAsync(EquipoNuevo equipo, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(equipo);
        var g = equipo.Datos;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);

        // De uno en uno por torneo, para que dos envíos a la vez no metan al mismo jugador/a en dos equipos.
        await conexion.ExecuteAsync(new CommandDefinition("""
            DECLARE @r int;
            EXEC @r = sp_getapplock @Resource = @Recurso, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @r < 0 RAISERROR('No se ha podido reservar la inscripción de equipos.', 16, 1);
            """, new { Recurso = string.Create(CultureInfo.InvariantCulture, $"fep-equipo-nuevo-{g.IdTorneo}") }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (g.Nuevos.Count > 0 && await conexion.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdEquipo = j.IdEquipo
            WHERE e.IdPrueba = @Torneo AND e.Borrado = 'N' AND j.Borrado = 'N' AND j.NumLicencia IN @Licencias;
            """, new { Torneo = g.IdTorneo, Licencias = g.Nuevos.Select(n => n.Licencia).ToArray() }, tx, cancellationToken: ct)).ConfigureAwait(false) > 0)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return null;
        }

        if (equipo.Maximo is { } maximo && await conexion.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {DelClub} AND {Texto("e.Genero", 10)} = @Genero;",
            new { Torneo = g.IdTorneo, Acceso = g.IdAcceso ?? 0, Genero = g.Genero ?? string.Empty }, tx, cancellationToken: ct)).ConfigureAwait(false) >= maximo)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return null;
        }

        // El número del equipo lo pone la base de datos: se busca por un código provisional, que después se cambia por el suyo.
        var provisional = "N" + Guid.NewGuid().ToString("N")[..15];
        var id = await conexion.ExecuteScalarAsync<int>(new CommandDefinition("""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            INSERT INTO SFEP_Inscripciones_Equipos (IdPrueba, Equipo, FechaInsc, Quien, Borrado, Genero, Idacceso, NumEquipo, PuntosInicio, Aleatorio)
            VALUES (@Torneo, @Equipo, @Fecha, @Quien, 'N', @Genero, @Acceso, 0, 0, @Provisional);
            SELECT IdEquipo FROM SFEP_Inscripciones_Equipos WHERE IdPrueba = @Torneo AND Aleatorio = @Provisional;
            """, new
        {
            Torneo = g.IdTorneo, Equipo = g.Equipo ?? string.Empty, Fecha = g.Ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture),
            Quien = equipo.DniResponsable ?? string.Empty, Genero = g.Genero ?? string.Empty, Acceso = g.IdAcceso ?? 0, Provisional = provisional,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        var codigo = CreacionEquipo.Codigo(id, g.Genero, equipo.Aleatorio);
        await conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE SFEP_Inscripciones_Equipos SET Aleatorio = @Codigo WHERE IdEquipo = @Id;", new { Codigo = codigo, Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (id <= 0 || !await GuardarAsync(conexion, tx, g with { Id = id }, ct).ConfigureAwait(false))
        {
            throw new InvalidOperationException("El equipo no se ha podido crear.");   // sin Commit: no queda nada a medias
        }

        var numero = await conexion.ExecuteScalarAsync<int?>(new CommandDefinition(
            $"SELECT {Entero("NumEquipo")} FROM SFEP_Inscripciones_Equipos WHERE IdEquipo = @Id;", new { Id = id }, tx, cancellationToken: ct)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return new(id, codigo, numero);
    }

    private sealed class FilaTorneoNuevo
    {
        public string? Torneo { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? ClaseEquipos { get; set; }
        public bool Copa { get; set; }
        public bool OtroProceso { get; set; }
        public bool Silla { get; set; }
        public string? Empresas { get; set; }
        public string? TecnicoCapitan { get; set; }
        public string? Equipo { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? ComunidadFederacion { get; set; }
        public string? DniResponsable { get; set; }
        public string? EmailResponsable { get; set; }
        public bool ClaveEnviada { get; set; }

        public string? Modalidad { get; set; }
    }

    private sealed class FilaSolicitud
    {
        public int M { get; set; }
        public int F { get; set; }
        public int X { get; set; }
    }

    private sealed class FilaCreados
    {
        public string? Genero { get; set; }
        public int Equipos { get; set; }
    }

    private sealed class FilaDesgloseGenero
    {
        public string? Genero { get; set; }
        public int? NumJugMin { get; set; }
        public int? NumJugMax { get; set; }
        public int? NumJugadoresPuntuan { get; set; }
        public int? AnoMin { get; set; }
        public int? AnoMax { get; set; }
        public string? Comunitarios { get; set; }
        public string? Residentes { get; set; }
        public string? Extranjeros { get; set; }
    }
}
