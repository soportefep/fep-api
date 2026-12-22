using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Equipos inscritos para eliminarlos y clubes preinscritos. Origen: Camp_Equipos_ModificarEquipo.asp,
/// Camp_Equipos_Equipo_Intro.asp (<c>accion=eliminar</c>) y Camp_Equipos_Clubes.asp. Lectura tolerante (sin TRY_CONVERT: la
/// BD está en compatibilidad 100) y todo con parámetros. Nunca se lee el teléfono ni el email del capitán, ni los datos del
/// responsable del club, el pago o los documentos de la preinscripción.
/// </summary>
internal sealed class InscripcionesEquiposRepository(IDbConnectionFactory conexiones) : IInscripcionesEquiposRepository
{
    /// <summary>Lo que escribía el ASP en <c>QuienMod</c> al eliminar desde la web.</summary>
    private const int QuienModWeb = 48;

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    public async Task<InscripcionEquipoFila?> EquipoAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT e.IdEquipo AS Id, t.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                   {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   LTRIM(RTRIM(CAST(e.Aleatorio AS nvarchar(100)))) AS Codigo, CAST(e.Genero AS nvarchar(10)) AS Genero,
                   CAST(e.NombreEquipo AS nvarchar(200)) AS NombreEquipo, CAST(c.Club AS nvarchar(300)) AS Club,
                   CAST(fe.Federacion AS nvarchar(200)) AS Federacion, {Entero("e.NumEquipo")} AS NumEquipo,
                   CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos, CAST(e.Capitan AS nvarchar(300)) AS Capitan,
                   CAST(CASE WHEN t.IdPrueba IN ({TorneosCopa.Numeros}) OR LTRIM(RTRIM(CAST(t.Circuito AS nvarchar(60)))) = N'COPA' THEN 1 ELSE 0 END AS bit) AS Copa,
                   CAST(e.Email AS nvarchar(300)) AS Email,
                   -- El responsable del club que lo creó (el de la preinscripción con su DNI, como el resguardo de crear).
                   (SELECT TOP (1) CAST(a.Email AS nvarchar(300)) FROM SFEP_TorneosEquipos_Acesso AS a
                    WHERE a.IdPrueba = e.IdPrueba AND a.Borrado = 'N'
                      AND LTRIM(RTRIM(CAST(a.DNI AS nvarchar(30)))) = LTRIM(RTRIM(CAST(e.Quien AS nvarchar(30))))) AS EmailResponsable
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = e.Equipo
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Equipo")}
            WHERE e.IdEquipo = @Id AND e.Borrado = 'N' AND t.Borrado = 'N';

            SELECT LTRIM(RTRIM(COALESCE(CAST(j.Nombre AS nvarchar(200)), N'') + N' ' + COALESCE(CAST(j.Apellido1 AS nvarchar(200)), N'')
                   + N' ' + COALESCE(CAST(j.Apellido2 AS nvarchar(200)), N''))) AS Jugador
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo = @Id AND j.Borrado = 'N'
            ORDER BY j.IdTJ;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        var f = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).FirstOrDefault();
        var jugadores = (await lector.ReadAsync<string?>().ConfigureAwait(false)).OfType<string>().ToList();
        return f is null ? null : new(
            f.Id, f.IdTorneo, f.Torneo, f.FechaInicio, f.FinInscripcion, f.Codigo, f.Genero, f.NombreEquipo, f.Club, f.Federacion,
            f.NumEquipo, f.ClaseEquipos, f.Capitan, f.Copa, jugadores, f.Email, f.EmailResponsable);
    }

    public async Task<bool> EliminarAsync(int id, DateTime ahora, CancellationToken ct)
    {
        // Como Camp_Equipos_Equipo_Intro.asp (accion=eliminar): el equipo y sus jugadores, Borrado 'S', FechaMod y QuienMod
        // 48, en una sola transacción. FechaMod se escribe según su tipo en cada tabla: si es texto, como el ASP
        // (dd/mm/aaaa hh:mm:ss); si es fecha, como fecha.
        const string sql = """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            DECLARE @TipoE sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                      WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones_Equipos') AND c.name = N'FechaMod');
            DECLARE @TipoJ sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                      WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones_Equipos_Jugadores') AND c.name = N'FechaMod');
            DECLARE @Filas int;
            IF @TipoE IN (N'char', N'nchar', N'varchar', N'nvarchar')
                UPDATE SFEP_Inscripciones_Equipos SET Borrado = 'S', FechaMod = @FechaTexto, QuienMod = @Quien WHERE IdEquipo = @Id AND Borrado = 'N';
            ELSE
                UPDATE SFEP_Inscripciones_Equipos SET Borrado = 'S', FechaMod = @Fecha, QuienMod = @Quien WHERE IdEquipo = @Id AND Borrado = 'N';
            SET @Filas = @@ROWCOUNT;
            IF @Filas > 0
            BEGIN
                IF @TipoJ IN (N'char', N'nchar', N'varchar', N'nvarchar')
                    UPDATE SFEP_Inscripciones_Equipos_Jugadores SET Borrado = 'S', FechaMod = @FechaTexto, QuienMod = @Quien WHERE IdEquipo = @Id AND Borrado = 'N';
                ELSE
                    UPDATE SFEP_Inscripciones_Equipos_Jugadores SET Borrado = 'S', FechaMod = @Fecha, QuienMod = @Quien WHERE IdEquipo = @Id AND Borrado = 'N';
            END
            COMMIT TRANSACTION;
            SELECT @Filas;
            """;
        var parametros = new
        {
            Id = id,
            Quien = QuienModWeb,
            Fecha = ahora,
            FechaTexto = new DbString { Value = ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<ClubesPreinscritosDatos?> ClubesPreinscritosAsync(int idTorneo, CancellationToken ct)
    {
        // Como Camp_Equipos_Clubes.asp: los no borrados, con la comunidad del club (o, si la preinscripción es de una
        // federación, la federación). Solo nombre, fecha, número de equipos y cuándo se le mandó el código (vacío: aún no).
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT t.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, CAST(t.Visible AS nvarchar(10)) AS Visible,
                   CAST(t.ModalidadTorneo AS nvarchar(100)) AS Modalidad, CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';

            SELECT CAST(a.NombreClub AS nvarchar(300)) AS Nombre, CAST(COALESCE(co.Comunidad, fe.Federacion) AS nvarchar(200)) AS Comunidad,
                   {Fecha("a.FechaMod")} AS Fecha, {Entero("a.EquiposMasc")} AS EquiposMasc, {Entero("a.EquiposFem")} AS EquiposFem,
                   {Entero("a.EquiposMix")} AS EquiposMix, CAST(a.MandadoMail AS nvarchar(60)) AS MandadoMail,
                   CAST(fe.Federacion AS nvarchar(200)) AS Federacion,
                   CAST(CASE WHEN a.Borrado = 'S' THEN 1 ELSE 0 END AS bit) AS SinFinalizar
            FROM SFEP_TorneosEquipos_Acesso AS a
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = a.IdClub
            LEFT JOIN SFEP_Comunidades AS co ON co.IdComunidad = {Entero("c.Comunidad")}
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("a.IdFederacion")}
            WHERE a.IdPrueba = @Id AND {AccesosSql.Vigente("a")};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        var t = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var clubes = (await lector.ReadAsync<ClubPreinscritoFila>().ConfigureAwait(false)).ToList();
        return t is null ? null : new(t.IdTorneo, t.Torneo, t.Visible, t.Modalidad, t.ClaseEquipos, clubes);
    }

    private sealed class FilaEquipo
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Codigo { get; set; }
        public string? Genero { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? NumEquipo { get; set; }
        public string? ClaseEquipos { get; set; }
        public string? Capitan { get; set; }
        public bool Copa { get; set; }
        public string? Email { get; set; }
        public string? EmailResponsable { get; set; }
    }

    private sealed class FilaTorneo
    {
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Visible { get; set; }
        public string? Modalidad { get; set; }
        public string? ClaseEquipos { get; set; }
    }
}
