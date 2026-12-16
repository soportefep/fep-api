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

    public async Task<TorneoEquipoNuevoFila?> TorneoAsync(int idTorneo, int idAcceso, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT TOP (1) CAST(t.Torneo AS nvarchar(400)) AS Torneo, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos,
                   CAST(CASE WHEN t.IdPrueba IN ({TorneosCopa}) OR {Texto("t.Circuito", 60)} = N'COPA' THEN 1 ELSE 0 END AS bit) AS Copa,
                   CAST(CASE WHEN {Texto("t.ModalidadTorneo", 100)} IN (N'SEL_ABS', N'SEL_MEN', N'SEL_VET', N'SILLA')
                                  OR {Texto("t.Circuito", 60)} = N'SILLA' OR t.IdPrueba IN ({TorneosLiga}) THEN 1 ELSE 0 END AS bit) AS OtroProceso,
                   CAST(t.Empresas AS nvarchar(10)) AS Empresas, CAST(t.TecnicoCapitan AS nvarchar(10)) AS TecnicoCapitan,
                   CASE WHEN t.ClaseEquipos = 'CLUBES' THEN {Texto("a.IdClub", 20)} ELSE {Texto("a.IdFederacion", 20)} END AS Equipo,
                   COALESCE(CAST(c.Club AS nvarchar(300)), CAST(a.NombreClub AS nvarchar(300))) AS Club,
                   CAST(fe.Federacion AS nvarchar(200)) AS Federacion, {Entero("fe.Comunidad")} AS ComunidadFederacion,
                   {Texto("a.DNI", 30)} AS DniResponsable, CAST(a.Email AS nvarchar(300)) AS EmailResponsable
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_TorneosEquipos_Acesso AS a ON a.IdPrueba = t.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = a.IdClub
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("a.IdFederacion")}
            WHERE t.IdPrueba = @Torneo AND t.Borrado = 'N' AND a.IdAcceso = @Acceso AND a.Borrado = 'N';

            SELECT {Texto("d.Genero", 10)} AS Genero, {Entero("d.NumJugMin")} AS NumJugMin, {Entero("d.NumJugMax")} AS NumJugMax,
                   {Entero("d.NumJugadoresPuntuan")} AS NumJugadoresPuntuan, {Entero("d.AnoMin")} AS AnoMin, {Entero("d.AnoMax")} AS AnoMax,
                   CAST(d.Comunitarios AS nvarchar(10)) AS Comunitarios, CAST(d.Residentes AS nvarchar(10)) AS Residentes,
                   CAST(d.Extranjeros AS nvarchar(10)) AS Extranjeros
            FROM SFEP_Torneos_Desglose AS d
            WHERE d.IdPrueba = @Torneo AND d.Borrado = 'N' AND d.Visible = 'S';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(
            new CommandDefinition(sql, new { Torneo = idTorneo, Acceso = idAcceso }, cancellationToken: ct)).ConfigureAwait(false);
        var f = (await lector.ReadAsync<FilaTorneoNuevo>().ConfigureAwait(false)).FirstOrDefault();
        var desglose = (await lector.ReadAsync<FilaDesgloseGenero>().ConfigureAwait(false)).ToList();
        return f is null ? null : new(
            f.Torneo, f.FinInscripcion, f.ClaseEquipos, f.Copa, f.OtroProceso, f.Empresas, f.TecnicoCapitan, f.Equipo, f.Club, f.Federacion,
            f.ComunidadFederacion, f.DniResponsable, f.EmailResponsable,
            [.. desglose.Select(d => new DesgloseGeneroFila(d.Genero, new(d.NumJugMin, d.NumJugMax, d.NumJugadoresPuntuan, d.AnoMin, d.AnoMax, d.Comunitarios, d.Residentes, d.Extranjeros)))]);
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
        public string? Empresas { get; set; }
        public string? TecnicoCapitan { get; set; }
        public string? Equipo { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? ComunidadFederacion { get; set; }
        public string? DniResponsable { get; set; }
        public string? EmailResponsable { get; set; }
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
