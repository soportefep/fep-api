using System.Data.Common;
using System.Globalization;
using Dapper;
using FEP.Application.MiPortal;
using FEP.Application.Rankings;

namespace FEP.Infrastructure.Datos.Repositorios.MiPortal;

/// <summary>
/// Mi Portal. Origen: Licencias_TuLicencia.asp, Licencias_TuLicenciaOk.asp y Licencias_TuLicenciaAct.asp (mismas tablas y
/// uniones, con parámetros). Válido con la BD en compatibilidad SQL 2008: sin TRY_CONVERT ni CONCAT (ver
/// <see cref="SqlTolerante"/>). Los cambios se apuntan en <c>SFEP_HistorialCambios</c> con <c>ModQuien</c> 48 (la web).
/// </summary>
internal sealed class MiPortalRepository(IDbConnectionFactory conexiones) : IMiPortalRepository
{
    /// <summary>Usuario «web» de la BD, el mismo que usaba la web antigua.</summary>
    private const int ModQuienWeb = 48;

    private const string ClaveIgual = "LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) COLLATE Latin1_General_BIN IN @Claves";

    private static readonly string Licencias = $"""
        {SqlTolerante.Entero("f.LicenciaJugador")} AS LicenciaJugador, {SqlTolerante.Entero("f.LicenciaSilla")} AS LicenciaSilla,
        {SqlTolerante.Entero("f.LicenciaTecnico")} AS LicenciaTecnico, {SqlTolerante.Entero("f.LicenciaArbitro")} AS LicenciaArbitro
        """;

    public async Task<FederadoSesion?> AccesoAsync(char? tipo, int licencia, IReadOnlyList<string> claves, CancellationToken ct)
    {
        // Como la web antigua: la licencia puede ser de jugador, silla, técnico o árbitro; una sola clave por ficha.
        var sql = $"""
            SELECT TOP (1) f.IdFicha, CAST(f.Nombre AS nvarchar(100)) AS Nombre, {Licencias},
                   CASE WHEN f.LicenciaJugador = @Licencia AND (@Tipo IS NULL OR @Tipo = 'J') THEN 'J'
                        WHEN f.LicenciaSilla = @Licencia AND (@Tipo IS NULL OR @Tipo = 'S') THEN 'S'
                        WHEN f.LicenciaTecnico = @Licencia AND (@Tipo IS NULL OR @Tipo = 'T') THEN 'T'
                        ELSE 'A' END AS Tipo
            FROM SFEP_Fichas AS f
            WHERE ((f.LicenciaJugador = @Licencia AND (@Tipo IS NULL OR @Tipo = 'J'))
                OR (f.LicenciaSilla = @Licencia AND (@Tipo IS NULL OR @Tipo = 'S'))
                OR (f.LicenciaTecnico = @Licencia AND (@Tipo IS NULL OR @Tipo = 'T'))
                OR (f.LicenciaArbitro = @Licencia AND (@Tipo IS NULL OR @Tipo = 'A')))
              AND f.ClaveMod IS NOT NULL AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) <> N''
              AND {ClaveIgual}
            ORDER BY f.IdFicha DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaAcceso>(new CommandDefinition(sql,
            new { Licencia = licencia, Tipo = tipo?.ToString(), Claves = claves }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new FederadoSesion(f.IdFicha, (f.Nombre ?? "").Trim(), licencia, f.Tipo![0],
            f.LicenciaJugador, f.LicenciaSilla, f.LicenciaTecnico, f.LicenciaArbitro);
    }

    public async Task<FichaPortalFila?> FichaAsync(int idFicha, CancellationToken ct)
    {
        var sql = $"""
            SELECT f.IdFicha, {Licencias},
                   CAST(f.Nombre AS nvarchar(100)) AS Nombre, CAST(f.Apellido1 AS nvarchar(100)) AS Apellido1,
                   CAST(f.Apellido2 AS nvarchar(100)) AS Apellido2, CAST(f.DNI AS nvarchar(40)) AS Dni,
                   {SqlTolerante.Fecha("f.FechaNac")} AS FechaNac, CAST(f.Genero AS nvarchar(10)) AS Genero, CAST(f.Foto AS nvarchar(10)) AS Foto,
                   CAST(f.Domicilio AS nvarchar(200)) AS Domicilio, CAST(f.Localidad AS nvarchar(200)) AS Localidad, CAST(f.CP AS nvarchar(20)) AS CP,
                   {SqlTolerante.Entero("f.Provincia")} AS IdProvincia, CAST(p.Provincia AS nvarchar(100)) AS Provincia,
                   CAST(co.Comunidad AS nvarchar(100)) AS Comunidad, CAST(f.Telefono AS nvarchar(30)) AS Telefono,
                   CAST(f.Movil AS nvarchar(30)) AS Movil, CAST(f.Email AS nvarchar(200)) AS Email, CAST(f.EnvioEmail AS nvarchar(5)) AS EnvioEmail
            FROM SFEP_Fichas AS f
            LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = {SqlTolerante.Entero("f.Provincia")}
            LEFT JOIN SFEP_Comunidades AS co ON co.IdComunidad = {SqlTolerante.Entero("f.Comunidad")}
            WHERE f.IdFicha = @Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaFicha>(new CommandDefinition(sql, new { Id = idFicha }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new FichaPortalFila(f.IdFicha, f.LicenciaJugador, f.LicenciaSilla, f.LicenciaTecnico, f.LicenciaArbitro,
            f.Nombre, f.Apellido1, f.Apellido2, f.Dni, f.FechaNac, f.Genero, f.Foto, f.Domicilio, f.Localidad, f.CP, f.IdProvincia,
            f.Provincia, f.Comunidad, f.Telefono, f.Movil, f.Email, f.EnvioEmail);
    }

    public async Task<IReadOnlyList<LicenciaPortalFila>> LicenciasAsync(FichaPortalFila ficha, int anio, CancellationToken ct)
    {
        // La última de cada tipo hasta este año (Año es texto, como compara la web antigua).
        var sql = $"""
            SELECT v.Tipo, {SqlTolerante.Entero("x.Ano")} AS Anio, x.Tramitado, x.IdFederacion, x.Federacion, x.GestInd, x.Categoria,
                   x.ClubLicencia, x.IdClubNacional, x.ClubNacional, x.TorneoNac, x.TipoTecnico, x.Prelicencia, x.FechaFinLicencia
            FROM (SELECT 'J' AS Tipo, @J AS Numero UNION ALL SELECT 'S', @S UNION ALL SELECT 'T', @T UNION ALL SELECT 'A', @A) AS v
            CROSS APPLY (
                SELECT TOP (1) l.[Año] AS Ano, CAST(l.Tramitado AS nvarchar(5)) AS Tramitado, {SqlTolerante.Entero("l.Federacion")} AS IdFederacion,
                       CAST(fe.Federacion AS nvarchar(150)) AS Federacion, CAST(fe.GestInd AS nvarchar(5)) AS GestInd,
                       CAST(l.Categoria AS nvarchar(100)) AS Categoria, CAST(c.Club AS nvarchar(200)) AS ClubLicencia,
                       CAST(l.ClubNacional AS nvarchar(20)) AS IdClubNacional, CAST(cn.Club AS nvarchar(200)) AS ClubNacional,
                       CAST(l.TorneoNac AS nvarchar(20)) AS TorneoNac, CAST(l.TipoTecnico AS nvarchar(20)) AS TipoTecnico,
                       CAST(l.Prelicencia AS nvarchar(5)) AS Prelicencia, {SqlTolerante.Fecha("l.FechaFinLicencia1")} AS FechaFinLicencia
                FROM SFEP_Licencia AS l
                LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = l.Federacion
                LEFT JOIN SFEP_Clubes AS c ON c.IdClub = l.ClubLicencia
                LEFT JOIN SFEP_Clubes AS cn ON cn.IdClub = l.ClubNacional
                WHERE l.IdLicencia = v.Numero AND l.Tipo = v.Tipo AND l.[Año] <= @Anio
                ORDER BY l.[Año] DESC, CASE WHEN l.Tramitado = 'S' THEN 0 ELSE 1 END, {SqlTolerante.Fecha("l.Modfecha")} DESC) AS x
            WHERE v.Numero IS NOT NULL;
            """;
        var parametros = new
        {
            J = ficha.LicenciaJugador,
            S = ficha.LicenciaSilla,
            T = ficha.LicenciaTecnico,
            A = ficha.LicenciaArbitro,
            Anio = new DbString { Value = anio.ToString(CultureInfo.InvariantCulture), IsAnsi = true, Length = 4 },
        };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaLicencia>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(l => new LicenciaPortalFila(l.Tipo!, l.Anio, l.Tramitado, l.IdFederacion, l.Federacion, l.GestInd, l.Categoria,
            l.ClubLicencia, l.IdClubNacional, l.ClubNacional, l.TorneoNac, l.TipoTecnico, l.Prelicencia, l.FechaFinLicencia))];
    }

    public async Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct)
    {
        var sql = $"""
            SELECT {SqlTolerante.Fecha("s.FechaSancion")} AS Fecha, CAST(t.Torneo AS nvarchar(300)) AS Torneo, CAST(ts.Sancion AS nvarchar(300)) AS Sancion,
                   CAST(s.InhabilitaNacional AS nvarchar(5)) AS InhabilitaNacional, CAST(s.InhabilitaProvincial AS nvarchar(5)) AS InhabilitaProvincial
            FROM SFEP_Sanciones AS s
            INNER JOIN SFEP_TiposSanciones AS ts ON s.IdSancion = ts.IdSancion
            LEFT JOIN SFEP_Torneos AS t ON s.IdPrueba = t.IdPrueba
            WHERE s.Idficha = @Id
            ORDER BY s.FechaSancion DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaSancion>(new CommandDefinition(sql, new { Id = idFicha }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(s => new SancionFila(s.Fecha, s.Torneo, s.Sancion, s.InhabilitaNacional, s.InhabilitaProvincial))];
    }

    public async Task<(IReadOnlyList<InscripcionPortalFila> Inscripciones, IReadOnlyList<TorneoPortalFila> EnJuego, IReadOnlyList<TorneoPortalFila> Abiertos,
        IReadOnlyList<HistorialPortalFila> Historial)> CompeticionAsync(int licencia, int? anioNacimiento, string? genero, DateTime ahora, CancellationToken ct)
    {
        var inicio = SqlTolerante.Fecha("t.FechaInicio");
        var fin = SqlTolerante.Fecha("t.FechaFin");
        var plazo = SqlTolerante.Fecha("t.FechaInscripcion");
        var torneo = $"""
            CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.Torneo AS nvarchar(300)) AS Torneo, CAST(c.Club AS nvarchar(200)) AS Club,
            CAST(p.Provincia AS nvarchar(100)) AS Provincia, {inicio} AS FechaInicio, {fin} AS FechaFin, {plazo} AS FechaInscripcion
            """;
        var sedes = $"""
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = {SqlTolerante.Entero("t.Provincia")}
            """;
        const string suya = "(i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia) AND i.Borrado = 'N'";
        // Como TorneosJugador: alguna categoría visible de su género (o X) cuyo rango de años incluye el suyo.
        const string puedeApuntarse = """
            @Anio IS NOT NULL AND (
                (t.Liga = 'S' AND EXISTS (SELECT 1 FROM SFEP_Torneos_Ligas AS tl
                    WHERE tl.IdPrueba = t.IdPrueba AND tl.Borrado = 'N' AND tl.Visible = 'S'
                      AND tl.AnoMin <= @Anio AND tl.AnoMax >= @Anio AND (tl.Genero = 'X' OR tl.Genero = @Genero)))
             OR ((t.Liga IS NULL OR t.Liga <> 'S') AND EXISTS (SELECT 1 FROM SFEP_Torneos_Desglose AS d
                    WHERE d.IdPrueba = t.IdPrueba AND (d.Genero = @Genero OR d.Genero = 'X')
                      AND d.AnoMin <= @Anio AND d.AnoMax >= @Anio AND d.Borrado = 'N' AND d.Visible = 'S')))
            """;
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.Torneo AS nvarchar(300)) AS Torneo, CAST(c.Club AS nvarchar(200)) AS Club,
                   {inicio} AS FechaInicio, {fin} AS FechaFin, {plazo} AS FechaInscripcion, CAST(i.Categoria AS nvarchar(100)) AS Categoria, CAST(i.Genero AS nvarchar(5)) AS Genero,
                   {SqlTolerante.Entero("i.Jug1_Licencia")} AS Jug1Licencia,
                   LTRIM(RTRIM(ISNULL(CAST(i.Jug1_Nombre AS nvarchar(100)), N''))) + N' ' + LTRIM(RTRIM(ISNULL(CAST(i.Jug1_Apellido1 AS nvarchar(100)), N'') + N' ' + ISNULL(CAST(i.Jug1_Apellido2 AS nvarchar(100)), N''))) AS Jugador1,
                   LTRIM(RTRIM(ISNULL(CAST(i.Jug2_Nombre AS nvarchar(100)), N''))) + N' ' + LTRIM(RTRIM(ISNULL(CAST(i.Jug2_Apellido1 AS nvarchar(100)), N'') + N' ' + ISNULL(CAST(i.Jug2_Apellido2 AS nvarchar(100)), N''))) AS Jugador2,
                   CAST(i.Aleatorio AS nvarchar(50)) AS Aleatorio
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON i.IdPrueba = t.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE {suya} AND {plazo} > @Ahora AND t.Borrado = 'N' AND t.Visible = 'S'
            ORDER BY {inicio}, t.IdPrueba;

            SELECT {torneo}
            FROM SFEP_Torneos AS t
            {sedes}
            WHERE t.Borrado = 'N' AND t.Visible = 'S' AND {plazo} <= @Ahora AND {fin} >= @Hoy
              AND EXISTS (SELECT 1 FROM SFEP_Inscripciones AS i WHERE i.IdPrueba = t.IdPrueba AND {suya})
            ORDER BY {inicio}, t.IdPrueba;

            SELECT {torneo}
            FROM SFEP_Torneos AS t
            {sedes}
            WHERE t.IdFederacion = 0 AND t.TipoTorneo = 'PAREJAS' AND {plazo} > @Ahora AND t.Borrado = 'N' AND t.Visible = 'S'
              AND {puedeApuntarse}
              AND NOT EXISTS (SELECT 1 FROM SFEP_Inscripciones AS i WHERE i.IdPrueba = t.IdPrueba AND {suya})
            ORDER BY {plazo}, t.IdPrueba;

            SELECT TOP (200) h.IdFederacion, h.Torneo, h.FechaFin, h.Categoria, h.Nivel, h.Avance
            FROM (
                SELECT CAST(t.IdFederacion AS int) AS IdFederacion, CAST(t.Torneo AS nvarchar(300)) AS Torneo, {fin} AS FechaFin,
                       CAST(tj.Categoria AS nvarchar(100)) AS Categoria, {SqlTolerante.Entero("q.Nivel")} AS Nivel, {SqlTolerante.Entero("q.Avance")} AS Avance,
                       ROW_NUMBER() OVER (PARTITION BY t.IdFederacion, t.IdTorneo, tj.Categoria
                                          ORDER BY {SqlTolerante.Entero("q.Nivel")}, {SqlTolerante.Entero("q.Avance")}) AS n
                FROM SFEP_Torneos_Cuadros AS q
                INNER JOIN SFEP_Torneos_Jugadores AS tj ON tj.Genero = q.Genero AND q.Categoria = tj.Categoria AND tj.NumPareja = q.Pareja
                                                       AND q.IdTorneo = tj.Torneo AND q.IdFederacion = tj.IdFederacion
                INNER JOIN SFEP_Torneos AS t ON t.IdTorneo = q.IdTorneo AND q.IdFederacion = t.IdFederacion
                WHERE t.Borrado = 'N' AND t.Visible = 'S' AND tj.IdFicha = @Licencia) AS h
            WHERE h.n = 1
            ORDER BY h.FechaFin DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            Licencia = licencia,
            Ahora = ahora,
            Hoy = ahora.Date,
            Anio = anioNacimiento,
            Genero = genero,
        }, cancellationToken: ct)).ConfigureAwait(false);
        var inscripciones = (await lector.ReadAsync<FilaInscripcion>().ConfigureAwait(false)).Select(i => new InscripcionPortalFila(
            i.IdPrueba, i.Torneo, i.Club, i.FechaInicio, i.FechaFin, i.FechaInscripcion, i.Categoria, i.Genero, i.Jug1Licencia,
            i.Jugador1, i.Jugador2, i.Aleatorio)).ToList();
        var enJuego = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).Select(Torneo).ToList();
        var abiertos = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).Select(Torneo).ToList();
        var historial = (await lector.ReadAsync<FilaHistorial>().ConfigureAwait(false))
            .Select(h => new HistorialPortalFila(h.IdFederacion, h.Torneo, h.FechaFin, h.Categoria, h.Nivel, h.Avance)).ToList();
        return (inscripciones, enJuego, abiertos, historial);
    }

    public async Task<ProvinciaFila?> ProvinciaAsync(int idProvincia, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(p.IdProvincia AS int) AS IdProvincia, CAST(p.Provincia AS nvarchar(100)) AS Provincia,
                   CAST(p.IdComunidad AS int) AS IdComunidad, CAST(co.Comunidad AS nvarchar(100)) AS Comunidad
            FROM SFEP_Provincias AS p
            LEFT JOIN SFEP_Comunidades AS co ON co.IdComunidad = p.IdComunidad
            WHERE p.IdProvincia = @Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var p = await conexion.QueryFirstOrDefaultAsync<FilaProvincia>(new CommandDefinition(sql, new { Id = idProvincia }, cancellationToken: ct)).ConfigureAwait(false);
        return p is null ? null : new ProvinciaFila(p.IdProvincia, p.Provincia, p.IdComunidad, p.Comunidad);
    }

    public async Task<string?> ClubActivoAsync(string idClub, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(c.Club AS nvarchar(200)) FROM SFEP_Clubes AS c
            WHERE c.IdClub = @Id AND c.Baja = 'N' AND c.IdClub <> '0000000';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<string?>(new CommandDefinition(sql,
            new { Id = new DbString { Value = idClub, IsAnsi = true, Length = 20 } }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task GuardarContactoAsync(
        int idFicha, ContactoNuevo? contacto, bool recibirComunicaciones, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var fecha = await FechaSegunColumnaAsync(conexion, tx, "SFEP_Fichas", "ModFecha", ahora, ct).ConfigureAwait(false);
        var sql = contacto is null
            ? "UPDATE SFEP_Fichas SET EnvioEMail = @Envio, ModFecha = @Fecha, ModUsuario = @Quien WHERE IdFicha = @Id;"
            : """
              UPDATE SFEP_Fichas
              SET Domicilio = @Domicilio, Localidad = @Localidad, CP = @CP, Provincia = @Provincia, Comunidad = @Comunidad,
                  Telefono = @Telefono, Movil = @Movil, Email = @Email, EnvioEMail = @Envio, ModFecha = @Fecha, ModUsuario = @Quien
              WHERE IdFicha = @Id;
              """;
        await conexion.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = idFicha,
            Envio = recibirComunicaciones ? "S" : "N",
            Fecha = fecha,
            Quien = ModQuienWeb,
            contacto?.Domicilio,
            contacto?.Localidad,
            contacto?.CP,
            Provincia = contacto?.IdProvincia,
            Comunidad = contacto?.IdComunidad,
            Telefono = contacto?.Telefono ?? "",
            Movil = contacto?.Movil ?? "",
            contacto?.Email,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        await HistorialAsync(conexion, tx, idFicha, cambios, ahora, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    public async Task<bool> CambiarClaveAsync(int idFicha, IReadOnlyList<string> actuales, string nueva, DateTime ahora, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var fecha = await FechaSegunColumnaAsync(conexion, tx, "SFEP_Fichas", "ModFecha", ahora, ct).ConfigureAwait(false);
        var sql = $"""
            UPDATE f SET ClaveMod = @Nueva, ModFecha = @Fecha, ModUsuario = @Quien
            FROM SFEP_Fichas AS f
            WHERE f.IdFicha = @Id AND f.ClaveMod IS NOT NULL AND {ClaveIgual};
            """;
        var filas = await conexion.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = idFicha,
            Claves = actuales,
            Nueva = new DbString { Value = nueva, IsAnsi = true, Length = 50 },
            Fecha = fecha,
            Quien = ModQuienWeb,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (filas == 0)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return false;
        }

        await HistorialAsync(conexion, tx, idFicha, [new("Clave Acceso Web", "****", "****")], ahora, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> CambiarClubNacionalAsync(int idFicha, int anio, string idClub, CambioHistorial cambio, DateTime ahora, CancellationToken ct)
    {
        // Solo la licencia de jugador de este año, tramitada y sin haber jugado ya con otro equipo (TorneoNac vacío).
        const string sql = """
            UPDATE SFEP_Licencia SET ClubNacional = @Club
            WHERE IdFicha = @Id AND [Año] = @Anio AND Tipo = 'J' AND Tramitado = 'S'
              AND (TorneoNac IS NULL OR LTRIM(RTRIM(CAST(TorneoNac AS nvarchar(20)))) IN (N'', N'0'));
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var filas = await conexion.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = idFicha,
            Anio = new DbString { Value = anio.ToString(CultureInfo.InvariantCulture), IsAnsi = true, Length = 4 },
            Club = new DbString { Value = idClub, IsAnsi = true, Length = 20 },
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (filas == 0)
        {
            await tx.RollbackAsync(ct).ConfigureAwait(false);
            return false;
        }

        await HistorialAsync(conexion, tx, idFicha, [cambio], ahora, ct).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Una fila de <c>SFEP_HistorialCambios</c> por cambio, como Licencias_TuLicenciaAct.asp.</summary>
    private static async Task HistorialAsync(DbConnection conexion, DbTransaction tx, int idFicha, IReadOnlyList<CambioHistorial> cambios, DateTime ahora, CancellationToken ct)
    {
        if (cambios.Count == 0)
        {
            return;
        }

        var fecha = await FechaSegunColumnaAsync(conexion, tx, "SFEP_HistorialCambios", "modFecha", ahora, ct).ConfigureAwait(false);
        const string sql = """
            INSERT INTO SFEP_HistorialCambios (IdFicha, Campo, DatoAnterior, DatoNuevo, modFecha, ModQuien)
            VALUES (@Id, @Campo, @Anterior, @Nuevo, @Fecha, @Quien);
            """;
        foreach (var c in cambios)
        {
            await conexion.ExecuteAsync(new CommandDefinition(sql, new
            {
                Id = idFicha,
                c.Campo,
                Anterior = Corto(c.Anterior),
                Nuevo = Corto(c.Nuevo),
                Fecha = fecha,
                Quien = ModQuienWeb,
            }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private static string Corto(string s) => s.Length <= 200 ? s : s[..200];

    /// <summary>
    /// La fecha de modificación como la espera la columna: si es texto, como el ASP (dd/mm/aaaa hh:mm:ss); si es fecha, como
    /// fecha.
    /// </summary>
    private static async Task<object> FechaSegunColumnaAsync(DbConnection conexion, DbTransaction tx, string tabla, string columna, DateTime ahora, CancellationToken ct)
    {
        const string sql = """
            SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID(N'dbo.' + @Tabla) AND c.name = @Columna;
            """;
        var tipo = await conexion.ExecuteScalarAsync<string?>(new CommandDefinition(sql, new { Tabla = tabla, Columna = columna }, tx, cancellationToken: ct)).ConfigureAwait(false);
        return tipo is "char" or "nchar" or "varchar" or "nvarchar"
            ? ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)
            : ahora;
    }

    private static TorneoPortalFila Torneo(FilaTorneo t) =>
        new(t.IdPrueba, t.Torneo, t.Club, t.Provincia, t.FechaInicio, t.FechaFin, t.FechaInscripcion);

    private sealed class FilaAcceso
    {
        public int IdFicha { get; set; }
        public string? Nombre { get; set; }
        public int? LicenciaJugador { get; set; }
        public int? LicenciaSilla { get; set; }
        public int? LicenciaTecnico { get; set; }
        public int? LicenciaArbitro { get; set; }
        public string? Tipo { get; set; }
    }

    private sealed class FilaFicha
    {
        public int IdFicha { get; set; }
        public int? LicenciaJugador { get; set; }
        public int? LicenciaSilla { get; set; }
        public int? LicenciaTecnico { get; set; }
        public int? LicenciaArbitro { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Genero { get; set; }
        public string? Foto { get; set; }
        public string? Domicilio { get; set; }
        public string? Localidad { get; set; }
        public string? CP { get; set; }
        public int? IdProvincia { get; set; }
        public string? Provincia { get; set; }
        public string? Comunidad { get; set; }
        public string? Telefono { get; set; }
        public string? Movil { get; set; }
        public string? Email { get; set; }
        public string? EnvioEmail { get; set; }
    }

    private sealed class FilaLicencia
    {
        public string? Tipo { get; set; }
        public int? Anio { get; set; }
        public string? Tramitado { get; set; }
        public int? IdFederacion { get; set; }
        public string? Federacion { get; set; }
        public string? GestInd { get; set; }
        public string? Categoria { get; set; }
        public string? ClubLicencia { get; set; }
        public string? IdClubNacional { get; set; }
        public string? ClubNacional { get; set; }
        public string? TorneoNac { get; set; }
        public string? TipoTecnico { get; set; }
        public string? Prelicencia { get; set; }
        public DateTime? FechaFinLicencia { get; set; }
    }

    private sealed class FilaSancion
    {
        public DateTime? Fecha { get; set; }
        public string? Torneo { get; set; }
        public string? Sancion { get; set; }
        public string? InhabilitaNacional { get; set; }
        public string? InhabilitaProvincial { get; set; }
    }

    private sealed class FilaInscripcion
    {
        public int IdPrueba { get; set; }
        public string? Torneo { get; set; }
        public string? Club { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public string? Categoria { get; set; }
        public string? Genero { get; set; }
        public int? Jug1Licencia { get; set; }
        public string? Jugador1 { get; set; }
        public string? Jugador2 { get; set; }
        public string? Aleatorio { get; set; }
    }

    private sealed class FilaTorneo
    {
        public int IdPrueba { get; set; }
        public string? Torneo { get; set; }
        public string? Club { get; set; }
        public string? Provincia { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FechaInscripcion { get; set; }
    }

    private sealed class FilaHistorial
    {
        public int? IdFederacion { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Categoria { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
    }

    private sealed class FilaProvincia
    {
        public int IdProvincia { get; set; }
        public string? Provincia { get; set; }
        public int? IdComunidad { get; set; }
        public string? Comunidad { get; set; }
    }
}

/// <summary>
/// Foto de la ficha desde la web actual (<see cref="FotosJugador.Url"/>), para el carné. Si tarda, falla o no es un JPEG de
/// como mucho 2 MB, el carné sale sin foto.
/// </summary>
internal sealed class FotosFichaHttp(HttpClient http, Microsoft.Extensions.Logging.ILogger<FotosFichaHttp> log) : IFotosFicha
{
    private const int Maximo = 2 * 1024 * 1024;

    public async Task<byte[]?> FotoAsync(int licencia, CancellationToken ct)
    {
        try
        {
            using var r = await http.GetAsync(new Uri(FotosJugador.Url + licencia.ToString(CultureInfo.InvariantCulture) + ".jpg"),
                HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > Maximo)
            {
                return null;
            }
            var bytes = await r.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            return bytes.Length is > 3 and <= Maximo && bytes[0] == 0xFF && bytes[1] == 0xD8 ? bytes : null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            Microsoft.Extensions.Logging.LoggerExtensions.LogWarning(log, "No se ha podido leer la foto de la licencia {Licencia}: {Error}", licencia, e.Message);
            return null;
        }
    }
}
