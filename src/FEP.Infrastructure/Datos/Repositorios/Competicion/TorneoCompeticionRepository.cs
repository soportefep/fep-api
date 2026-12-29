using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Inscritos y cuadros públicos de un torneo. Origen: Inscritos.asp, Cuadro.asp y Partidos.asp de la API antigua y las
/// páginas Camp_Parejas_Inscritos.asp y Cuadro*.asp de la web (docs/api-antigua/competicion-cuadros.md). Cada bloque en
/// UNA ida a la BD (el ASP hacía varias consultas por fila) y con lectura TOLERANTE, porque los tipos reales no están
/// confirmados: números con conversión tolerante, textos y flags como nvarchar, y sin columnas que la BD real no tiene (ninguna de
/// estas tablas tiene «Id»: el desempate es por las columnas de negocio). El listado de inscritos NO lee DNI, teléfono,
/// email, fecha de nacimiento ni datos de pago.
/// </summary>
internal sealed class TorneoCompeticionRepository(IDbConnectionFactory conexiones) : ITorneoCompeticionRepository
{
    private const string Torneo = """
        SET DATEFORMAT dmy;
        SELECT TOP (1) (CASE WHEN LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60))))) END) AS IdPrueba, CAST(t.Visible AS nvarchar(10)) AS Visible,
               CAST(t.VerCuadros AS nvarchar(10)) AS VerCuadros, CAST(t.TipoTorneo AS nvarchar(100)) AS TipoTorneo,
               CAST(t.ModalidadTorneo AS nvarchar(100)) AS ModalidadTorneo,
               (CASE WHEN ISDATE(CAST(t.FechaInicio AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInicio, 103) END) AS FechaInicio,
               (CASE WHEN ISDATE(CAST(t.FechaInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInscripcion, 103) END) AS FinInscripcion,
               (CASE WHEN LTRIM(RTRIM(CAST(t.MinutosTopeAlineaciones AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.MinutosTopeAlineaciones AS nvarchar(60))))) <= 5 AND LTRIM(RTRIM(CAST(t.MinutosTopeAlineaciones AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST(t.MinutosTopeAlineaciones AS nvarchar(60))))) END) AS MinutosTopeAlineaciones,
               (CASE WHEN LTRIM(RTRIM(CAST(t.Provincia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.Provincia AS nvarchar(60))))) <= 5 AND LTRIM(RTRIM(CAST(t.Provincia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST(t.Provincia AS nvarchar(60))))) END) AS Provincia
        FROM SFEP_Torneos AS t
        WHERE t.IdPrueba = @Id AND t.Borrado = 'N';
        """;

    // SELECT * como el ASP: los flags Ver…/Consola… son muchas columnas y no todas existen en todos los entornos.
    private const string Desglose = "SELECT * FROM SFEP_Torneos_Desglose WHERE IdPrueba = @Id;";

    private static string Decimal(string columna) =>
        $"(CASE WHEN REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.')) END)";

    // Número entero tolerante (la BD está en compatibilidad 100: sin TRY_CONVERT).
    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    // Abreviatura de la federación de la licencia del último año de cada jugador inscrito (Inscritos.asp lo sacaba de la
    // vista JugadorUltimoAno ⋈ SFEP_Licencia). Se calcula una vez para las licencias del torneo y SIN la vista: la vista
    // agrupa toda SFEP_Licencia en cada uso y el listado tardaba 20-30 s o más en la BD real. Aquí, por cada licencia, la
    // fila más reciente de SFEP_Licencia (la de jugador primero), que es la misma que daba la vista.
    // En los torneos de silla las licencias son las de silla (tipo S), que van primero: el mismo número puede ser el de la
    // licencia de jugador/a de otra persona, de otra federación.
    // Las licencias se cargan antes en @Lic (las de las parejas o las de los jugadores de los equipos).
    // IdLicencia se compara con la licencia como TEXTO (varchar): si la columna es de texto, compararla con un int la
    // convertía fila a fila (sin índice, SFEP_Licencia entera por cada licencia: con los cientos de jugadores de una copa
    // por equipos pasaba de 30 s); si es numérica, el texto se convierte a número y también usa el índice.
    // Una sola pasada por conjuntos (ROW_NUMBER, válido en compatibilidad 100) y no un TOP (1) por licencia: con un
    // CROSS APPLY por licencia, si SFEP_Licencia no tiene un índice útil por IdLicencia se recorría la tabla entera una vez
    // por jugador (cientos en una copa por equipos o un máster de menores) y se pasaba de los 30 s. OPTION (RECOMPILE) hace
    // que el optimizador vea cuántas licencias hay de verdad en @Lic (sin él, supone 1 fila y elige bucles anidados).
    private const string FederacionesDeLicencias = """
        DECLARE @Fed TABLE (Lic int NOT NULL PRIMARY KEY, Fed nvarchar(20) NULL);
        DECLARE @TipoLic char(1) = CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos AS ts WHERE ts.IdPrueba = @Id
            AND (UPPER(LTRIM(RTRIM(CAST(ts.Circuito AS nvarchar(60))))) = N'SILLA' OR UPPER(LTRIM(RTRIM(CAST(ts.ModalidadTorneo AS nvarchar(100))))) = N'SILLA'))
            THEN 'S' ELSE 'J' END;
        INSERT INTO @Fed (Lic, Fed)
        SELECT u.Lic, u.Fed
        FROM (SELECT k.Lic, CAST(f.Abreviatura AS nvarchar(20)) AS Fed,
                     ROW_NUMBER() OVER (PARTITION BY k.Lic ORDER BY CASE WHEN l.Tipo = @TipoLic THEN 0 WHEN l.Tipo = 'J' THEN 1 ELSE 2 END, l.[Año] DESC) AS Orden
              FROM @Lic AS k
              INNER JOIN SFEP_Licencia AS l ON l.IdLicencia = CAST(k.Lic AS varchar(20))
              INNER JOIN SFEP_Federaciones AS f ON l.Federacion = f.IdFederacion) AS u
        WHERE u.Orden = 1
        OPTION (RECOMPILE);
        """;

    private static readonly string Federaciones = $"""
        DECLARE @Lic TABLE (Lic int NOT NULL PRIMARY KEY);
        INSERT INTO @Lic (Lic)
        SELECT DISTINCT x.Lic
        FROM SFEP_Inscripciones AS i
        CROSS APPLY (SELECT {Entero("i.Jug1_Licencia")} AS Lic UNION ALL SELECT {Entero("i.Jug2_Licencia")}) AS x
        WHERE i.IdPrueba = @Id AND i.Borrado = 'N' AND x.Lic IS NOT NULL;
        {FederacionesDeLicencias}
        """;

    private static string Federacion(string licencia) => $"(SELECT fd.Fed FROM @Fed AS fd WHERE fd.Lic = {Entero(licencia)})";

    public async Task<InscritosTorneoDatos?> InscritosAsync(int idPrueba, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            {Torneo}
            {Desglose}
            {Federaciones}

            SELECT (CASE WHEN LTRIM(RTRIM(CAST(i.IdInsc AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(i.IdInsc AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(i.IdInsc AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(i.IdInsc AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(i.IdInsc AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(i.IdInsc AS nvarchar(60))))) END) AS IdInsc, CAST(i.Genero AS nvarchar(10)) AS Genero,
                   CAST(i.Categoria AS nvarchar(100)) AS Categoria, (CASE WHEN LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60))))) END) AS CatLiga,
                   (SELECT TOP (1) CAST(lg.Categoria AS nvarchar(200)) FROM SFEP_Torneos_Ligas AS lg
                    WHERE lg.IdCat = (CASE WHEN LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(i.CatLiga AS nvarchar(60))))) END)) AS CategoriaLiga,
                   {Decimal("i.PtPareja")} AS PtPareja, (CASE WHEN ISDATE(CAST(i.FechaInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, i.FechaInscripcion, 103) END) AS FechaInscripcion,
                   CAST(i.Jug1_Nombre AS nvarchar(200)) AS Jug1Nombre, CAST(i.Jug1_Apellido1 AS nvarchar(200)) AS Jug1Apellido1,
                   CAST(i.Jug1_Apellido2 AS nvarchar(200)) AS Jug1Apellido2, {Federacion("i.Jug1_Licencia")} AS Jug1Fed,
                   {Decimal("i.PtJug1")} AS PtJug1,
                   (CASE WHEN LTRIM(RTRIM(CAST(i.Jug2_Licencia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(i.Jug2_Licencia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(i.Jug2_Licencia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(i.Jug2_Licencia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(i.Jug2_Licencia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(i.Jug2_Licencia AS nvarchar(60))))) END) AS Jug2Licencia,
                   CAST(i.Jug2_Nombre AS nvarchar(200)) AS Jug2Nombre, CAST(i.Jug2_Apellido1 AS nvarchar(200)) AS Jug2Apellido1,
                   CAST(i.Jug2_Apellido2 AS nvarchar(200)) AS Jug2Apellido2, {Federacion("i.Jug2_Licencia")} AS Jug2Fed,
                   {Decimal("i.PtJug2")} AS PtJug2,
                   CAST(CASE WHEN UPPER(LTRIM(RTRIM(CAST(i.AceptaLOPDJug1 AS nvarchar(10))))) = N'S' THEN 1 ELSE 0 END AS bit) AS Jug1Firmado,
                   CAST(CASE WHEN UPPER(LTRIM(RTRIM(CAST(i.AceptaLOPDJug2 AS nvarchar(10))))) = N'S' THEN 1 ELSE 0 END AS bit) AS Jug2Firmado
            FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Id AND i.Borrado = 'N'
            ORDER BY i.IdInsc;

            -- Coach de las inscripciones (Camp_Parejas_Inscritos.asp?tipo=C): licencia de técnico tramitada del año del
            -- torneo y su ficha (como Coach_Autorizados). También el segundo coach de la pareja (Coach2, torneos de menores),
            -- con su propia firma. Una fila por licencia; acepta si lo hizo en alguna inscripción.
            -- Un guion es el formulario de la web actual enviado sin elegir nada: no ha aceptado.
            SELECT CAST(l.IdLicencia AS int) AS IdLicencia, MAX(CAST(fi.NombreCompleto AS nvarchar(300))) AS Nombre,
                   CAST(MAX(CASE WHEN UPPER(LTRIM(RTRIM(ISNULL(x.Lopd, N'')))) = N'S'
                                   OR LTRIM(RTRIM(ISNULL(x.Covid, N''))) NOT IN (N'', N'-') THEN 1 ELSE 0 END) AS bit) AS AceptaClausulas,
                   MIN(CASE WHEN x.Puesto = 1 THEN {Entero("i.IdInsc")} END) AS IdInsc,
                   MIN(CASE WHEN x.Puesto = 2 THEN {Entero("i.IdInsc")} END) AS IdInsc2
            FROM SFEP_Inscripciones AS i
            CROSS APPLY (
                SELECT 1 AS Puesto, {Entero("i.Coach")} AS Lic, CAST(i.AceptaLOPDCoach AS nvarchar(10)) AS Lopd, CAST(i.AceptaCOVIDCoach AS nvarchar(50)) AS Covid
                UNION ALL
                SELECT 2, {Entero("i.Coach2")}, CAST(i.AceptaLOPDCoach2 AS nvarchar(10)), CAST(i.AceptaCOVIDCoach2 AS nvarchar(50))) AS x
            INNER JOIN SFEP_Licencia AS l ON x.Lic = l.IdLicencia
            INNER JOIN SFEP_Fichas AS fi ON l.IdFicha = fi.IdFicha
            WHERE i.IdPrueba = @Id AND i.Borrado = 'N' AND x.Lic > 0 AND l.Tipo = 'T' AND l.Tramitado = 'S'
              AND l.[Año] = (SELECT TOP (1) t.[Año] FROM SFEP_Torneos AS t WHERE t.IdPrueba = @Id)
            GROUP BY l.IdLicencia;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        var torneo = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var desgloses = await LeerDesglosesAsync(lector).ConfigureAwait(false);
        var inscritos = (await lector.ReadAsync<FilaInscrito>().ConfigureAwait(false)).Select(f => new InscritoPublicoFila(
            f.IdInsc, f.Genero, f.Categoria, f.CatLiga, f.CategoriaLiga, f.PtPareja, f.FechaInscripcion,
            f.Jug1Nombre, f.Jug1Apellido1, f.Jug1Apellido2, f.Jug1Fed, f.PtJug1,
            f.Jug2Licencia, f.Jug2Nombre, f.Jug2Apellido1, f.Jug2Apellido2, f.Jug2Fed, f.PtJug2, f.Jug1Firmado, f.Jug2Firmado)).ToList();
        var coaches = (await lector.ReadAsync<FilaCoachInscrito>().ConfigureAwait(false))
            .Select(f => new CoachInscritoFila(f.IdLicencia, f.Nombre, f.AceptaClausulas, f.IdInsc ?? f.IdInsc2, f.IdInsc is null ? 2 : 1)).ToList();
        return torneo is null ? null : new InscritosTorneoDatos(torneo.ARecord(), desgloses, inscritos, coaches);
    }

    private sealed class FilaCoachInscrito
    {
        public int IdLicencia { get; set; }
        public string? Nombre { get; set; }
        public bool AceptaClausulas { get; set; }
        public int? IdInsc { get; set; }
        public int? IdInsc2 { get; set; }
    }

    /// <summary>
    /// Equipos inscritos de un torneo por equipos. Origen: Equipos_Listado.asp de la API antigua, con el NOMBRE del capitán/a
    /// (como el Excel de la web) y la licencia y categoría de cada jugador, pero SIN teléfono,
    /// email ni DNI (la fachada Legacy los sigue dando; esta cara pública no). El club, con LEFT JOIN: un equipo de una
    /// selección autonómica no es de ningún club y también sale. En ligas autonómicas o provinciales, <c>Equipo</c> es la
    /// federación (Camp_Equipos_Integrantes.asp la cruza con <c>SFEP_Federaciones.IdFederacion</c>): se leen las dos y decide la
    /// aplicación. La federación de cada jugador se calcula una vez para todas las licencias del torneo, como en los
    /// inscritos de parejas (sin la vista JugadorUltimoAno).
    /// </summary>
    public async Task<EquiposTorneoDatos?> EquiposAsync(int idPrueba, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            {Torneo}
            SELECT TOP (1) CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos FROM SFEP_Torneos AS t WHERE t.IdPrueba = @Id AND t.Borrado = 'N';
            -- Máximo de jugadores por equipo de cada género: Camp_Equipos_Equipo.asp pinta NumJugMax filas de jugador.
            SELECT CAST(d.Genero AS nvarchar(10)) AS Genero, {Entero("d.NumJugMax")} AS NumJugMax
            FROM SFEP_Torneos_Desglose AS d
            WHERE d.IdPrueba = @Id AND d.Borrado = 'N' AND d.Visible = 'S';

            DECLARE @Lic TABLE (Lic int NOT NULL PRIMARY KEY);
            INSERT INTO @Lic (Lic)
            SELECT DISTINCT x.Lic
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON j.IdEquipo = e.IdEquipo
            CROSS APPLY (SELECT {Entero("j.NumLicencia")} AS Lic) AS x
            WHERE e.IdPrueba = @Id AND e.Borrado = 'N' AND j.Borrado = 'N' AND x.Lic IS NOT NULL;
            {FederacionesDeLicencias}

            SELECT {Entero("e.IdEquipo")} AS IdEquipo, CAST(e.Genero AS nvarchar(10)) AS Genero,
                   CAST(e.NombreEquipo AS nvarchar(200)) AS NombreEquipo, CAST(c.Club AS nvarchar(300)) AS Club, {Decimal("e.Puntos")} AS Puntos,
                   {Entero("e.NumEquipo")} AS NumEquipo, {Entero("e.Grupo")} AS Grupo, {Entero("e.Grupo2")} AS Grupo2,
                   {Entero("e.PuntosInicio")} AS PuntosInicio, CAST(e.Aceptado AS nvarchar(10)) AS Aceptado,
                   CAST(co.Comunidad AS nvarchar(200)) AS Comunidad, CAST(fe.Federacion AS nvarchar(200)) AS Federacion,
                   CAST(e.Capitan AS nvarchar(300)) AS Capitan,
                   (CASE WHEN ISDATE(CAST(e.FechaInsc AS nvarchar(60))) = 1 THEN CONVERT(datetime, e.FechaInsc, 103) END) AS FechaInsc,
                   CAST(CASE WHEN e.FechaAceptacionCapitan IS NULL OR LTRIM(RTRIM(CAST(e.FechaAceptacionCapitan AS nvarchar(60)))) = N'' THEN 0 ELSE 1 END AS bit) AS CapitanFirmado
            FROM SFEP_Inscripciones_Equipos AS e
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = e.Equipo
            LEFT JOIN SFEP_Comunidades AS co ON co.IdComunidad = {Entero("c.Comunidad")}
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Equipo")}
            WHERE e.IdPrueba = @Id AND e.Borrado = 'N'
            ORDER BY e.IdEquipo;

            SELECT {Entero("j.IdEquipo")} AS IdEquipo, CAST(j.Nombre AS nvarchar(200)) AS Nombre,
                   CAST(j.Apellido1 AS nvarchar(200)) AS Apellido1, CAST(j.Apellido2 AS nvarchar(200)) AS Apellido2,
                   {Federacion("j.NumLicencia")} AS Federacion, {Decimal("j.Puntos")} AS Puntos,
                   {Entero("j.NumLicencia")} AS Licencia, CAST(j.Categoria AS nvarchar(50)) AS Categoria, {Entero("j.IdTJ")} AS IdTJ,
                   CAST(CASE WHEN j.FechaAceptacion IS NULL OR LTRIM(RTRIM(CAST(j.FechaAceptacion AS nvarchar(60)))) = N'' THEN 0 ELSE 1 END AS bit) AS Firmado
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON j.IdEquipo = e.IdEquipo
            WHERE e.IdPrueba = @Id AND e.Borrado = 'N' AND j.Borrado = 'N'
            ORDER BY j.IdEquipo, j.IdTj;

            -- Coach de cada equipo (Coach a Coach5), como Camp_Equipos_Integrantes.asp: nombre de la ficha de técnico,
            -- licencia de técnico tramitada del año del torneo, Registro Nacional de Técnicos y si ha firmado.
            SELECT {Entero("e.IdEquipo")} AS IdEquipo, x.Orden,
                   (SELECT TOP (1) CAST(f.NombreCompleto AS nvarchar(300)) FROM SFEP_Fichas AS f WHERE f.LicenciaTecnico = x.Lic) AS Nombre,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Licencia AS l
                                          WHERE l.IdLicencia = x.Lic AND l.Tipo = 'T' AND l.Tramitado = 'S'
                                            AND l.[Año] = (SELECT TOP (1) t.[Año] FROM SFEP_Torneos AS t WHERE t.IdPrueba = @Id))
                             THEN 1 ELSE 0 END AS bit) AS LicenciaAlDia,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Fichas AS f
                                          WHERE f.LicenciaTecnico = x.Lic AND UPPER(LTRIM(RTRIM(CAST(f.AutorizacionLOPDTecnico AS nvarchar(10))))) = N'S')
                             THEN 1 ELSE 0 END AS bit) AS RegistroTecnicos,
                   CAST(CASE WHEN x.Firma IS NULL OR LTRIM(RTRIM(x.Firma)) = N'' THEN 0 ELSE 1 END AS bit) AS Firmado
            FROM SFEP_Inscripciones_Equipos AS e
            CROSS APPLY (VALUES
                (1, {Entero("e.Coach")}, CAST(e.FechaAceptacionCoach AS nvarchar(60))),
                (2, {Entero("e.Coach2")}, CAST(e.FechaAceptacionCoach2 AS nvarchar(60))),
                (3, {Entero("e.Coach3")}, CAST(e.FechaAceptacionCoach3 AS nvarchar(60))),
                (4, {Entero("e.Coach4")}, CAST(e.FechaAceptacionCoach4 AS nvarchar(60))),
                (5, {Entero("e.Coach5")}, CAST(e.FechaAceptacionCoach5 AS nvarchar(60)))) AS x (Orden, Lic, Firma)
            WHERE e.IdPrueba = @Id AND e.Borrado = 'N' AND x.Lic > 0
            ORDER BY e.IdEquipo, x.Orden;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        var torneo = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var clase = (await lector.ReadAsync<string?>().ConfigureAwait(false)).FirstOrDefault();
        // Si un género tiene varias filas en el desglose (categorías de menores), el mayor máximo.
        var maximos = (await lector.ReadAsync<FilaMaxJugadores>().ConfigureAwait(false))
            .Where(m => !string.IsNullOrWhiteSpace(m.Genero) && m.NumJugMax is > 0)
            .GroupBy(m => m.Genero!.Trim().ToUpperInvariant(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Max(m => m.NumJugMax!.Value), StringComparer.Ordinal);
        var equipos = (await lector.ReadAsync<FilaEquipoInscrito>().ConfigureAwait(false))
            .Where(e => e.IdEquipo is not null)
            .Select(e => new EquipoInscritoFila(
                e.IdEquipo!.Value, e.Genero, e.NombreEquipo, e.Club, e.Puntos, e.NumEquipo, e.Grupo, e.Grupo2, e.PuntosInicio, e.Aceptado,
                e.Comunidad, e.Federacion, e.Capitan, e.FechaInsc, e.CapitanFirmado)).ToList();
        var jugadores = (await lector.ReadAsync<FilaJugadorEquipo>().ConfigureAwait(false))
            .Where(j => j.IdEquipo is not null)
            .Select(j => new JugadorEquipoPublicoFila(j.IdEquipo!.Value, j.Nombre, j.Apellido1, j.Apellido2, j.Federacion, j.Puntos, j.Licencia, j.Categoria, j.IdTJ, j.Firmado)).ToList();
        var coaches = (await lector.ReadAsync<FilaCoachEquipo>().ConfigureAwait(false))
            .Where(c => c.IdEquipo is not null)
            .Select(c => new CoachEquipoFila(c.IdEquipo!.Value, c.Orden, c.Nombre, c.LicenciaAlDia, c.RegistroTecnicos, c.Firmado)).ToList();
        return torneo is null ? null : new EquiposTorneoDatos(torneo.ARecord(), equipos, jugadores, clase, maximos, coaches);
    }

    private sealed class FilaCoachEquipo
    {
        public int? IdEquipo { get; set; }
        public int Orden { get; set; }
        public string? Nombre { get; set; }
        public bool LicenciaAlDia { get; set; }
        public bool RegistroTecnicos { get; set; }
        public bool Firmado { get; set; }
    }

    private sealed class FilaMaxJugadores
    {
        public string? Genero { get; set; }
        public int? NumJugMax { get; set; }
    }

    private sealed class FilaEquipoInscrito
    {
        public int? IdEquipo { get; set; }
        public string? Genero { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Club { get; set; }
        public decimal? Puntos { get; set; }
        public int? NumEquipo { get; set; }
        public int? Grupo { get; set; }
        public int? Grupo2 { get; set; }
        public int? PuntosInicio { get; set; }
        public string? Aceptado { get; set; }
        public string? Comunidad { get; set; }
        public string? Federacion { get; set; }
        public string? Capitan { get; set; }
        public DateTime? FechaInsc { get; set; }
        public bool CapitanFirmado { get; set; }
    }

    private sealed class FilaJugadorEquipo
    {
        public int? IdEquipo { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Federacion { get; set; }
        public decimal? Puntos { get; set; }
        public int? Licencia { get; set; }
        public string? Categoria { get; set; }
        public int? IdTJ { get; set; }
        public bool Firmado { get; set; }
    }

    public async Task<CuadrosTorneoDatos?> CuadrosAsync(int idPrueba, CancellationToken ct)
    {
        // Las líneas y los jugadores se unen al torneo por IdTorneo + IdFederacion, como en el ASP; los nombres, horarios
        // y resultados por IdPrueba.
        var sql = $"""
            DECLARE @IdTorneo int, @IdFed int;
            SELECT TOP (1) @IdTorneo = (CASE WHEN LTRIM(RTRIM(CAST(IdTorneo AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(IdTorneo AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(IdTorneo AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(IdTorneo AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(IdTorneo AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(IdTorneo AS nvarchar(60))))) END), @IdFed = (CASE WHEN LTRIM(RTRIM(CAST(IdFederacion AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(IdFederacion AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(IdFederacion AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(IdFederacion AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(IdFederacion AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(IdFederacion AS nvarchar(60))))) END)
            FROM SFEP_Torneos WHERE IdPrueba = @Id AND Borrado = 'N';

            {Torneo}
            {Desglose}

            -- Cuadros distintos en su orden de presentación: categoría (SFEP_Categorias), género, orden del cuadro
            -- (SFEP_Torneos_OrdenCuadros), nivel y nombre. Los que no están en esas tablas, al final.
            SELECT CAST(c.Genero AS nvarchar(10)) AS Genero, CAST(c.Categoria AS nvarchar(100)) AS Categoria,
                   CAST(c.Cuadro AS nvarchar(50)) AS Cuadro, (CASE WHEN LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60))))) END) AS Nivel
            FROM SFEP_Torneos_Cuadros AS c
            OUTER APPLY (SELECT MIN((CASE WHEN LTRIM(RTRIM(CAST(ca.Categoria AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(ca.Categoria AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(ca.Categoria AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(ca.Categoria AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(ca.Categoria AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(ca.Categoria AS nvarchar(60))))) END)) AS Orden FROM SFEP_Categorias AS ca WHERE ca.TextoCategoria = c.Categoria) AS oc
            OUTER APPLY (SELECT MIN(o.Id) AS Orden FROM SFEP_Torneos_OrdenCuadros AS o WHERE o.Cuadro = c.Cuadro AND o.Nivel = c.Nivel) AS oo
            WHERE c.IdTorneo = @IdTorneo AND c.IdFederacion = @IdFed
            GROUP BY c.Genero, c.Categoria, c.Cuadro, c.Nivel, oc.Orden, oo.Orden
            ORDER BY CASE WHEN oc.Orden IS NULL THEN 1 ELSE 0 END, oc.Orden, c.Categoria,
                     CASE c.Genero WHEN 'M' THEN 1 WHEN 'F' THEN 2 WHEN 'X' THEN 3 ELSE 4 END,
                     CASE WHEN oo.Orden IS NULL THEN 1 ELSE 0 END, oo.Orden, (CASE WHEN LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60))))) END), c.Cuadro;

            SELECT CAST(c.Genero AS nvarchar(10)) AS Genero, CAST(c.Categoria AS nvarchar(100)) AS Categoria,
                   CAST(c.Cuadro AS nvarchar(50)) AS Cuadro, (CASE WHEN LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Nivel AS nvarchar(60))))) END) AS Nivel,
                   (CASE WHEN LTRIM(RTRIM(CAST(c.Avance AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Avance AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Avance AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Avance AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Avance AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Avance AS nvarchar(60))))) END) AS Avance, (CASE WHEN LTRIM(RTRIM(CAST(c.Posicion AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Posicion AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Posicion AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Posicion AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Posicion AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Posicion AS nvarchar(60))))) END) AS Posicion, (CASE WHEN LTRIM(RTRIM(CAST(c.Pareja AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Pareja AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Pareja AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Pareja AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Pareja AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Pareja AS nvarchar(60))))) END) AS Pareja,
                   CAST(c.CDS AS nvarchar(10)) AS Cds, CAST(c.Letra AS nvarchar(10)) AS Letra, CAST(c.Exento AS nvarchar(10)) AS Exento
            FROM SFEP_Torneos_Cuadros AS c
            WHERE c.IdTorneo = @IdTorneo AND c.IdFederacion = @IdFed
            ORDER BY c.Genero, c.Categoria, c.Cuadro, c.Nivel, c.Avance, c.Posicion;

            SELECT CAST(j.Genero AS nvarchar(10)) AS Genero, CAST(j.Categoria AS nvarchar(100)) AS Categoria,
                   (CASE WHEN LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60))))) END) AS NumPareja, (CASE WHEN LTRIM(RTRIM(CAST(j.OrdenPareja AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(j.OrdenPareja AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(j.OrdenPareja AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(j.OrdenPareja AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(j.OrdenPareja AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(j.OrdenPareja AS nvarchar(60))))) END) AS OrdenPareja,
                   CAST(j.Jugador AS nvarchar(300)) AS Jugador
            FROM SFEP_Torneos_Jugadores AS j
            WHERE j.Torneo = @IdTorneo AND j.IdFederacion = @IdFed AND (CASE WHEN LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(j.NumPareja AS nvarchar(60))))) END) IS NOT NULL
            ORDER BY j.Genero, j.Categoria, j.NumPareja, j.OrdenPareja;

            SELECT (CASE WHEN LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60))))) END) AS NumEquipo, CAST(e.Equipo AS nvarchar(300)) AS Equipo
            FROM SFEP_Torneos_Equipos AS e
            WHERE e.Torneo = @IdTorneo AND e.IdFederacion = @IdFed AND (CASE WHEN LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(e.NumEquipo AS nvarchar(60))))) END) IS NOT NULL
            ORDER BY e.NumEquipo;

            SELECT CAST(n.Genero AS nvarchar(10)) AS Genero, CAST(n.Categoria AS nvarchar(100)) AS Categoria,
                   CAST(n.Cuadro AS nvarchar(50)) AS Cuadro, (CASE WHEN LTRIM(RTRIM(CAST(n.Nivel AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(n.Nivel AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(n.Nivel AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(n.Nivel AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(n.Nivel AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(n.Nivel AS nvarchar(60))))) END) AS Nivel, CAST(n.Nombre AS nvarchar(300)) AS Nombre
            FROM SFEP_Torneos_Cuadros_Nombres AS n
            WHERE n.IdPrueba = @Id
            ORDER BY n.Genero, n.Categoria, n.Cuadro, n.Nivel, n.Nombre;

            -- Categorías de liga usadas como categoría de algún cuadro (el título lleva su nombre).
            SELECT (CASE WHEN LTRIM(RTRIM(CAST(lg.IdCat AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(lg.IdCat AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(lg.IdCat AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(lg.IdCat AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(lg.IdCat AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(lg.IdCat AS nvarchar(60))))) END) AS IdCat, CAST(lg.Categoria AS nvarchar(200)) AS Categoria
            FROM SFEP_Torneos_Ligas AS lg
            WHERE lg.IdCat IN (SELECT (CASE WHEN LTRIM(RTRIM(CAST(c.Categoria AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(c.Categoria AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(c.Categoria AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(c.Categoria AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(c.Categoria AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(c.Categoria AS nvarchar(60))))) END) FROM SFEP_Torneos_Cuadros AS c
                               WHERE c.IdTorneo = @IdTorneo AND c.IdFederacion = @IdFed);

            -- Solo horarios visibles (como Cuadro.asp para cualquier integrador y la web pública).
            SELECT CAST(h.Genero AS nvarchar(10)) AS Genero, CAST(h.Categoria AS nvarchar(100)) AS Categoria,
                   CAST(h.Cuadro AS nvarchar(50)) AS Cuadro, (CASE WHEN LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(60))))) END) AS Nivel,
                   (CASE WHEN LTRIM(RTRIM(CAST(h.Avance AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(h.Avance AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(h.Avance AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(h.Avance AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(h.Avance AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(h.Avance AS nvarchar(60))))) END) AS Avance, (CASE WHEN LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(60))))) END) AS Posicion,
                   (CASE WHEN LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60))))) END) AS IdPartido, (CASE WHEN ISDATE(CAST(h.Dia AS nvarchar(60))) = 1 THEN CONVERT(datetime, h.Dia, 103) END) AS Dia,
                   CAST(h.Lugar AS nvarchar(300)) AS Lugar, CAST(h.Pista AS nvarchar(100)) AS Pista,
                   CAST(h.Obs AS nvarchar(300)) AS Obs, CAST(h.VS AS nvarchar(10)) AS Vs
            FROM SFEP_Torneos_Horarios AS h
            WHERE h.IdPrueba = @Id AND h.Visible = 'S'
            ORDER BY h.Genero, h.Categoria, h.Cuadro, h.Nivel, h.Avance, h.Posicion, h.Dia DESC;

            SELECT CAST(r.Genero AS nvarchar(10)) AS Genero, CAST(r.Categoria AS nvarchar(100)) AS Categoria,
                   CAST(r.Cuadro AS nvarchar(50)) AS Cuadro, (CASE WHEN LTRIM(RTRIM(CAST(r.Nivel AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(r.Nivel AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(r.Nivel AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(r.Nivel AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(r.Nivel AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(r.Nivel AS nvarchar(60))))) END) AS Nivel,
                   (CASE WHEN LTRIM(RTRIM(CAST(r.Avance AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(r.Avance AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(r.Avance AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(r.Avance AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(r.Avance AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(r.Avance AS nvarchar(60))))) END) AS Avance, (CASE WHEN LTRIM(RTRIM(CAST(r.Posicion AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(r.Posicion AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(r.Posicion AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(r.Posicion AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(r.Posicion AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(r.Posicion AS nvarchar(60))))) END) AS Posicion,
                   (CASE WHEN LTRIM(RTRIM(CAST(r.IdPartido AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(r.IdPartido AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(r.IdPartido AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(r.IdPartido AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(r.IdPartido AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(r.IdPartido AS nvarchar(60))))) END) AS IdPartido, CAST(r.Resultado AS nvarchar(300)) AS Resultado,
                   CAST(r.GanaPareja1 AS nvarchar(10)) AS GanaPareja1, CAST(r.GanaPareja2 AS nvarchar(10)) AS GanaPareja2,
                   CAST(r.ObsEquipo1 AS nvarchar(300)) AS ObsEquipo1, CAST(r.ObsEquipo2 AS nvarchar(300)) AS ObsEquipo2
            FROM SFEP_Torneos_Resultados AS r
            WHERE r.IdPrueba = @Id
            ORDER BY r.Genero, r.Categoria, r.Cuadro, r.Nivel, r.Avance, r.Posicion, r.IdPartido DESC;

            -- Partidos de cada eliminatoria por equipos (EquiposEnfrentamientos.asp): parejas y sets. Solo el nombre de cada
            -- jugador (de su ficha; sin ficha, sin nombre), nunca la licencia. En los torneos por parejas no hay filas.
            SELECT CAST(p.Genero AS nvarchar(10)) AS Genero, CAST(p.Categoria AS nvarchar(100)) AS Categoria,
                   CAST(p.Cuadro AS nvarchar(50)) AS Cuadro, {SqlTolerante.Entero("p.Nivel")} AS Nivel,
                   {SqlTolerante.Entero("p.Avance")} AS Avance, {SqlTolerante.Entero("p.Posicion")} AS Posicion,
                   {SqlTolerante.Entero("p.Partido")} AS Partido, {SqlTolerante.Entero("p.Equipo1")} AS Equipo1, {SqlTolerante.Entero("p.Equipo2")} AS Equipo2,
                   f1.Jugador AS Jugador1Equipo1, f2.Jugador AS Jugador2Equipo1, f3.Jugador AS Jugador1Equipo2, f4.Jugador AS Jugador2Equipo2,
                   {SqlTolerante.Entero("p.Set1_Equipo1")} AS Set1Equipo1, {SqlTolerante.Entero("p.Set1_Equipo2")} AS Set1Equipo2,
                   {SqlTolerante.Entero("p.Set2_Equipo1")} AS Set2Equipo1, {SqlTolerante.Entero("p.Set2_Equipo2")} AS Set2Equipo2,
                   {SqlTolerante.Entero("p.Set3_Equipo1")} AS Set3Equipo1, {SqlTolerante.Entero("p.Set3_Equipo2")} AS Set3Equipo2,
                   CAST(p.Obs_Equipo1 AS nvarchar(200)) AS ObsEquipo1, CAST(p.Obs_Equipo2 AS nvarchar(200)) AS ObsEquipo2,
                   CAST(p.GanaPareja1 AS nvarchar(10)) AS GanaPareja1, CAST(p.GanaPareja2 AS nvarchar(10)) AS GanaPareja2
            FROM SFEP_Torneos_ResultadosEquipos AS p
            {FichaDe("f1", "p.Equipo1_Lic1")}
            {FichaDe("f2", "p.Equipo1_Lic2")}
            {FichaDe("f3", "p.Equipo2_Lic1")}
            {FichaDe("f4", "p.Equipo2_Lic2")}
            WHERE p.IdPrueba = @Id
            ORDER BY p.Genero, p.Categoria, p.Cuadro, p.Nivel, p.Avance, p.Posicion, p.Partido;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        var torneo = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var desgloses = await LeerDesglosesAsync(lector).ConfigureAwait(false);
        var cuadros = (await lector.ReadAsync<FilaClave>().ConfigureAwait(false))
            .Select(f => new CuadroTorneoClaveFila(f.Genero, f.Categoria, f.Cuadro, f.Nivel)).ToList();
        var lineas = (await lector.ReadAsync<FilaLinea>().ConfigureAwait(false)).Select(f => new LineaTorneoFila(
            f.Genero, f.Categoria, f.Cuadro, f.Nivel, f.Avance, f.Posicion, f.Pareja, f.Cds, f.Letra, f.Exento)).ToList();
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false))
            .Select(f => new JugadorCuadroFila(f.Genero, f.Categoria, f.NumPareja, f.OrdenPareja, f.Jugador)).ToList();
        var equipos = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).Select(f => new EquipoFila(f.NumEquipo, f.Equipo)).ToList();
        var nombres = (await lector.ReadAsync<FilaNombre>().ConfigureAwait(false))
            .Select(f => new NombreCuadroFila(f.Genero, f.Categoria, f.Cuadro, f.Nivel, f.Nombre)).ToList();
        var categoriasLiga = (await lector.ReadAsync<FilaCategoriaLiga>().ConfigureAwait(false))
            .Where(f => f.IdCat is not null && f.Categoria is not null)
            .GroupBy(f => f.IdCat!.Value).ToDictionary(g => g.Key, g => g.First().Categoria!);
        var horarios = (await lector.ReadAsync<FilaHorario>().ConfigureAwait(false)).Select(f => new HorarioTorneoFila(
            f.Genero, f.Categoria, f.Cuadro, f.Nivel, f.Avance, f.Posicion, f.IdPartido, f.Dia, f.Lugar, f.Pista, f.Obs, f.Vs)).ToList();
        var resultados = (await lector.ReadAsync<FilaResultado>().ConfigureAwait(false)).Select(f => new ResultadoTorneoFila(
            f.Genero, f.Categoria, f.Cuadro, f.Nivel, f.Avance, f.Posicion, f.IdPartido, f.Resultado, f.GanaPareja1, f.GanaPareja2,
            f.ObsEquipo1, f.ObsEquipo2)).ToList();
        var partidosEquipos = (await lector.ReadAsync<FilaPartidoEquipos>().ConfigureAwait(false)).Select(f => new PartidoEquiposFila(
            f.Genero, f.Categoria, f.Cuadro, f.Nivel, f.Avance, f.Posicion, f.Partido, f.Equipo1, f.Equipo2,
            f.Jugador1Equipo1, f.Jugador2Equipo1, f.Jugador1Equipo2, f.Jugador2Equipo2,
            f.Set1Equipo1, f.Set1Equipo2, f.Set2Equipo1, f.Set2Equipo2, f.Set3Equipo1, f.Set3Equipo2,
            f.ObsEquipo1, f.ObsEquipo2, f.GanaPareja1, f.GanaPareja2)).ToList();

        return torneo is null ? null : new CuadrosTorneoDatos(
            torneo.ARecord(), desgloses, cuadros, lineas, jugadores, equipos, nombres, categoriasLiga, horarios, resultados, partidosEquipos);
    }

    /// <summary>Nombre completo de la ficha de una licencia (la primera si está repetida); sin ficha, NULL.</summary>
    private static string FichaDe(string alias, string licencia) => $"""
        OUTER APPLY (SELECT TOP (1) LTRIM(RTRIM(ISNULL(CAST(fi.Nombre AS nvarchar(100)), N'') + N' ' + ISNULL(CAST(fi.Apellido1 AS nvarchar(100)), N'')
                                + N' ' + ISNULL(CAST(fi.Apellido2 AS nvarchar(100)), N''))) AS Jugador
                     FROM SFEP_Fichas AS fi WHERE fi.LicenciaJugador = {SqlTolerante.Entero(licencia)} ORDER BY fi.IdFicha) AS {alias}
        """;

    private static async Task<IReadOnlyList<DesgloseFila>> LeerDesglosesAsync(SqlMapper.GridReader lector)
    {
        var filas = await lector.ReadAsync().ConfigureAwait(false);
        return [.. filas.Cast<IDictionary<string, object>>().Select(f =>
            new DesgloseFila(f.ToDictionary(c => c.Key, c => (object?)c.Value, StringComparer.OrdinalIgnoreCase)))];
    }

    private sealed class FilaTorneo
    {
        public int IdPrueba { get; set; }
        public string? Visible { get; set; }
        public string? VerCuadros { get; set; }
        public string? TipoTorneo { get; set; }
        public string? ModalidadTorneo { get; set; }
        public int? MinutosTopeAlineaciones { get; set; }
        public int? Provincia { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FinInscripcion { get; set; }

        public TorneoCompeticionFila ARecord() => new(IdPrueba, Visible, VerCuadros, TipoTorneo, ModalidadTorneo, FechaInicio, FinInscripcion, MinutosTopeAlineaciones, Provincia);
    }

    private sealed class FilaInscrito
    {
        public int IdInsc { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public int? CatLiga { get; set; }
        public string? CategoriaLiga { get; set; }
        public decimal? PtPareja { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public string? Jug1Nombre { get; set; }
        public string? Jug1Apellido1 { get; set; }
        public string? Jug1Apellido2 { get; set; }
        public string? Jug1Fed { get; set; }
        public decimal? PtJug1 { get; set; }
        public int? Jug2Licencia { get; set; }
        public string? Jug2Nombre { get; set; }
        public string? Jug2Apellido1 { get; set; }
        public string? Jug2Apellido2 { get; set; }
        public string? Jug2Fed { get; set; }
        public decimal? PtJug2 { get; set; }
        public bool Jug1Firmado { get; set; }
        public bool Jug2Firmado { get; set; }
    }

    private sealed class FilaClave
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
    }

    private sealed class FilaLinea
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public int? Pareja { get; set; }
        public string? Cds { get; set; }
        public string? Letra { get; set; }
        public string? Exento { get; set; }
    }

    private sealed class FilaJugador
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public int NumPareja { get; set; }
        public int? OrdenPareja { get; set; }
        public string? Jugador { get; set; }
    }

    private sealed class FilaEquipo
    {
        public int NumEquipo { get; set; }
        public string? Equipo { get; set; }
    }

    private sealed class FilaNombre
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public string? Nombre { get; set; }
    }

    private sealed class FilaCategoriaLiga
    {
        public int? IdCat { get; set; }
        public string? Categoria { get; set; }
    }

    private sealed class FilaHorario
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public int? IdPartido { get; set; }
        public DateTime? Dia { get; set; }
        public string? Lugar { get; set; }
        public string? Pista { get; set; }
        public string? Obs { get; set; }
        public string? Vs { get; set; }
    }

    private sealed class FilaResultado
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public int? IdPartido { get; set; }
        public string? Resultado { get; set; }
        public string? GanaPareja1 { get; set; }
        public string? GanaPareja2 { get; set; }
        public string? ObsEquipo1 { get; set; }
        public string? ObsEquipo2 { get; set; }
    }

    private sealed class FilaPartidoEquipos
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public int? Partido { get; set; }
        public int? Equipo1 { get; set; }
        public int? Equipo2 { get; set; }
        public string? Jugador1Equipo1 { get; set; }
        public string? Jugador2Equipo1 { get; set; }
        public string? Jugador1Equipo2 { get; set; }
        public string? Jugador2Equipo2 { get; set; }
        public int? Set1Equipo1 { get; set; }
        public int? Set1Equipo2 { get; set; }
        public int? Set2Equipo1 { get; set; }
        public int? Set2Equipo2 { get; set; }
        public int? Set3Equipo1 { get; set; }
        public int? Set3Equipo2 { get; set; }
        public string? ObsEquipo1 { get; set; }
        public string? ObsEquipo2 { get; set; }
        public string? GanaPareja1 { get; set; }
        public string? GanaPareja2 { get; set; }
    }
}
