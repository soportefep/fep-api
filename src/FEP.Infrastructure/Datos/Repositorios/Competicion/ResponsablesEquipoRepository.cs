using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Firma de las autorizaciones y certificados del capitán/a, los coach y los jueces-árbitros de los torneos por equipos.
/// Origen: Camp_Equipos_Capitan_Firmar.asp, Camp_Equipos_Coach_Firmar.asp, Camp_Equipos_Arbitros_Firmar.asp y
/// gestion/CertificadoCapitan|Coach|Arbitro_Torneo_Equipos_PDF.asp. Lectura tolerante (sin TRY_CONVERT: la BD está en
/// compatibilidad 100) y todo con parámetros (el ASP pegaba los valores del formulario en el SQL).
/// </summary>
internal sealed class ResponsablesEquipoRepository(IDbConnectionFactory conexiones) : IResponsablesEquipoRepository
{
    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    /// <summary>Ha firmado: la fecha de la firma no está vacía.</summary>
    private static string Firmado(string columna) =>
        $"CAST(CASE WHEN {columna} IS NULL OR LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) = N'' THEN 0 ELSE 1 END AS bit)";

    /// <summary>Datos del torneo <c>t</c> (y su club <c>c</c>) para el certificado; sorteado = con cuadros o liguillas.</summary>
    private static readonly string Torneo = $"""
        {Entero("t.IdPrueba")} AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, {Entero("t.[Año]")} AS Anio,
        {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaFin")} AS FechaFin, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
        c.Club, c.Localidad,
        CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Cuadros AS q WHERE q.IdTorneo = t.IdTorneo AND q.IdFederacion = t.IdFederacion)
                    OR EXISTS (SELECT 1 FROM SFEP_Torneos_Liguilla AS lg WHERE lg.IdPrueba = t.IdPrueba) THEN 1 ELSE 0 END AS bit) AS Sorteado
        """;

    private const string Club = """
        OUTER APPLY (SELECT TOP (1) CAST(cl.Club AS nvarchar(400)) AS Club, CAST(cl.Localidad AS nvarchar(200)) AS Localidad
                     FROM SFEP_Clubes AS cl WHERE cl.IdClub = t.Club) AS c
        """;

    /// <summary>Nombre del equipo <c>e</c>: el suyo o, si no tiene, el de su club o su federación.</summary>
    private static readonly string Equipo = $"""
        COALESCE(NULLIF(LTRIM(RTRIM(CAST(e.NombreEquipo AS nvarchar(300)))), N''),
                 (SELECT TOP (1) CAST(ce.Club AS nvarchar(300)) FROM SFEP_Clubes AS ce WHERE ce.IdClub = e.Equipo),
                 (SELECT TOP (1) CAST(fe.Federacion AS nvarchar(300)) FROM SFEP_Federaciones AS fe WHERE fe.IdFederacion = {Entero("e.Equipo")})) AS Equipo
        """;

    public async Task<ResponsableFila?> CapitanAsync(int idEquipo, CancellationToken ct)
    {
        // El DNI, de la ficha de su licencia (de jugador o de técnico, TipolicCapitan) si la tiene. El ASP ponía el de
        // quien había inscrito el equipo (Quien), que no tiene por qué ser el del capitán/a.
        var sql = $"""
            SELECT TOP (1) {Entero("e.IdEquipo")} AS Id, 0 AS Hueco, lc.Licencia, CAST(e.Capitan AS nvarchar(300)) AS Nombre,
                   (SELECT TOP (1) CAST(f.DNI AS nvarchar(40)) FROM SFEP_Fichas AS f
                    WHERE lc.Licencia > 0
                      AND ((lc.Tipo = N'T' AND f.LicenciaTecnico = lc.Licencia) OR (lc.Tipo <> N'T' AND f.LicenciaJugador = lc.Licencia))) AS Dni,
                   {Firmado("e.FechaAceptacionCapitan")} AS Firmado, {Torneo}, {Equipo}, CAST(e.Aleatorio AS nvarchar(100)) AS Codigo
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            CROSS APPLY (SELECT {Entero("e.LicenciaCapitan")} AS Licencia,
                                UPPER(LTRIM(RTRIM(ISNULL(CAST(e.TipolicCapitan AS nvarchar(10)), N'')))) AS Tipo) AS lc
            {Club}
            WHERE e.IdEquipo = @Id AND e.Borrado = 'N' AND t.Borrado = 'N';
            """;
        return await LeerAsync(RolResponsable.Capitan, sql, new { Id = idEquipo }, ct).ConfigureAwait(false);
    }

    public async Task<ResponsableFila?> CoachAsync(int idEquipo, int hueco, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) {Entero("e.IdEquipo")} AS Id, x.Orden AS Hueco, x.Lic AS Licencia,
                   CAST(fi.NombreCompleto AS nvarchar(300)) AS Nombre, CAST(fi.DNI AS nvarchar(40)) AS Dni,
                   {Firmado("x.Firma")} AS Firmado, {Torneo}, {Equipo}, CAST(NULL AS nvarchar(100)) AS Codigo
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            CROSS APPLY (VALUES
                (1, {Entero("e.Coach")}, CAST(e.FechaAceptacionCoach AS nvarchar(60))),
                (2, {Entero("e.Coach2")}, CAST(e.FechaAceptacionCoach2 AS nvarchar(60))),
                (3, {Entero("e.Coach3")}, CAST(e.FechaAceptacionCoach3 AS nvarchar(60))),
                (4, {Entero("e.Coach4")}, CAST(e.FechaAceptacionCoach4 AS nvarchar(60))),
                (5, {Entero("e.Coach5")}, CAST(e.FechaAceptacionCoach5 AS nvarchar(60)))) AS x (Orden, Lic, Firma)
            OUTER APPLY (SELECT TOP (1) f.NombreCompleto, f.DNI FROM SFEP_Fichas AS f WHERE f.LicenciaTecnico = x.Lic) AS fi
            {Club}
            WHERE e.IdEquipo = @Id AND e.Borrado = 'N' AND t.Borrado = 'N' AND x.Orden = @Hueco AND x.Lic > 0;
            """;
        return await LeerAsync(RolResponsable.Coach, sql, new { Id = idEquipo, Hueco = hueco }, ct).ConfigureAwait(false);
    }

    public async Task<ResponsableFila?> ArbitroAsync(int idJuez, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) j.IdJuez AS Id, 0 AS Hueco, {Entero("j.IdLicencia")} AS Licencia,
                   CAST(fi.NombreCompleto AS nvarchar(300)) AS Nombre, CAST(fi.DNI AS nvarchar(40)) AS Dni,
                   {Firmado("j.FechaAceptacion")} AS Firmado, {Torneo}, CAST(NULL AS nvarchar(300)) AS Equipo, CAST(NULL AS nvarchar(100)) AS Codigo
            FROM SFEP_Torneos_Jueces AS j
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = j.IdPrueba
            CROSS APPLY (SELECT TOP (1) f.NombreCompleto, f.DNI FROM SFEP_Fichas AS f WHERE f.LicenciaArbitro = j.IdLicencia) AS fi
            {Club}
            WHERE j.IdJuez = @Id AND j.Borrado = 'N' AND t.Borrado = 'N';
            """;
        return await LeerAsync(RolResponsable.Arbitro, sql, new { Id = idJuez }, ct).ConfigureAwait(false);
    }

    public async Task<ResponsableFila?> CoachParejaAsync(int idInsc, int puesto, CancellationToken ct)
    {
        // El segundo coach (Coach2, torneos de menores) tiene su propia firma (AceptaLOPDCoach2).
        static string Acepta(string n) => $"""
            ({Entero("o.Coach" + n)} = x.Lic
             AND (UPPER(LTRIM(RTRIM(ISNULL(CAST(o.AceptaLOPDCoach{n} AS nvarchar(10)), N'')))) = N'S'
                  OR LTRIM(RTRIM(ISNULL(CAST(o.AceptaCOVIDCoach{n} AS nvarchar(50)), N''))) NOT IN (N'', N'-')))
            """;
        // Ha firmado si aceptó en alguna de sus inscripciones del torneo, como la lista de coach de los inscritos (que
        // también da por firmadas las del ASP antiguo, que solo dejaban AceptaCOVIDCoach).
        // Un guion es ese formulario enviado sin elegir nada: no ha firmado.
        var sql = $"""
            SELECT TOP (1) {Entero("i.IdInsc")} AS Id, CAST(@Puesto AS int) AS Hueco, x.Lic AS Licencia,
                   CAST(fi.NombreCompleto AS nvarchar(300)) AS Nombre, CAST(fi.DNI AS nvarchar(40)) AS Dni,
                   CAST(CASE WHEN EXISTS (
                       SELECT 1 FROM SFEP_Inscripciones AS o
                       WHERE o.IdPrueba = i.IdPrueba AND o.Borrado = 'N' AND ({Acepta("")} OR {Acepta("2")})) THEN 1 ELSE 0 END AS bit) AS Firmado,
                   {Torneo}, CAST(NULL AS nvarchar(300)) AS Equipo, CAST(NULL AS nvarchar(100)) AS Codigo
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            CROSS APPLY (SELECT CASE @Puesto WHEN 1 THEN {Entero("i.Coach")} WHEN 2 THEN {Entero("i.Coach2")} END AS Lic) AS x
            OUTER APPLY (SELECT TOP (1) f.NombreCompleto, f.DNI FROM SFEP_Fichas AS f WHERE f.LicenciaTecnico = x.Lic) AS fi
            {Club}
            WHERE i.IdInsc = @Id AND i.Borrado = 'N' AND t.Borrado = 'N' AND x.Lic > 0;
            """;
        return await LeerAsync(RolResponsable.CoachPareja, sql, new { Id = idInsc, Puesto = puesto }, ct).ConfigureAwait(false);
    }

    public async Task<bool> ClaveCorrectaAsync(RolResponsable rol, int licencia, string clave, CancellationToken ct)
    {
        if (rol == RolResponsable.Capitan)
        {
            throw new ArgumentOutOfRangeException(nameof(rol), rol, "El capitán/a entra con el código del equipo.");
        }

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await ClavePersonal.CorrectaOtraAsync(conexion, rol is RolResponsable.Coach or RolResponsable.CoachPareja, licencia, clave, ct).ConfigureAwait(false);
    }

    // La fecha de la firma se escribe como la escribía el ASP (dd/mm/aaaa hh:mm:ss). Con DATEFORMAT dmy vale igual si la
    // columna es de texto o de fecha.
    public Task FirmarCapitanAsync(int idEquipo, bool aceptaImagenes, DateTime ahora, CancellationToken ct) => EjecutarAsync("""
        SET DATEFORMAT dmy;
        UPDATE SFEP_Inscripciones_Equipos
        SET AceptaLOPDCapitan = 'S', AceptaFotosCapitan = @Fotos, FechaAceptacionCapitan = @Fecha
        WHERE IdEquipo = @Id AND Borrado = 'N';
        """, idEquipo, null, aceptaImagenes, ahora, ct);

    public Task FirmarCoachAsync(int idTorneo, int licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct)
    {
        // Como Camp_Equipos_Coach_Firmar.asp: en todos los equipos del torneo donde es coach, en el hueco en que lo sea (el
        // ASP escribía en el hueco 4 cuando era el 5 de otro equipo).
        static string Hueco(string n) => $"""
            UPDATE SFEP_Inscripciones_Equipos
            SET AceptaLOPDCoach{n} = 'S', AceptaFotosCoach{n} = @Fotos, FechaAceptacionCoach{n} = @Fecha
            WHERE IdPrueba = @Id AND Borrado = 'N' AND {Entero("Coach" + n)} = @Licencia;
            """;
        var sql = "SET DATEFORMAT dmy;\n" + string.Concat(new[] { "", "2", "3", "4", "5" }.Select(Hueco));
        return EjecutarAsync(sql, idTorneo, licencia, aceptaImagenes, ahora, ct);
    }

    public Task FirmarCoachParejaAsync(int idTorneo, int licencia, bool aceptaImagenes, CancellationToken ct) => EjecutarAsync($"""
        UPDATE SFEP_Inscripciones
        SET AceptaLOPDCoach = 'S', AceptaFotosCoach = @Fotos
        WHERE IdPrueba = @Id AND Borrado = 'N' AND {Entero("Coach")} = @Licencia;
        UPDATE SFEP_Inscripciones
        SET AceptaLOPDCoach2 = 'S', AceptaFotosCoach2 = @Fotos
        WHERE IdPrueba = @Id AND Borrado = 'N' AND {Entero("Coach2")} = @Licencia;
        """, idTorneo, licencia, aceptaImagenes, DateTime.MinValue, ct);

    public Task FirmarArbitroAsync(int idTorneo, int licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct) => EjecutarAsync("""
        SET DATEFORMAT dmy;
        UPDATE SFEP_Torneos_Jueces
        SET AceptaLOPD = 'S', AceptaFotos = @Fotos, FechaAceptacion = @Fecha
        WHERE IdPrueba = @Id AND Borrado = 'N' AND IdLicencia = @Licencia;
        """, idTorneo, licencia, aceptaImagenes, ahora, ct);

    private async Task EjecutarAsync(string sql, int id, int? licencia, bool aceptaImagenes, DateTime ahora, CancellationToken ct)
    {
        var parametros = new
        {
            Id = id,
            Licencia = licencia,
            Fotos = new DbString { Value = aceptaImagenes ? "S" : "N", IsAnsi = true, IsFixedLength = true, Length = 1 },
            Fecha = new DbString { Value = ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
    }

    private async Task<ResponsableFila?> LeerAsync(RolResponsable rol, string sql, object parametros, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<Fila>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        return f is { Id: not null, IdTorneo: not null }
            ? new ResponsableFila(rol, f.Id.Value, f.Hueco, f.Licencia is > 0 ? f.Licencia : null, f.Nombre?.Trim(), f.Dni?.Trim(), f.Firmado,
                f.IdTorneo.Value, f.Torneo, f.Anio, f.FechaInicio, f.FechaFin, f.FinInscripcion, f.Club, f.Localidad, f.Sorteado,
                f.Equipo?.Trim(), f.Codigo)
            : null;
    }

    private sealed class Fila
    {
        public int? Id { get; set; }
        public int Hueco { get; set; }
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Dni { get; set; }
        public bool Firmado { get; set; }
        public int? IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public int? Anio { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Club { get; set; }
        public string? Localidad { get; set; }
        public bool Sorteado { get; set; }
        public string? Equipo { get; set; }
        public string? Codigo { get; set; }
    }
}
