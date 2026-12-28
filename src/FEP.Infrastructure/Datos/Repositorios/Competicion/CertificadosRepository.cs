using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Certificados de participación y firma de las autorizaciones de la inscripción, de los torneos por equipos y por
/// parejas. Origen: Camp_Equipos_Certificado_Acceso.asp, gestion/Certificado_Torneo_Equipos_PDF.asp,
/// Camp_Equipos_Firmar_Acceso.asp + Camp_Equipos_Firmar.asp y Camp_Parejas_AccesoClausulas.asp + Aceptar_Clausulas.asp.
/// Lectura tolerante (números y fechas sin TRY_CONVERT: la BD está en compatibilidad 100) y todo con parámetros.
/// </summary>
internal sealed class CertificadosRepository(IDbConnectionFactory conexiones) : ICertificadosRepository
{
    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    /// <summary>
    /// El torneo <c>t</c> ya está sorteado: tiene cuadros (SFEP_Torneos_Cuadros por IdTorneo + IdFederacion, como
    /// Camp_Parejas_Inscritos.asp) o liguillas (SFEP_Torneos_Liguilla por IdPrueba). El sorteo lo hace la FEP en SFEP.
    /// </summary>
    private const string Sorteado =
        "CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Cuadros AS q WHERE q.IdTorneo = t.IdTorneo AND q.IdFederacion = t.IdFederacion) " +
        "OR EXISTS (SELECT 1 FROM SFEP_Torneos_Liguilla AS lg WHERE lg.IdPrueba = t.IdPrueba) THEN 1 ELSE 0 END AS bit)";

    /// <summary>Torneo de menores: firma el padre, la madre o el tutor (Camp_Equipos_Firmar.asp pedía su nombre y DNI).</summary>
    private const string Menores =
        "CAST(CASE WHEN UPPER(LTRIM(RTRIM(CAST(t.ModalidadTorneo AS nvarchar(60))))) IN (N'MENORES', N'SEL_MEN') THEN 1 ELSE 0 END AS bit)";

    /// <summary>Circuito de silla: la licencia y su clave son las de silla (LicenciaSilla).</summary>
    private const string Silla =
        "CAST(CASE WHEN UPPER(LTRIM(RTRIM(CAST(t.Circuito AS nvarchar(40))))) = N'SILLA' THEN 1 ELSE 0 END AS bit)";

    public async Task<JugadorCertificadoFila?> JugadorAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) {Entero("j.IdTJ")} AS Id, {Entero("j.NumLicencia")} AS Licencia,
                   CAST(j.Nombre AS nvarchar(200)) AS Nombre, CAST(j.Apellido1 AS nvarchar(200)) AS Apellido1,
                   CAST(j.Apellido2 AS nvarchar(200)) AS Apellido2, CAST(j.DNI AS nvarchar(40)) AS Dni,
                   CAST(CASE WHEN j.FechaAceptacion IS NULL OR LTRIM(RTRIM(CAST(j.FechaAceptacion AS nvarchar(60)))) = N'' THEN 0 ELSE 1 END AS bit) AS Aceptado,
                   {Entero("t.IdPrueba")} AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, {Entero("t.[Año]")} AS Anio,
                   {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaFin")} AS FechaFin, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   c.Club, c.Localidad, {Sorteado} AS Sorteado, {Silla} AS Silla, {Menores} AS Menores,
                   CAST(COALESCE(NULLIF(LTRIM(RTRIM(CAST(e.NombreEquipo AS nvarchar(300)))), N''), CAST(e.Equipo AS nvarchar(300))) AS nvarchar(300)) AS Equipo,
                   0 AS Num
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdEquipo = j.IdEquipo
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            OUTER APPLY (SELECT TOP (1) CAST(cl.Club AS nvarchar(400)) AS Club, CAST(cl.Localidad AS nvarchar(200)) AS Localidad
                         FROM SFEP_Clubes AS cl WHERE cl.IdClub = t.Club) AS c
            WHERE j.IdTJ = @Id AND j.Borrado = 'N' AND e.Borrado = 'N' AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<Fila>(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        return f is { Id: not null, IdTorneo: not null } ? f.AFila() : null;
    }

    public async Task<IReadOnlyList<JugadorCertificadoFila>> ParejaAsync(int idInscripcion, CancellationToken ct)
    {
        // Los dos jugadores de la inscripción en filas (CROSS APPLY … UNION ALL, válido en compatibilidad 100); sin licencia
        // (o 0, «Busca pareja») no hay jugador.
        static string Jugador(int n) => $"""
            SELECT {n} AS Num, {Entero($"i.Jug{n}_Licencia")} AS Licencia, CAST(i.Jug{n}_Nombre AS nvarchar(200)) AS Nombre,
                   CAST(i.Jug{n}_Apellido1 AS nvarchar(200)) AS Apellido1, CAST(i.Jug{n}_Apellido2 AS nvarchar(200)) AS Apellido2,
                   CAST(i.Jug{n}_DNI AS nvarchar(40)) AS Dni,
                   CAST(CASE WHEN UPPER(LTRIM(RTRIM(CAST(i.AceptaLOPDJug{n} AS nvarchar(10))))) = N'S' THEN 1 ELSE 0 END AS bit) AS Aceptado
            """;
        var sql = $"""
            SELECT {Entero("i.IdInsc")} AS Id, x.Licencia, x.Nombre, x.Apellido1, x.Apellido2, x.Dni, x.Aceptado,
                   {Entero("t.IdPrueba")} AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, {Entero("t.[Año]")} AS Anio,
                   {Fecha("t.FechaInicio")} AS FechaInicio, {Fecha("t.FechaFin")} AS FechaFin, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   c.Club, c.Localidad, {Sorteado} AS Sorteado, {Silla} AS Silla, {Menores} AS Menores,
                   CAST(NULL AS nvarchar(300)) AS Equipo, x.Num
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            CROSS APPLY ({Jugador(1)} UNION ALL {Jugador(2)}) AS x
            OUTER APPLY (SELECT TOP (1) CAST(cl.Club AS nvarchar(400)) AS Club, CAST(cl.Localidad AS nvarchar(200)) AS Localidad
                         FROM SFEP_Clubes AS cl WHERE cl.IdClub = t.Club) AS c
            WHERE i.IdInsc = @Id AND i.Borrado = 'N' AND t.Borrado = 'N' AND x.Licencia IS NOT NULL AND x.Licencia <> 0
            ORDER BY x.Num;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<Fila>(new CommandDefinition(sql, new { Id = idInscripcion }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Where(f => f.Id is not null && f.IdTorneo is not null).Select(f => f.AFila())];
    }

    public async Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct, bool silla = false)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await ClavePersonal.CorrectaAsync(conexion, licencia, clave, ct, silla).ConfigureAwait(false);
    }

    public async Task FirmarEquipoAsync(int id, bool aceptaImagenes, string? tutor, string? dniTutor, DateTime ahora, CancellationToken ct)
    {
        // Como Camp_Equipos_Firmar.asp: LOPD «S», imágenes S/N, tutor (menores) y la fecha de la firma. FechaAceptacion se
        // escribe según su tipo en la BD: si es texto, como la escribía el ASP (dd/mm/aaaa hh:mm:ss); si es fecha, como fecha.
        const string sql = """
            DECLARE @Tipo sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                     WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones_Equipos_Jugadores') AND c.name = N'FechaAceptacion');
            IF @Tipo IN (N'char', N'nchar', N'varchar', N'nvarchar')
                UPDATE SFEP_Inscripciones_Equipos_Jugadores
                SET AceptaLOPDJug = 'S', AceptaFotosJug = @Fotos, AceptaTutor = @Tutor, AceptaDNITutor = @DniTutor, FechaAceptacion = @FechaTexto
                WHERE IdTJ = @Id AND Borrado = 'N';
            ELSE
                UPDATE SFEP_Inscripciones_Equipos_Jugadores
                SET AceptaLOPDJug = 'S', AceptaFotosJug = @Fotos, AceptaTutor = @Tutor, AceptaDNITutor = @DniTutor, FechaAceptacion = @Fecha
                WHERE IdTJ = @Id AND Borrado = 'N';
            """;
        var parametros = new
        {
            Id = id,
            Fotos = new DbString { Value = aceptaImagenes ? "S" : "N", IsAnsi = true, IsFixedLength = true, Length = 1 },
            Tutor = new DbString { Value = tutor ?? "", IsAnsi = true, Length = 50 },
            DniTutor = new DbString { Value = dniTutor ?? "", IsAnsi = true, Length = 20 },
            Fecha = ahora,
            FechaTexto = new DbString { Value = ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task FirmarParejaAsync(int idInscripcion, int num, bool aceptaImagenes, string? tutor, string? dniTutor, CancellationToken ct)
    {
        // Como Aceptar_Clausulas.asp: las cláusulas del jugador 1 o 2 de la pareja (LOPD «S» e imágenes S/N). En menores, como
        // Autorizaciones-Firmar.asp del circuito, también su tutor: AceptaTutor y AceptaDNITutor (del 2, AceptaTutor2 y AceptaDNITutor2).
        if (num is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(num), num, "El jugador de una pareja es el 1 o el 2.");
        }

        var n = num == 1 ? "" : "2";
        var conTutor = tutor is null ? "" : $", AceptaTutor{n} = @Tutor, AceptaDNITutor{n} = @DniTutor";
        var sql = $"UPDATE SFEP_Inscripciones SET AceptaLOPDJug{num} = 'S', AceptaFotosJug{num} = @Fotos{conTutor} WHERE IdInsc = @Id AND Borrado = 'N';";
        var parametros = new
        {
            Id = idInscripcion,
            Fotos = new DbString { Value = aceptaImagenes ? "S" : "N", IsAnsi = true, IsFixedLength = true, Length = 1 },
            Tutor = new DbString { Value = tutor ?? "", IsAnsi = true, Length = 50 },
            DniTutor = new DbString { Value = dniTutor ?? "", IsAnsi = true, Length = 20 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class Fila
    {
        public int? Id { get; set; }
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public bool Aceptado { get; set; }
        public int? IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public int? Anio { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Club { get; set; }
        public string? Localidad { get; set; }
        public bool Sorteado { get; set; }
        public bool Silla { get; set; }
        public bool Menores { get; set; }
        public string? Equipo { get; set; }
        public int Num { get; set; }

        public JugadorCertificadoFila AFila() => new(
            Id!.Value, Licencia, Nombre, Apellido1, Apellido2, Dni, Aceptado, IdTorneo!.Value, Torneo, Anio,
            FechaInicio, FechaFin, FinInscripcion, Club, Localidad, Sorteado, Silla, Equipo?.Trim(), Menores, Num);
    }
}
