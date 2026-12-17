using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Comun;
using FEP.Application.Licencias;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// «Consultar tu licencia» (Licencias_TuLicenciaOk.asp y Licencias_TuLicenciaAct.asp), con parámetros. Consultar no escribe nada
/// (el ASP cambiaba <c>SFEP_Fichas.Pass</c> al entrar). Los cambios van en una transacción y se apuntan en
/// <c>SFEP_HistorialCambios</c> como el ASP, con el usuario «web»; la clave, sin su valor.
/// </summary>
internal sealed class ConsultaLicenciaRepository(IDbConnectionFactory conexiones, IReloj reloj) : IConsultaLicenciaRepository
{
    /// <summary>Usuario «web» de ModQuien, como el ASP.</summary>
    private const int QuienWeb = 48;

    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    /// <summary>
    /// Ha jugado o aportado puntos este año con un equipo en un campeonato de España (federación 0). Las mismas condiciones con las que la
    /// gestión fija el club en la licencia (Torneos_EquiposInscritos.asp, «Fijar»), pero sin esperar a que alguien lo haga: también valen
    /// los partidos ya apuntados.
    /// </summary>
    private static readonly string EnEquipo = $"""
        EXISTS (SELECT 1
                FROM SFEP_Fichas AS f
                INNER JOIN SFEP_Inscripciones_Equipos_Jugadores AS j ON j.NumLicencia = f.LicenciaJugador
                INNER JOIN SFEP_Inscripciones_Equipos AS e ON e.IdEquipo = j.IdEquipo
                INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
                WHERE f.IdFicha = @Ficha AND f.LicenciaJugador > 0 AND j.Borrado = 'N' AND e.Borrado = 'N' AND t.Borrado = 'N'
                  AND t.IdFederacion = 0 AND {Entero("t.[Año]")} = @Anio
                  AND {Txt("t.ModalidadTorneo", 20)} IN (N'ABSOLUTO', N'MENORES', N'VETERANOS')
                  AND {Txt("e.Equipo", 20)} <> N'009999'
                  AND (j.Puntua = 'S' OR j.Juega = 'S'
                       OR EXISTS (SELECT 1 FROM SFEP_Torneos_ResultadosEquipos AS r
                                  WHERE r.IdPrueba = e.IdPrueba
                                    AND j.NumLicencia IN (r.Equipo1_Lic1, r.Equipo1_Lic2, r.Equipo2_Lic1, r.Equipo2_Lic2))))
        """;

    /// <summary>Cambios de un club a otro de este año (también los hechos desde la gestión); elegir el primero no cuenta.</summary>
    private static readonly string CambiosClub = $"""
        FROM SFEP_HistorialCambios AS h
        WHERE h.IdFicha = @Ficha AND h.Campo = 'Club Nacional' AND COALESCE({Txt("h.DatoAnterior", 255)}, N'') <> N''
          AND YEAR({Fecha("h.modFecha")}) = @Anio
        """;

    private static DbString Ansi(string? valor, int largo) => new() { Value = valor, IsAnsi = true, Length = largo };

    /// <summary>Lo que cabe en la columna del historial.</summary>
    private static string Corto(string valor, string columna) =>
        $"CASE WHEN COL_LENGTH('SFEP_HistorialCambios', '{columna}') IN (-1, 16) THEN {valor} ELSE LEFT({valor}, COL_LENGTH('SFEP_HistorialCambios', '{columna}')) END";

    public async Task<int?> AccesoAsync(int licencia, string clave, CancellationToken ct)
    {
        // El mismo número puede ser de jugador de una persona y de técnico de otra: manda la clave. Distingue mayúsculas,
        // como ClavePersonal, y una ficha sin clave nunca vale.
        const string sql = """
            SELECT TOP (1) f.IdFicha
            FROM SFEP_Fichas AS f
            WHERE (f.LicenciaJugador = @Licencia OR f.LicenciaTecnico = @Licencia OR f.LicenciaArbitro = @Licencia OR f.LicenciaSilla = @Licencia)
              AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) <> N''
              AND LTRIM(RTRIM(CAST(f.ClaveMod AS nvarchar(100)))) COLLATE Latin1_General_BIN = @Clave COLLATE Latin1_General_BIN
            ORDER BY CASE WHEN f.LicenciaJugador = @Licencia THEN 0 ELSE 1 END, f.IdFicha;
            """;
        var parametros = new { Licencia = licencia, Clave = new DbString { Value = clave, IsAnsi = false, Length = 100 } };
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<FichaPersonaFila?> FichaAsync(int idFicha, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT f.IdFicha, {Entero("f.LicenciaJugador")} AS LicenciaJugador, {Txt("f.DNI", 30)} AS Dni, {Txt("f.Nombre", 100)} AS Nombre,
                   {Txt("f.Apellido1", 100)} AS Apellido1, {Txt("f.Apellido2", 100)} AS Apellido2, {Txt("f.Genero", 5)} AS Genero,
                   {Fecha("f.FechaNac")} AS FechaNac, {Txt("f.Domicilio", 300)} AS Domicilio, {Txt("f.CP", 10)} AS Cp,
                   {Txt("f.Localidad", 150)} AS Localidad,
                   (SELECT TOP (1) {Txt("p.Provincia", 100)} FROM SFEP_Provincias AS p WHERE p.IdProvincia = {Entero("f.Provincia")}) AS Provincia,
                   (SELECT TOP (1) {Txt("c.Comunidad", 100)} FROM SFEP_Comunidades AS c WHERE c.IdComunidad = {Entero("f.Comunidad")}) AS Comunidad,
                   {Txt("f.Telefono", 30)} AS Telefono, {Txt("f.Movil", 30)} AS Movil, {Txt("f.Email", 200)} AS Email,
                   {Txt("f.EnvioEmail", 5)} AS EnvioEmail, {Txt("f.Foto", 5)} AS Foto, {Txt("f.FP", 5)} AS Fp,
                   (SELECT TOP (1) {Txt("fp.FormaPago", 100)} FROM SFEP_FormasPago AS fp WHERE fp.FP = f.FP) AS FormaPago,
                   COALESCE({Txt("f.IBAN", 10)}, N'') + COALESCE({Txt("f.Banco", 10)}, N'') + COALESCE({Txt("f.Oficina", 10)}, N'')
                       + COALESCE({Txt("f.DC", 5)}, N'') + COALESCE({Txt("f.Cuenta", 20)}, N'') AS Cuenta
            FROM SFEP_Fichas AS f
            WHERE f.IdFicha = @Ficha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaFicha>(new CommandDefinition(sql, new { Ficha = idFicha }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new FichaPersonaFila(f.IdFicha, f.LicenciaJugador, f.Dni, f.Nombre, f.Apellido1, f.Apellido2, f.Genero, f.FechaNac,
            f.Domicilio, f.Cp, f.Localidad, f.Provincia, f.Comunidad, f.Telefono, f.Movil, f.Email, f.EnvioEmail, f.Foto, f.Fp, f.FormaPago, f.Cuenta);
    }

    public async Task<IReadOnlyList<LicenciaTipoFila>> LicenciasAsync(int idFicha, int anio, CancellationToken ct)
    {
        // Si en un mismo año hay dos (cambio de federación), la tramitada.
        var sql = $"""
            SELECT u.Tipo, u.Numero, u.Anio, u.Tramitado, u.Federacion, {Txt("fe.Federacion", 200)} AS NombreFederacion,
                   {Txt("fe.Abreviatura", 50)} AS Abreviatura, u.Categoria,
                   (SELECT TOP (1) {Txt("c.Club", 200)} FROM SFEP_Clubes AS c WHERE c.IdClub = u.ClubLicencia) AS ClubAutonomico,
                   (SELECT TOP (1) {Txt("c.Club", 200)} FROM SFEP_Clubes AS c WHERE c.IdClub = u.ClubNacional) AS ClubNacional,
                   u.TorneoNac, u.TipoTecnico, u.Prelicencia, {Txt("u.ClubNacional", 20)} AS IdClubNacional
            FROM (
                SELECT {Txt("l.Tipo", 5)} AS Tipo, l.IdLicencia AS Numero, {Entero("l.Año")} AS Anio, {Txt("l.Tramitado", 10)} AS Tramitado,
                       {Entero("l.Federacion")} AS Federacion, {Txt("l.Categoria", 100)} AS Categoria, l.ClubLicencia, l.ClubNacional,
                       {Txt("l.TorneoNac", 20)} AS TorneoNac, {Txt("l.TipoTecnico", 10)} AS TipoTecnico, {Txt("l.Prelicencia", 5)} AS Prelicencia,
                       ROW_NUMBER() OVER (PARTITION BY l.Tipo ORDER BY {Entero("l.Año")} DESC, CASE WHEN l.Tramitado = 'S' THEN 0 ELSE 1 END) AS Orden
                FROM SFEP_Fichas AS f
                INNER JOIN SFEP_Licencia AS l ON (l.Tipo = 'J' AND l.IdLicencia = f.LicenciaJugador) OR (l.Tipo = 'T' AND l.IdLicencia = f.LicenciaTecnico)
                    OR (l.Tipo = 'A' AND l.IdLicencia = f.LicenciaArbitro) OR (l.Tipo = 'S' AND l.IdLicencia = f.LicenciaSilla)
                WHERE f.IdFicha = @Ficha AND {Entero("l.Año")} <= @Anio
            ) AS u
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = u.Federacion
            WHERE u.Orden = 1;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaLicencia>(new CommandDefinition(sql, new { Ficha = idFicha, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(l => new LicenciaTipoFila(l.Tipo ?? "", l.Numero, l.Anio, l.Tramitado, l.Federacion, l.NombreFederacion, l.Abreviatura,
            l.Categoria, l.ClubAutonomico, l.ClubNacional, l.TorneoNac, l.TipoTecnico, l.Prelicencia, l.IdClubNacional))];
    }

    public async Task<UsoClubFila> UsoClubAsync(int idFicha, int anio, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT CAST(CASE WHEN {EnEquipo} THEN 1 ELSE 0 END AS bit) AS EnEquipo,
                   (SELECT MAX({Fecha("h.modFecha")}) {CambiosClub}) AS UltimoCambio;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleAsync<FilaUsoClub>(new CommandDefinition(
            sql, new { Ficha = idFicha, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return new(fila.EnEquipo, fila.UltimoCambio);
    }

    public async Task<IReadOnlyList<SancionFila>> SancionesAsync(int idFicha, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT {Fecha("s.FechaSancion")} AS Fecha, {Txt("t.Torneo", 300)} AS Torneo, {Txt("ts.Sancion", 200)} AS Sancion,
                   {Txt("s.InhabilitaNacional", 5)} AS Nacional, {Txt("s.InhabilitaProvincial", 5)} AS Provincial
            FROM SFEP_Sanciones AS s
            LEFT JOIN SFEP_TiposSanciones AS ts ON ts.IdSancion = s.IdSancion
            LEFT JOIN SFEP_Torneos AS t ON t.IdPrueba = s.IdPrueba
            WHERE s.IdFicha = @Ficha
            ORDER BY {Fecha("s.FechaSancion")} DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaSancion>(new CommandDefinition(sql, new { Ficha = idFicha }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(s => new SancionFila(s.Fecha, s.Torneo, s.Sancion, s.Nacional, s.Provincial))];
    }

    public async Task<IReadOnlyList<InscripcionFichaFila>> InscripcionesAsync(int licenciaJugador, DateOnly desde, CancellationToken ct)
    {
        // El plazo es el del torneo: el ASP miraba la fecha en que se hizo la inscripción y la lista salía siempre vacía.
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT t.IdPrueba AS IdTorneo, {Txt("t.Torneo", 300)} AS Torneo, {Txt("i.Categoria", 100)} AS Categoria,
                   {Fecha("t.FechaInicio")} AS Inicio, {Fecha("t.FechaFin")} AS Fin, {Fecha("t.FechaInscripcion")} AS FinInscripcion
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            WHERE (i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia) AND i.Borrado = 'N' AND t.Visible = 'S' AND t.Borrado = 'N'
              AND {Fecha("t.FechaFin")} >= @Desde
            ORDER BY {Fecha("t.FechaInicio")}, t.IdPrueba;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaInscripcion>(new CommandDefinition(
            sql, new { Licencia = licenciaJugador, Desde = desde.ToDateTime(TimeOnly.MinValue) }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(i => new InscripcionFichaFila(i.IdTorneo, i.Torneo, i.Categoria, i.Inicio, i.Fin, i.FinInscripcion))];
    }

    public async Task<IReadOnlyList<TorneoJugadoFila>> HistoricoAsync(int licenciaJugador, int maximo, CancellationToken ct)
    {
        // SFEP_Torneos_Jugadores.IdFicha guarda el número de licencia, no el de la ficha.
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT TOP (@Maximo) t.IdPrueba AS IdTorneo, MAX({Txt("t.Torneo", 300)}) AS Torneo, MAX({Fecha("t.FechaFin")}) AS Fin,
                   {Txt("j.Categoria", 100)} AS Categoria, MIN({Entero("c.Nivel")}) AS Nivel, MIN({Entero("c.Avance")}) AS Avance
            FROM SFEP_Torneos_Jugadores AS j
            INNER JOIN SFEP_Torneos_Cuadros AS c ON c.IdFederacion = j.IdFederacion AND c.IdTorneo = j.Torneo AND c.Genero = j.Genero
                AND c.Categoria = j.Categoria AND c.Pareja = j.NumPareja
            INNER JOIN SFEP_Torneos AS t ON t.IdFederacion = j.IdFederacion AND t.IdTorneo = j.Torneo
            WHERE j.IdFicha = @Licencia AND t.Borrado = 'N' AND t.Visible = 'S'
            GROUP BY t.IdPrueba, {Txt("j.Categoria", 100)}
            ORDER BY Fin DESC, t.IdPrueba DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTorneo>(new CommandDefinition(
            sql, new { Licencia = licenciaJugador, Maximo = maximo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(t => new TorneoJugadoFila(t.IdTorneo, t.Torneo, t.Fin, t.Categoria, t.Nivel, t.Avance))];
    }

    public async Task<IReadOnlyList<ClubAltaFila>> ClubesAsync(CancellationToken ct)
    {
        var sql = $"""
            SELECT {Txt("c.IdClub", 20)} AS IdClub, {Txt("c.Club", 200)} AS Nombre, {Txt("c.Localidad", 150)} AS Localidad
            FROM SFEP_Clubes AS c
            WHERE c.Baja = 'N' AND c.Renovado = 'S' AND c.IdClub <> '0000000'
              AND COALESCE(c.Independiente, 'N') <> 'S' AND {Txt("c.Club", 200)} NOT LIKE N'INDEPENDIENTE%'
              AND {Txt("c.Club", 200)} <> N'' AND {Txt("c.Club", 200)} NOT LIKE N'%NO ELEGIR%'
            ORDER BY Nombre;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClub>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(c => new ClubAltaFila(c.IdClub ?? "", c.Nombre, c.Localidad))];
    }

    public async Task<bool> GuardarAsync(int idFicha, int anio, CambiosFicha cambios, CancellationToken ct)
    {
        var editable = $"""
            IdFicha = @Ficha AND Tipo = 'J' AND {Entero("Año")} = @Anio AND Tramitado = 'S'
                  AND COALESCE({Txt("TorneoNac", 20)}, N'') IN (N'', N'0')
            """;
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @ClubAntes nvarchar(20), @NombreAntes nvarchar(200), @EnvioAntes nvarchar(5), @ClaveAntes nvarchar(100);
            SELECT @EnvioAntes = {Txt("EnvioEmail", 5)}, @ClaveAntes = {Txt("ClaveMod", 100)}
            FROM SFEP_Fichas WITH (UPDLOCK) WHERE IdFicha = @Ficha;

            IF @Club IS NOT NULL
            BEGIN
                SELECT @ClubAntes = COALESCE({Txt("ClubNacional", 20)}, N'')
                FROM SFEP_Licencia WITH (UPDLOCK)
                WHERE {editable};
                IF @ClubAntes IS NULL
                BEGIN
                    SELECT 0;
                    RETURN;
                END;
                IF @ClubAntes <> @Club
                BEGIN
                    SELECT TOP (1) @NombreAntes = {Txt("Club", 200)} FROM SFEP_Clubes WHERE IdClub = @ClubAntes;
                    SET @NombreAntes = COALESCE(@NombreAntes, N'');
                    -- Otra vez aquí, con la licencia bloqueada: dos cambios a la vez no se cuelan.
                    IF {EnEquipo} OR (@NombreAntes <> N'' AND EXISTS (SELECT 1 {CambiosClub}))
                    BEGIN
                        SELECT 0;
                        RETURN;
                    END;
                    UPDATE SFEP_Licencia SET ClubNacional = @Club
                    WHERE {editable};
                    INSERT INTO SFEP_HistorialCambios (IdFicha, Campo, DatoAnterior, DatoNuevo, modFecha, ModQuien)
                    VALUES (@Ficha, 'Club Nacional', {Corto("@NombreAntes", "DatoAnterior")}, {Corto("@NombreClub", "DatoNuevo")}, @Fecha, @Quien);
                END;
            END;

            IF @Envio IS NOT NULL AND COALESCE(@EnvioAntes, N'') <> @Envio
            BEGIN
                UPDATE SFEP_Fichas SET EnvioEmail = @Envio WHERE IdFicha = @Ficha;
                INSERT INTO SFEP_HistorialCambios (IdFicha, Campo, DatoAnterior, DatoNuevo, modFecha, ModQuien)
                VALUES (@Ficha, 'Envio Mailing', CASE WHEN @EnvioAntes = N'S' THEN 'SI' ELSE 'NO' END, CASE WHEN @Envio = 'S' THEN 'SI' ELSE 'NO' END, @Fecha, @Quien);
            END;

            IF @Clave IS NOT NULL AND COALESCE(@ClaveAntes, N'') COLLATE Latin1_General_BIN <> @Clave COLLATE Latin1_General_BIN
            BEGIN
                UPDATE SFEP_Fichas SET ClaveMod = @Clave WHERE IdFicha = @Ficha;
                INSERT INTO SFEP_HistorialCambios (IdFicha, Campo, DatoAnterior, DatoNuevo, modFecha, ModQuien)
                VALUES (@Ficha, 'Clave Acceso Web', '****', '****', @Fecha, @Quien);
            END;

            UPDATE SFEP_Fichas SET ModFecha = @Fecha WHERE IdFicha = @Ficha;
            SELECT 1;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var hecho = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new
        {
            Ficha = idFicha,
            Anio = anio,
            Clave = Ansi(cambios.Clave, 50),
            Envio = Ansi(cambios.Comunicaciones switch { true => "S", false => "N", null => null }, 1),
            Club = Ansi(cambios.ClubNacional?.IdClub, 20),
            NombreClub = cambios.ClubNacional?.Club ?? "",
            Fecha = Ansi(reloj.AhoraMadrid.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), 30),
            Quien = QuienWeb,
        }, tx, cancellationToken: ct)).ConfigureAwait(false) == 1;
        if (hecho)
        {
            await tx.CommitAsync(ct).ConfigureAwait(false);
        }

        return hecho;
    }

    private sealed class FilaFicha
    {
        public int IdFicha { get; set; }
        public int? LicenciaJugador { get; set; }
        public string? Dni { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Genero { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Domicilio { get; set; }
        public string? Cp { get; set; }
        public string? Localidad { get; set; }
        public string? Provincia { get; set; }
        public string? Comunidad { get; set; }
        public string? Telefono { get; set; }
        public string? Movil { get; set; }
        public string? Email { get; set; }
        public string? EnvioEmail { get; set; }
        public string? Foto { get; set; }
        public string? Fp { get; set; }
        public string? FormaPago { get; set; }
        public string? Cuenta { get; set; }
    }

    private sealed class FilaLicencia
    {
        public string? Tipo { get; set; }
        public int Numero { get; set; }
        public int? Anio { get; set; }
        public string? Tramitado { get; set; }
        public int? Federacion { get; set; }
        public string? NombreFederacion { get; set; }
        public string? Abreviatura { get; set; }
        public string? Categoria { get; set; }
        public string? ClubAutonomico { get; set; }
        public string? ClubNacional { get; set; }
        public string? TorneoNac { get; set; }
        public string? TipoTecnico { get; set; }
        public string? Prelicencia { get; set; }
        public string? IdClubNacional { get; set; }
    }

    private sealed class FilaUsoClub
    {
        public bool EnEquipo { get; set; }
        public DateTime? UltimoCambio { get; set; }
    }

    private sealed class FilaSancion
    {
        public DateTime? Fecha { get; set; }
        public string? Torneo { get; set; }
        public string? Sancion { get; set; }
        public string? Nacional { get; set; }
        public string? Provincial { get; set; }
    }

    private sealed class FilaInscripcion
    {
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Categoria { get; set; }
        public DateTime? Inicio { get; set; }
        public DateTime? Fin { get; set; }
        public DateTime? FinInscripcion { get; set; }
    }

    private sealed class FilaTorneo
    {
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public DateTime? Fin { get; set; }
        public string? Categoria { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
    }

    private sealed class FilaClub
    {
        public string? IdClub { get; set; }
        public string? Nombre { get; set; }
        public string? Localidad { get; set; }
    }
}
