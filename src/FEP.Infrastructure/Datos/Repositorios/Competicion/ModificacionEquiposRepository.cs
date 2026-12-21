using System.Data.Common;
using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Modificar un equipo inscrito. Origen: Camp_Equipos_Equipo_Modificar.asp (lectura), datoobs.asp, datocategoria.asp,
/// datotecnicoobs.asp y datocapitanobs.asp (comprobaciones) y Camp_Equipos_Equipo_Intro.asp con <c>accion=modificar</c>
/// (guardado). Lectura tolerante (sin TRY_CONVERT: la BD está en compatibilidad 100) y todo con parámetros. A diferencia del
/// ASP, los jugadores que siguen en el equipo no se borran y vuelven a crear: conservan su fila (puntos y autorizaciones).
/// </summary>
internal sealed partial class ModificacionEquiposRepository(IDbConnectionFactory conexiones) : IModificacionEquiposRepository
{
    /// <summary>Lo que escribía el ASP en <c>QuienMod</c> al modificar desde la web.</summary>
    private const int QuienModWeb = 48;

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    private static string Decimal(string columna)
    {
        var v = $"REPLACE(LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))), ',', '.')";
        return $"(CASE WHEN {v} LIKE '%[0-9]%' AND {v} NOT LIKE '%[^0-9.-]%' AND {v} NOT LIKE '%.%.%' AND {v} NOT LIKE '_%-%' AND LEN({v}) <= 18 THEN CONVERT(decimal(18, 4), {v}) END)";
    }

    private static string Texto(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    /// <summary>
    /// Torneo del circuito de silla de ruedas (<c>t</c>), como Camp_Equipos_Equipo.asp (<c>Circuito = SILLA</c>) o por su modalidad:
    /// sus jugadores/as van con la licencia de silla.
    /// </summary>
    private static readonly string Silla = $"{Texto("t.Circuito", 60)} = N'SILLA' OR {Texto("t.ModalidadTorneo", 100)} = N'SILLA'";

    /// <summary>Ranking de silla de ruedas (<c>SFEP_RankingFinal.TipoRanking</c>): de él salen los puntos, como datopuntossilla.asp.</summary>
    private const int RankingSilla = 15;

    /// <summary>Nombre completo de una ficha (<c>f</c>): <c>NombreCompleto</c> o, si no lo tiene, nombre y apellidos.</summary>
    private static readonly string NombreFicha =
        $"COALESCE(NULLIF({Texto("f.NombreCompleto", 300)}, N''), LTRIM(RTRIM(COALESCE({Texto("f.Nombre", 100)}, N'') + N' ' + COALESCE({Texto("f.Apellido1", 100)}, N'') + N' ' + COALESCE({Texto("f.Apellido2", 100)}, N''))))";

    public async Task<EquipoEdicionFila?> EquipoAsync(int id, CancellationToken ct)
    {
        var coaches = string.Join(", ", new[] { "Coach", "Coach2", "Coach3", "Coach4", "Coach5" }
            .Select((c, i) => $"({(i + 1).ToString(CultureInfo.InvariantCulture)}, {Entero("e." + c)})"));
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT e.IdEquipo AS Id, t.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                   {Fecha("t.FechaInscripcion")} AS FinInscripcion, {Texto("e.Aleatorio", 100)} AS Codigo,
                   CAST(e.Genero AS nvarchar(10)) AS Genero, CAST(e.NombreEquipo AS nvarchar(200)) AS NombreEquipo,
                   CAST(c.Club AS nvarchar(300)) AS Club, CAST(fe.Federacion AS nvarchar(200)) AS Federacion,
                   {Entero("e.NumEquipo")} AS NumEquipo, CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos,
                   CAST(CASE WHEN {EsCopa} OR {Texto("e.Grupo2", 60)} <> '' THEN 1 ELSE 0 END AS bit) AS Copa,
                   {Entero("e.Grupo2")} AS FederacionCopa, {Entero("fg.Comunidad")} AS ComunidadCopa, {Entero("e.PuntosInicio")} AS CategoriaCopa,
                   CAST(0 AS bit) AS OtroProceso,
                   CAST(CASE WHEN {Silla} THEN 1 ELSE 0 END AS bit) AS Silla,
                   {Texto("t.ModalidadTorneo", 100)} AS Modalidad,
                   CAST(t.Empresas AS nvarchar(10)) AS Empresas, CAST(t.TecnicoCapitan AS nvarchar(10)) AS TecnicoCapitan,
                   {Texto("e.Equipo", 20)} AS Equipo, {Entero("fe.Comunidad")} AS ComunidadFederacion, {Entero("e.IdAcceso")} AS IdAcceso,
                   CAST(e.TipolicCapitan AS nvarchar(10)) AS TipoLicenciaCapitan, {Entero("e.LicenciaCapitan")} AS LicenciaCapitan,
                   CAST(e.Capitan AS nvarchar(300)) AS Capitan, CAST(e.Telefono AS nvarchar(60)) AS Telefono,
                   CAST(e.Email AS nvarchar(300)) AS Email, CAST(e.Observaciones AS nvarchar(max)) AS Observaciones,
                   (SELECT TOP (1) CAST(a.Email AS nvarchar(300)) FROM SFEP_TorneosEquipos_Acesso AS a
                    WHERE a.IdPrueba = e.IdPrueba AND a.Borrado = 'N' AND {Texto("a.DNI", 30)} = {Texto("e.Quien", 30)}) AS EmailResponsable
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = e.Equipo
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Equipo")}
            LEFT JOIN SFEP_Federaciones AS fg ON fg.IdFederacion = {Entero("e.Grupo2")}
            WHERE e.IdEquipo = @Id AND e.Borrado = 'N' AND t.Borrado = 'N';

            SELECT x.Licencia,
                   (SELECT TOP (1) {NombreFicha} FROM SFEP_Licencia AS l INNER JOIN SFEP_Fichas AS f ON f.IdFicha = l.IdFicha
                    WHERE l.IdLicencia = x.Licencia AND l.Tipo = 'T' ORDER BY l.[Año] DESC) AS Nombre
            FROM SFEP_Inscripciones_Equipos AS e
            CROSS APPLY (VALUES {coaches}) AS x(Orden, Licencia)
            WHERE e.IdEquipo = @Id AND x.Licencia > 0
            ORDER BY x.Orden;

            SELECT {Entero("j.NumLicencia")} AS Licencia, CAST(j.Nombre AS nvarchar(100)) AS Nombre,
                   CAST(j.Apellido1 AS nvarchar(100)) AS Apellido1, CAST(j.Apellido2 AS nvarchar(100)) AS Apellido2,
                   CAST(j.Categoria AS nvarchar(50)) AS Categoria, {Decimal("j.Puntos")} AS Puntos, {Texto("j.ObsSelecciones", 50)} AS Opcion
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo = @Id AND j.Borrado = 'N'
            ORDER BY j.IdTJ;

            SELECT {Entero("d.NumJugMin")} AS NumJugMin, {Entero("d.NumJugMax")} AS NumJugMax,
                   {Entero("d.NumJugadoresPuntuan")} AS NumJugadoresPuntuan, {Entero("d.AnoMin")} AS AnoMin, {Entero("d.AnoMax")} AS AnoMax,
                   CAST(d.Comunitarios AS nvarchar(10)) AS Comunitarios, CAST(d.Residentes AS nvarchar(10)) AS Residentes,
                   CAST(d.Extranjeros AS nvarchar(10)) AS Extranjeros
            FROM SFEP_Torneos_Desglose AS d
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdPrueba = d.IdPrueba
            WHERE e.IdEquipo = @Id AND d.Borrado = 'N' AND d.Visible = 'S' AND {Texto("d.Genero", 10)} = {Texto("e.Genero", 10)};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        var f = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).FirstOrDefault();
        var tecnicos = (await lector.ReadAsync<FilaTecnico>().ConfigureAwait(false)).ToList();
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false)).ToList();
        var desglose = (await lector.ReadAsync<FilaDesglose>().ConfigureAwait(false)).ToList();
        return f is null ? null : new(
            f.Id, f.IdTorneo, f.Torneo, f.FinInscripcion, f.Codigo, f.Genero, f.NombreEquipo, f.Club, f.Federacion, f.NumEquipo,
            f.ClaseEquipos, f.Copa, f.OtroProceso, f.Empresas, f.TecnicoCapitan, f.Equipo, f.ComunidadFederacion, f.IdAcceso,
            f.TipoLicenciaCapitan, f.LicenciaCapitan, f.Capitan, f.Telefono, f.Email, f.Observaciones,
            [.. tecnicos.Where(t => t.Licencia is > 0).Select(t => new TecnicoEquipoFila(t.Licencia!.Value, t.Nombre))],
            [.. jugadores.Where(j => j.Licencia is > 0).Select(j => new JugadorEquipoActualFila(j.Licencia!.Value, j.Nombre, j.Apellido1, j.Apellido2, j.Categoria, j.Puntos, j.Opcion))],
            [.. desglose.Select(d => new DesgloseEquipoFila(d.NumJugMin, d.NumJugMax, d.NumJugadoresPuntuan, d.AnoMin, d.AnoMax, d.Comunitarios, d.Residentes, d.Extranjeros))],
            f.EmailResponsable, f.Silla, f.Modalidad,
            f.Copa && f.FederacionCopa is > 0 ? new CopaEquipoFila(f.FederacionCopa.Value, f.ComunidadCopa, f.Equipo?.Trim(), f.CategoriaCopa) : null);
    }

    public async Task<IReadOnlyList<LicenciaPersonaFila>> LicenciasAsync(IReadOnlyCollection<int> licencias, int anio, CancellationToken ct)
    {
        if (licencias.Count == 0)
        {
            return [];
        }

        // Como datocapitan(obs).asp y datotecnico(obs).asp: la licencia de ese tipo con su ficha, si está tramitada este año y
        // si está en el Registro de Técnicos.
        var sql = $"""
            SELECT l.IdLicencia AS Licencia, CAST(l.Tipo AS nvarchar(5)) AS Tipo, MAX({NombreFicha}) AS Nombre,
                   CAST(MAX(CASE WHEN l.[Año] = @Anio AND l.Tramitado = 'S' THEN 1 ELSE 0 END) AS bit) AS Renovada,
                   CAST(MAX(CASE WHEN f.AutorizacionLOPDTecnico = 'S' THEN 1 ELSE 0 END) AS bit) AS RegistroTecnicos
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Fichas AS f ON f.IdFicha = l.IdFicha
            WHERE l.IdLicencia IN @Licencias AND l.Tipo IN ('J', 'T', 'A')
            GROUP BY l.IdLicencia, l.Tipo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaPersona>(new CommandDefinition(
            sql, new { Licencias = licencias.ToArray(), Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new LicenciaPersonaFila(f.Licencia, f.Tipo, f.Nombre, f.Renovada, f.RegistroTecnicos))];
    }

    public async Task<IReadOnlyList<FichaJugadorFila>> JugadoresAsync(
        int idEquipo, int idTorneo, IReadOnlyCollection<int> licencias, int anio, bool silla, CancellationToken ct)
    {
        if (licencias.Count == 0)
        {
            return [];
        }

        // Como datoobs.asp: su última licencia de jugador hasta este año (con la comunidad de su club), si este año ya está
        // vinculado a un club (TorneoNac), si está sancionado a nivel nacional, si ya está en otro equipo del torneo y su
        // categoría de menores por año de nacimiento. En silla (datoobssilla.asp), con la licencia de silla (tipo S) y sus puntos
        // del ranking de silla; la sanción, por su ficha (el ASP la buscaba por LicenciaJugador con el número de silla).
        var nac = Fecha("f.FechaNac");
        var lic = silla ? "f.LicenciaSilla" : "f.LicenciaJugador";
        var tipo = silla ? "S" : "J";
        var puntos = silla
            ? $"(SELECT TOP (1) {Decimal("r.Puntos")} FROM SFEP_RankingFinal AS r WHERE r.NumLicencia = f.LicenciaSilla AND r.IdFederacion = 0 AND r.TipoRanking = {RankingSilla.ToString(CultureInfo.InvariantCulture)})"
            : "CAST(NULL AS decimal(18, 4))";
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT {Entero(lic)} AS Licencia, CAST(f.Nombre AS nvarchar(100)) AS Nombre,
                   CAST(f.Apellido1 AS nvarchar(100)) AS Apellido1, CAST(f.Apellido2 AS nvarchar(100)) AS Apellido2,
                   CAST(f.DNI AS nvarchar(30)) AS Dni, {nac} AS FechaNac, CAST(f.Genero AS nvarchar(10)) AS Genero,
                   CAST(f.Movil AS nvarchar(30)) AS Movil, CAST(f.Email AS nvarchar(200)) AS Email,
                   CAST(p.Acronimo AS nvarchar(20)) AS Nacionalidad, CAST(f.Espanol AS nvarchar(10)) AS Espanol,
                   CAST(f.AutorizadoFEP AS nvarchar(10)) AS AutorizadoFep, CAST(f.Comunitario AS nvarchar(10)) AS Comunitario,
                   CAST(f.Residente AS nvarchar(10)) AS Residente, lic.Anio AS AnioLicencia, lic.Tramitado, lic.ClubLicencia,
                   lic.ClubNacional, lic.ComunidadClub, lic.FederacionLicencia, lic.OpcionLicencia,
                   CAST(CASE WHEN vin.IdLicencia IS NULL THEN 0 ELSE 1 END AS bit) AS Vinculado, vin.ClubNacional AS ClubVinculado,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Sanciones AS s WHERE s.IdFicha = f.IdFicha AND s.InhabilitaNacional = 'S')
                        THEN 1 ELSE 0 END AS bit) AS Sancionado,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Inscripciones_Equipos_Jugadores AS j
                                          INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdEquipo = j.IdEquipo
                                          WHERE e.IdPrueba = @Torneo AND e.IdEquipo <> @Equipo AND e.Borrado = 'N'
                                            AND j.Borrado = 'N' AND j.NumLicencia = {lic})
                        THEN 1 ELSE 0 END AS bit) AS EnOtroEquipo,
                   (SELECT TOP (1) CAST(cm.Abreviatura AS nvarchar(20)) FROM SFEP_CategoriasMenores AS cm
                    WHERE {Entero("cm.AnoInicial")} <= YEAR({nac}) AND {Entero("cm.AnoFinal")} >= YEAR({nac})) AS CategoriaMenores,
                   {puntos} AS Puntos
            FROM SFEP_Fichas AS f
            LEFT JOIN SFEP_Paises AS p ON p.IdPais = f.Nacionalidad
            OUTER APPLY (SELECT TOP (1) {Entero("l.[Año]")} AS Anio, CAST(l.Tramitado AS nvarchar(10)) AS Tramitado,
                                {Texto("l.ClubLicencia", 20)} AS ClubLicencia, {Texto("l.ClubNacional", 20)} AS ClubNacional,
                                {Entero("c.Comunidad")} AS ComunidadClub, {Entero("l.Federacion")} AS FederacionLicencia,
                                {Texto("l.OpcionLicencia", 10)} AS OpcionLicencia
                         FROM SFEP_Licencia AS l
                         LEFT JOIN SFEP_Clubes AS c ON c.IdClub = l.ClubLicencia
                         WHERE l.IdLicencia = {lic} AND l.Tipo = '{tipo}' AND l.[Año] <= @Anio
                         ORDER BY l.[Año] DESC) AS lic
            OUTER APPLY (SELECT TOP (1) l.IdLicencia, {Texto("l.ClubNacional", 20)} AS ClubNacional
                         FROM SFEP_Licencia AS l
                         WHERE l.IdLicencia = {lic} AND l.Tipo = '{tipo}' AND l.[Año] = @Anio AND l.TorneoNac IS NOT NULL) AS vin
            WHERE {lic} IN @Licencias
            ORDER BY f.IdFicha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaFichaJugador>(new CommandDefinition(
            sql, new { Licencias = licencias.ToArray(), Anio = anio, Torneo = idTorneo, Equipo = idEquipo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Where(f => f.Licencia is > 0).Select(f => new FichaJugadorFila(
            f.Licencia!.Value, f.Nombre, f.Apellido1, f.Apellido2, f.Dni, f.FechaNac, f.Genero, f.Movil, f.Email, f.Nacionalidad,
            f.Espanol, f.AutorizadoFep, f.Comunitario, f.Residente, f.AnioLicencia, f.Tramitado, f.ClubLicencia, f.ClubNacional,
            f.ComunidadClub, f.Vinculado, f.ClubVinculado, f.Sancionado, f.EnOtroEquipo, f.CategoriaMenores, f.Puntos,
            f.FederacionLicencia, f.OpcionLicencia))];
    }

    public async Task<bool> GuardarAsync(GuardadoEquipo g, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(g);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        if (!await GuardarAsync(conexion, tx, g, ct).ConfigureAwait(false))
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return false;
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Los datos del equipo, sus bajas y altas, los puntos, la numeración y el historial. <c>false</c> si el equipo no está.</summary>
    private static async Task<bool> GuardarAsync(DbConnection conexion, DbTransaction tx, GuardadoEquipo g, CancellationToken ct)
    {
        // FechaMod como el ASP (dd/mm/aaaa hh:mm:ss); con DATEFORMAT dmy vale también si la columna es de fecha.
        var fechaTexto = g.Ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        const string sqlEquipo = """
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            UPDATE SFEP_Inscripciones_Equipos
            SET TipolicCapitan = @Tipo, LicenciaCapitan = @LicenciaCapitan, Capitan = @Capitan, Telefono = @Telefono, Email = @Email,
                FechaMod = @Fecha, QuienMod = @Quien, Observaciones = @Observaciones,
                Coach = @C1, Coach2 = @C2, Coach3 = @C3, Coach4 = @C4, Coach5 = @C5
            WHERE IdEquipo = @Id AND Borrado = 'N';
            SELECT @@ROWCOUNT;
            """;
        const string sqlBajas = """
            SET DATEFORMAT dmy;
            UPDATE SFEP_Inscripciones_Equipos_Jugadores SET Borrado = 'S', FechaMod = @Fecha, QuienMod = @Quien
            WHERE IdEquipo = @Id AND Borrado = 'N' AND NumLicencia IN @Quitar;
            """;
        const string sqlAlta = """
            SET DATEFORMAT dmy;
            INSERT INTO SFEP_Inscripciones_Equipos_Jugadores
                (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Nacionalidad, DNI, FechaNac, Telefono, Email, Puntos, Borrado,
                 Categoria, Genero, QuienMod, FechaMod)
            VALUES (@Id, @Licencia, @Nombre, @Apellido1, @Apellido2, @Nacionalidad, @Dni, @FechaNac, @Telefono, @Email, @Puntos, 'N',
                    @Categoria, @Genero, @Quien, @Fecha);
            """;
        // Como el ASP en los torneos de clubes: puntos del equipo = los de sus N mejores, y si el club tiene más de un
        // equipo de ese género se renumeran por puntos. Después, el historial con los jugadores que quedan.
        var sqlFinal = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            IF @PorClubes = 1
            BEGIN
                DECLARE @Puntos decimal(18, 4) = (SELECT COALESCE(SUM(x.P), 0) FROM (
                    SELECT TOP (@Puntuan) COALESCE({Decimal("j.Puntos")}, 0) AS P FROM SFEP_Inscripciones_Equipos_Jugadores AS j
                    WHERE j.IdEquipo = @Id AND j.Borrado = 'N' ORDER BY P DESC) AS x);
                UPDATE SFEP_Inscripciones_Equipos SET Puntos = @Puntos WHERE IdEquipo = @Id;
                IF (SELECT COUNT(*) FROM SFEP_Inscripciones_Equipos
                    WHERE IdPrueba = @Torneo AND Equipo = @Equipo AND Genero = @Genero AND Borrado = 'N') > 1
                BEGIN
                    ;WITH o AS (
                        SELECT NumEquipo, ROW_NUMBER() OVER (ORDER BY {Decimal("Puntos")} DESC, IdEquipo) AS N
                        FROM SFEP_Inscripciones_Equipos
                        WHERE IdPrueba = @Torneo AND Equipo = @Equipo AND Genero = @Genero AND Borrado = 'N')
                    UPDATE o SET NumEquipo = N;
                END
            END
            IF OBJECT_ID(N'dbo.SFEP_Inscripciones_Equipos_Historial') IS NOT NULL
                INSERT INTO SFEP_Inscripciones_Equipos_Historial (IdEquipo, IdAcceso, FechaMod, Capitan, Licencia, Jugador)
                SELECT @Id, @IdAcceso, @Fecha, @Capitan, j.NumLicencia,
                       LTRIM(RTRIM(COALESCE(j.Nombre, '') + ' ' + COALESCE(j.Apellido1, '') + ' ' + COALESCE(j.Apellido2, '')))
                FROM SFEP_Inscripciones_Equipos_Jugadores AS j
                WHERE j.IdEquipo = @Id AND j.Borrado = 'N';
            """;

        var t = g.Tecnicos.Concat(Enumerable.Repeat(0, 5)).ToArray();
        var filas = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sqlEquipo, new
        {
            g.Id, Tipo = g.TipoLicenciaCapitan, g.LicenciaCapitan, g.Capitan, g.Telefono, g.Email, Fecha = fechaTexto, Quien = QuienModWeb,
            Observaciones = g.Observaciones ?? string.Empty, C1 = t[0], C2 = t[1], C3 = t[2], C4 = t[3], C5 = t[4],
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (filas == 0)
        {
            return false;
        }

        if (g.Quitar.Count > 0)
        {
            await conexion.ExecuteAsync(new CommandDefinition(sqlBajas, new { g.Id, Fecha = fechaTexto, Quien = QuienModWeb, Quitar = g.Quitar.ToArray() },
                tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        foreach (var n in g.Nuevos)
        {
            await conexion.ExecuteAsync(new CommandDefinition(sqlAlta, new
            {
                g.Id, n.Licencia, Nombre = n.Nombre ?? string.Empty, Apellido1 = n.Apellido1 ?? string.Empty,
                Apellido2 = n.Apellido2 ?? string.Empty, Nacionalidad = n.Nacionalidad ?? string.Empty, Dni = n.Dni ?? string.Empty,
                FechaNac = n.FechaNac?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), Telefono = n.Telefono ?? string.Empty,
                Email = n.Email ?? string.Empty, n.Puntos, Categoria = n.Categoria ?? string.Empty, Genero = n.Genero ?? string.Empty,
                Quien = QuienModWeb, Fecha = fechaTexto,
            }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        await GuardarSeleccionAsync(conexion, tx, g, ct).ConfigureAwait(false);
        await GuardarCopaAsync(conexion, tx, g, ct).ConfigureAwait(false);

        await conexion.ExecuteAsync(new CommandDefinition(sqlFinal, new
        {
            g.Id, Torneo = g.IdTorneo, Equipo = g.Equipo ?? string.Empty, Genero = g.Genero ?? string.Empty,
            PorClubes = g.PorClubes, Puntuan = g.JugadoresPuntuan, IdAcceso = g.IdAcceso ?? 0, Fecha = fechaTexto, g.Capitan,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        return true;
    }

    private sealed class FilaEquipo
    {
        public int? FederacionCopa { get; set; }
        public int? ComunidadCopa { get; set; }
        public int? CategoriaCopa { get; set; }
        public int Id { get; set; }

        public string? Modalidad { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Codigo { get; set; }
        public string? Genero { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Club { get; set; }
        public string? Federacion { get; set; }
        public int? NumEquipo { get; set; }
        public string? ClaseEquipos { get; set; }
        public bool Copa { get; set; }
        public bool OtroProceso { get; set; }
        public bool Silla { get; set; }
        public string? Empresas { get; set; }
        public string? TecnicoCapitan { get; set; }
        public string? Equipo { get; set; }
        public int? ComunidadFederacion { get; set; }
        public int? IdAcceso { get; set; }
        public string? TipoLicenciaCapitan { get; set; }
        public int? LicenciaCapitan { get; set; }
        public string? Capitan { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? Observaciones { get; set; }
        public string? EmailResponsable { get; set; }
    }

    private sealed class FilaTecnico
    {
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
    }

    private sealed class FilaJugador
    {
        public int? Licencia { get; set; }

        public string? Opcion { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Categoria { get; set; }
        public decimal? Puntos { get; set; }
    }

    private sealed class FilaDesglose
    {
        public int? NumJugMin { get; set; }
        public int? NumJugMax { get; set; }
        public int? NumJugadoresPuntuan { get; set; }
        public int? AnoMin { get; set; }
        public int? AnoMax { get; set; }
        public string? Comunitarios { get; set; }
        public string? Residentes { get; set; }
        public string? Extranjeros { get; set; }
    }

    private sealed class FilaPersona
    {
        public int Licencia { get; set; }
        public string? Tipo { get; set; }
        public string? Nombre { get; set; }
        public bool Renovada { get; set; }
        public bool RegistroTecnicos { get; set; }
    }

    private sealed class FilaFichaJugador
    {
        public int? FederacionLicencia { get; set; }
        public string? OpcionLicencia { get; set; }
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Genero { get; set; }
        public string? Movil { get; set; }
        public string? Email { get; set; }
        public string? Nacionalidad { get; set; }
        public string? Espanol { get; set; }
        public string? AutorizadoFep { get; set; }
        public string? Comunitario { get; set; }
        public string? Residente { get; set; }
        public int? AnioLicencia { get; set; }
        public string? Tramitado { get; set; }
        public string? ClubLicencia { get; set; }
        public string? ClubNacional { get; set; }
        public int? ComunidadClub { get; set; }
        public bool Vinculado { get; set; }
        public string? ClubVinculado { get; set; }
        public bool Sancionado { get; set; }
        public bool EnOtroEquipo { get; set; }
        public string? CategoriaMenores { get; set; }
        public decimal? Puntos { get; set; }
    }
}
