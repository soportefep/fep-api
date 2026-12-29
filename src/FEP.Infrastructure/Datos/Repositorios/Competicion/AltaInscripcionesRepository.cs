using System.Data;
using System.Globalization;
using System.Data.Common;
using Dapper;
using FEP.Application.Competicion;
using Microsoft.Extensions.Logging;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Alta de inscripciones de parejas y su pago. Origen: Camp_Parejas_intro.asp, Camp_Parejas_TPV.asp,
/// Camp_Parejas_TPV_Pago.asp y Camp_Parejas_TPV_OK.asp. Lectura tolerante (sin TRY_CONVERT: la BD está en compatibilidad
/// 100), todo con parámetros, y las fechas se escriben según el tipo de su columna (texto dd/mm/aaaa como el ASP, o fecha).
/// </summary>
internal sealed class AltaInscripcionesRepository(IDbConnectionFactory conexiones, ILogger<AltaInscripcionesRepository>? log = null) : IAltaInscripcionesRepository
{
    private static string Txt(string columna, int largo = 100) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo.ToString(CultureInfo.InvariantCulture)}))))";

    public async Task<TorneoAltaFila?> TorneoAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT t.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("t.Visible", 10)} AS Visible,
                   COALESCE({Entero("t.IdFederacion")}, -1) AS IdFederacion, {Entero("t.[Año]")} AS Anio,
                   {Txt("t.TipoTorneo", 50)} AS TipoTorneo, {Txt("t.ModalidadTorneo", 50)} AS ModalidadTorneo,
                   {Txt("t.Circuito", 50)} AS Circuito, {Txt("t.Liga", 10)} AS Liga, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
                   {Txt("t.InscripcionSolo", 10)} AS InscripcionSolo, {Txt("t.ObsInscripcion", 10)} AS ObsInscripcion,
                   {Entero("t.NumCaracteresObs")} AS NumCaracteresObs,
                   CAST(t.InfoInscripcion AS nvarchar(max)) AS InfoInscripcion, CAST(t.infFormulario AS nvarchar(max)) AS InfFormulario
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND (t.Borrado IS NULL OR t.Borrado <> 'S');
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QuerySingleOrDefaultAsync<FilaTorneo>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.IdTorneo, f.Torneo, f.Visible, f.IdFederacion, f.Anio, f.TipoTorneo, f.ModalidadTorneo, f.Circuito,
            f.Liga, f.FinInscripcion, f.InscripcionSolo, f.ObsInscripcion, f.NumCaracteresObs, f.InfoInscripcion, f.InfFormulario);
    }

    public async Task<IReadOnlyList<DesgloseAltaFila>> DesglosesAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT {Txt("d.Genero", 10)} AS Genero, {Txt("d.Tipo", 50)} AS Tipo, {Decimal("d.Cuota")} AS Cuota,
                   {Entero("d.AnoMin")} AS AnoMin, {Entero("d.AnoMax")} AS AnoMax,
                   {Entero("d.ResidenciaAutonomia")} AS ResidenciaAutonomia, {Entero("d.ResidenciaProvincia")} AS ResidenciaProvincia,
                   {Entero("d.ClubAutonomia")} AS ClubAutonomia, {Entero("d.ClubProvincia")} AS ClubProvincia,
                   {Txt("d.Comunitarios", 10)} AS Comunitarios, {Txt("d.Residentes", 10)} AS Residentes, {Txt("d.Extranjeros", 10)} AS Extranjeros,
                   {Entero("d.RankingSorteo")} AS RankingSorteo, {Txt("d.Visible", 10)} AS Visible,
                   {Txt("d.DosCategorias", 10)} AS DosCategorias,
                   {Comunidad("d.ResidenciaAutonomia")} AS ResidenciaAutonomiaNombre, {Provincia("d.ResidenciaProvincia")} AS ResidenciaProvinciaNombre,
                   {Comunidad("d.ClubAutonomia")} AS ClubAutonomiaNombre, {Provincia("d.ClubProvincia")} AS ClubProvinciaNombre
            FROM SFEP_Torneos_Desglose AS d
            WHERE d.IdPrueba = @Id AND (d.Borrado IS NULL OR d.Borrado <> 'S');
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaDesglose>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(d => new DesgloseAltaFila(d.Genero, d.Tipo, d.Cuota, d.AnoMin, d.AnoMax, d.ResidenciaAutonomia, d.ResidenciaProvincia,
            d.ClubAutonomia, d.ClubProvincia, d.Comunitarios, d.Residentes, d.Extranjeros, d.RankingSorteo, d.Visible, d.DosCategorias,
            d.ResidenciaAutonomiaNombre, d.ResidenciaProvinciaNombre, d.ClubAutonomiaNombre, d.ClubProvinciaNombre))];

        static string Comunidad(string id) => $"(SELECT TOP (1) {Txt("co.Comunidad")} FROM SFEP_Comunidades AS co WHERE co.IdComunidad = {Entero(id)} AND co.IdComunidad > 0)";
        static string Provincia(string id) => $"(SELECT TOP (1) {Txt("pr.Provincia")} FROM SFEP_Provincias AS pr WHERE pr.IdProvincia = {Entero(id)} AND pr.IdProvincia > 0)";
    }

    public async Task<JugadorAltaFila?> JugadorAsync(int licencia, int anio, CancellationToken ct, bool silla = false)
    {
        // Como Camp_Parejas_intro.asp: ficha + licencia de jugador (tipo J) del año del torneo, y el club de esa licencia. En
        // silla (Camp_Silla_intro.asp), la licencia de silla (tipo S).
        var sql = $"""
            SELECT TOP (1) l.IdLicencia AS Licencia, {Txt("f.Nombre")} AS Nombre, {Txt("f.Apellido1")} AS Apellido1, {Txt("f.Apellido2")} AS Apellido2,
                   {Fecha("f.FechaNac")} AS FechaNac, {Txt("f.DNI", 30)} AS Dni, {Txt("f.Genero", 10)} AS Genero,
                   {Entero("f.Comunidad")} AS Comunidad, {Entero("f.Provincia")} AS Provincia, {Txt("l.Tramitado", 10)} AS Tramitado,
                   {Txt("l.ClubLicencia", 20)} AS ClubLicencia, {Entero("c.Comunidad")} AS ClubComunidad, {Entero("c.Provincia")} AS ClubProvincia,
                   {Txt("f.Espanol", 10)} AS Espanol, {Txt("f.Comunitario", 10)} AS Comunitario, {Txt("f.Residente", 10)} AS Residente,
                   {Txt("f.AutorizadoFEP", 10)} AS AutorizadoFep
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Fichas AS f ON f.{(silla ? "LicenciaSilla" : "LicenciaJugador")} = l.IdLicencia
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = l.ClubLicencia
            WHERE l.IdLicencia = @Licencia AND l.Tipo = '{(silla ? "S" : "J")}' AND {Entero("l.[Año]")} = @Anio
            ORDER BY CASE WHEN l.Tramitado = 'S' THEN 0 ELSE 1 END;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaJugador>(new CommandDefinition(sql, new { Licencia = licencia, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.Licencia, f.Nombre, f.Apellido1, f.Apellido2, f.FechaNac, f.Dni, f.Genero, f.Comunidad, f.Provincia,
            f.Tramitado, f.ClubLicencia, f.ClubComunidad, f.ClubProvincia, f.Espanol, f.Comunitario, f.Residente, f.AutorizadoFep);
    }

    public async Task<NombreTecnicoFila?> NombreTecnicoAsync(int licencia, int anio, CancellationToken ct)
    {
        // datotecnico.asp: el nombre solo sale si está en el registro de técnicos.
        var sql = $"""
            SELECT TOP (1) {Txt("f.NombreCompleto", 300)} AS Nombre,
                   CAST(CASE WHEN {Txt("f.AutorizacionLOPDTecnico", 10)} = N'S' THEN 1 ELSE 0 END AS bit) AS Registro
            FROM SFEP_Licencia AS l INNER JOIN SFEP_Fichas AS f ON f.IdFicha = l.IdFicha
            WHERE l.IdLicencia = @Licencia AND l.Tipo = 'T' AND l.Tramitado = 'S' AND {Entero("l.[Año]")} = @Anio;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaTecnico>(new CommandDefinition(sql, new { Licencia = licencia, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.Nombre, f.Registro);
    }

    private sealed class FilaTecnico
    {
        public string? Nombre { get; set; }
        public bool Registro { get; set; }
    }

    public async Task<bool> TecnicoAsync(int licencia, int anio, CancellationToken ct)
    {
        var sql = $"SELECT COUNT(*) FROM SFEP_Licencia AS l WHERE l.IdLicencia = @Licencia AND l.Tipo = 'T' AND l.Tramitado = 'S' AND {Entero("l.[Año]")} = @Anio;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Licencia = licencia, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<bool> YaInscritoAsync(int idTorneo, int licencia, string genero, CancellationToken ct)
    {
        const string sql = """
            SELECT COUNT(*) FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Id AND i.Borrado = 'N' AND i.Genero = @Genero AND (i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql,
            new { Id = idTorneo, Licencia = licencia, Genero = new DbString { Value = genero, IsAnsi = true, Length = 1 } }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<bool> YaInscritoMenoresAsync(int idTorneo, int licencia, string? categoria, CancellationToken ct)
    {
        const string sql = """
            SELECT COUNT(*) FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Id AND i.Borrado = 'N' AND (@Categoria IS NULL OR i.Categoria = @Categoria)
              AND (i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql,
            new { Id = idTorneo, Licencia = licencia, Categoria = new DbString { Value = categoria, IsAnsi = true, Length = 50 } }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<bool> SancionadoAsync(int licencia, CancellationToken ct, bool silla = false)
    {
        // Silla: Camp_Silla_intro.asp buscaba el número de silla en LicenciaJugador, que es de otra persona o de nadie.
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT COUNT(*) FROM SFEP_Sanciones AS s INNER JOIN SFEP_Fichas AS f ON f.IdFicha = s.IdFicha
            WHERE f.{(silla ? "LicenciaSilla" : "LicenciaJugador")} = @Licencia AND {InhabilitacionNacionalVigente("s")};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<decimal> PuntosAsync(int licencia, int idFederacion, int tipoRanking, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) {Decimal("r.Puntos")} FROM SFEP_RankingFinal AS r
            WHERE r.NumLicencia = @Licencia AND r.IdFederacion = @Federacion AND r.TipoRanking = @Tipo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<decimal?>(new CommandDefinition(sql,
            new { Licencia = licencia, Federacion = idFederacion, Tipo = tipoRanking }, cancellationToken: ct)).ConfigureAwait(false) ?? 0;
    }

    public async Task<InscripcionGuardada> GuardarAsync(NuevaInscripcionPareja p, CancellationToken ct) =>
        (await GuardarAsync(p, sinPago: false, null, null, ct).ConfigureAwait(false))!;

    public Task<InscripcionGuardada?> GuardarSinPagoAsync(NuevaInscripcionPareja p, CancellationToken ct, string? genero = null, string? categoria = null) =>
        GuardarAsync(p, sinPago: true, genero, categoria, ct);

    private async Task<InscripcionGuardada?> GuardarAsync(NuevaInscripcionPareja p, bool sinPago, string? soloGenero, string? soloCategoria, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(p);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);

        // Tipo de las columnas de fecha (texto o fecha), para escribirlas como las espera la BD.
        var texto = (await conexion.QueryAsync<string>(new CommandDefinition("""
            SELECT c.name FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones') AND c.name IN (N'FechaInscripcion', N'Jug1_FechaNac', N'Jug2_FechaNac')
              AND TYPE_NAME(c.system_type_id) IN (N'char', N'nchar', N'varchar', N'nvarchar');
            """, cancellationToken: ct)).ConfigureAwait(false)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // El texto va como string: Dapper no admite un DbString en una propiedad de tipo object y el alta fallaba siempre.
        object FechaHora(string columna, DateTime valor) => texto.Contains(columna)
            ? valor.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)
            : valor;
        object? FechaNac(string columna, DateTime? valor) => valor is not { } v ? null : texto.Contains(columna)
            ? v.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : v.Date;

        // Como Camp_Parejas_intro.asp: número de pedido = contador de la FEP + 1 (aquí en la misma sentencia, sin carreras),
        // EstadoInscripcion 'A', Borrado 'S' hasta el pago, autorizaciones sin firmar ('-'), tallas vacías y reubicar solo en veteranos. El
        // código de inscripción (Aleatorio) es torneo-inscripción-número, como el del ASP pero con el id ya guardado. Sin pago
        // (silla o 0 €) cuenta ya; el contador, bloqueado hasta el final de la transacción, pone en fila las altas, así que dos
        // envíos seguidos del mismo formulario no entran los dos. Con pago, si la misma pareja ya tiene un intento sin pagar en la
        // categoría, se actualiza ese y se repite su pedido: Redsys no cobra dos veces un pedido ya pagado. No se repite si Redsys
        // ya contestó, si el pedido no es de nuestro contador o es de otra, ni en las parejas que ha apuntado la gestión.
        var repetir = sinPago ? "" : $"""
            DECLARE @Contador int;
            SELECT @Contador = COALESCE({Entero("ContadorPasarela")}, 0) FROM SFEP_Federaciones WITH (UPDLOCK) WHERE IdFederacion = 0;
            SELECT TOP (1) @Id = i.IdInsc, @Pedido = {Entero("i.IdTPV")}, @Codigo = {Txt("i.Aleatorio", 40)}
            FROM SFEP_Inscripciones AS i WITH (UPDLOCK)
            WHERE i.IdPrueba = @IdPrueba AND i.Genero = @Genero AND i.Categoria = @Categoria AND {SinPagar}
              AND COALESCE({Txt("i.PagoTPV", 20)}, N'') = N'' AND COALESCE({Txt("i.Aleatorio", 40)}, N'') <> N''
              AND ((i.Jug1_Licencia = @L1 AND COALESCE(i.Jug2_Licencia, 0) = @L2) OR (i.Jug1_Licencia = @L2 AND i.Jug2_Licencia = @L1))
              AND {Entero("i.IdTPV")} BETWEEN 1 AND @Contador
              AND NOT EXISTS (SELECT 1 FROM SFEP_Inscripciones AS o WHERE o.IdTPV = i.IdTPV AND o.IdInsc <> i.IdInsc)
              {(p.CuotaMenores is null ? "" : $"AND COALESCE({Txt("i.PlazaPremium", 50)}, N'') = N'' AND COALESCE({Txt("i.Newsletters", 10)}, N'') <> N'S'")}
            ORDER BY i.IdInsc DESC;
            IF @Id IS NOT NULL
                UPDATE SFEP_Inscripciones SET Jug1_Licencia = @L1, Jug1_Nombre = @N1, Jug1_Apellido1 = @A11, Jug1_Apellido2 = @A21, Jug1_FechaNac = @F1,
                    Jug1_Telf = @T1, Jug1_Email = @E1, Jug1_DNI = @D1, Jug2_Licencia = @L2, Jug2_Nombre = @N2, Jug2_Apellido1 = @A12,
                    Jug2_Apellido2 = @A22, Jug2_Telf = @T2, Jug2_Email = @E2, Jug2_DNI = @D2, Jug2_FechaNac = @F2, FechaInscripcion = @Ahora,
                    PtJug1 = @P1, PtJug2 = @P2, PtPareja = @P1 + @P2, Observaciones = @Obs, Coach = @Coach, reubicar = @Reubicar
                WHERE IdInsc = @Id;
            """;
        var sql = $"""
            SET NOCOUNT ON;
            DECLARE @Id int, @Pedido int, @Codigo varchar(40);
            {repetir}
            IF @Id IS NULL
            BEGIN
            UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = COALESCE({Entero("ContadorPasarela")}, 0) + 1 WHERE IdFederacion = 0;
            {(sinPago ? """
                IF EXISTS (SELECT 1 FROM SFEP_Inscripciones AS i WHERE i.IdPrueba = @IdPrueba AND i.Borrado = 'N'
                           AND (@SoloGenero IS NULL OR i.Genero = @SoloGenero) AND (@SoloCategoria IS NULL OR i.Categoria = @SoloCategoria)
                           AND (i.Jug1_Licencia IN (@L1, NULLIF(@L2, 0)) OR i.Jug2_Licencia IN (@L1, NULLIF(@L2, 0)))) RETURN;
                """ : "")}
            INSERT INTO SFEP_Inscripciones (IdPrueba, Jug1_Licencia, Jug1_Nombre, Jug1_Apellido1, Jug1_Apellido2, Jug1_FechaNac, Jug1_Telf,
                Jug1_Email, Jug1_DNI, Jug2_Licencia, Jug2_Nombre, Jug2_Apellido1, Jug2_Apellido2, Jug2_Telf, Jug2_Email, Jug2_DNI,
                Jug2_FechaNac, EstadoInscripcion, FechaInscripcion, Genero, Aleatorio, Borrado, PtJug1, PtJug2, PtPareja, Categoria,
                Observaciones, Jug1_Talla, Jug2_Talla, Coach, IdTPV, reubicar, AceptaFotosJug1, AceptaFotosJug2, AceptaLOPDJug1,
                AceptaLOPDJug2, AceptaCOVIDJug1, AceptaCOVIDJug2)
            VALUES (@IdPrueba, @L1, @N1, @A11, @A21, @F1, @T1, @E1, @D1, @L2, @N2, @A12, @A22, @T2, @E2, @D2,
                @F2, 'A', @Ahora, @Genero, '', '{(sinPago ? "N" : "S")}', @P1, @P2, @P1 + @P2, @Categoria,
                @Obs, '', '', @Coach, @Pedido, @Reubicar, '-', '-', '-', '-', '-', '-');
            SET @Id = CONVERT(int, SCOPE_IDENTITY());
            SET @Codigo = CAST(@IdPrueba AS varchar(12)) + '-' + CAST(@Id AS varchar(12)) + '-' + CAST(@Sufijo AS varchar(6));
            UPDATE SFEP_Inscripciones SET Aleatorio = @Codigo WHERE IdInsc = @Id;
            END
            {(p.CuotaMenores is null ? "" : "UPDATE SFEP_Inscripciones SET Coach2 = 0, PlazaPremium = '', PlazaFed = 0, ImporteJug1 = @Importe, ImporteJug2 = @Importe WHERE IdInsc = @Id;")}
            {(p.Jugador1.ClasificacionFuncional is null ? "" : "UPDATE SFEP_Inscripciones SET Jug1_Clasf_Func = @C1, Jug2_Clasf_Func = @C2 WHERE IdInsc = @Id;")}
            {(p.Federacion is null ? "" : "UPDATE SFEP_Inscripciones SET Ayuntamiento = @Federacion WHERE IdInsc = @Id;")}
            SELECT @Id AS Id, @Pedido AS Pedido, @Codigo AS Codigo;
            """;
        var j1 = p.Jugador1.Ficha;
        var j2 = p.Jugador2?.Ficha;
        static DbString A(string? v, int largo) => new() { Value = v ?? "", IsAnsi = true, Length = largo };
        var parametros = new
        {
            IdPrueba = p.IdTorneo,
            L1 = j1.Licencia, N1 = A(j1.Nombre, 100), A11 = A(j1.Apellido1, 100), A21 = A(j1.Apellido2, 100),
            F1 = FechaNac("Jug1_FechaNac", j1.FechaNac), T1 = A(p.Jugador1.Movil, 30), E1 = A(p.Jugador1.Email, 150), D1 = A(j1.Dni, 30),
            L2 = j2?.Licencia ?? 0, N2 = A(j2?.Nombre, 100), A12 = A(j2?.Apellido1, 100), A22 = A(j2?.Apellido2, 100),
            T2 = A(p.Jugador2?.Movil, 30), E2 = A(p.Jugador2?.Email, 150), D2 = A(j2?.Dni, 30), F2 = FechaNac("Jug2_FechaNac", j2?.FechaNac),
            Ahora = FechaHora("FechaInscripcion", p.Ahora),
            Genero = A(p.Genero, 1),
            // El ASP guardaba los puntos como enteros (clng).
            P1 = (int)Math.Round(p.Jugador1.Puntos, MidpointRounding.AwayFromZero),
            P2 = (int)Math.Round(p.Jugador2?.Puntos ?? 0, MidpointRounding.AwayFromZero),
            Categoria = A(p.Categoria, 50),
            Obs = A(p.Observaciones, 2000),
            p.Coach,
            Reubicar = A(p.Reubicar, 1),
            p.Sufijo,
            Importe = p.CuotaMenores,
            SoloGenero = new DbString { Value = soloGenero, IsAnsi = true, Length = 1 },
            SoloCategoria = new DbString { Value = soloCategoria, IsAnsi = true, Length = 50 },
            C1 = p.Jugador1.ClasificacionFuncional ?? 0,
            C2 = p.Jugador2?.ClasificacionFuncional ?? 0,
            Federacion = A(p.Federacion?.ToString(CultureInfo.InvariantCulture), 10),
        };

        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var g = (await conexion.QueryAsync<FilaGuardada>(new CommandDefinition(sql, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false)).SingleOrDefault();
        if (g is null && !sinPago)
        {
            throw new InvalidOperationException("No se ha podido guardar la inscripción.");
        }

        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return g is null ? null : new(g.Id, g.Pedido, g.Codigo ?? "");
    }

    /// <summary>La inscripción no cuenta y no consta su pago.</summary>
    private const string SinPagar = """
        (i.Borrado IS NULL OR i.Borrado <> 'N') AND (i.PagoTPV IS NULL OR LTRIM(RTRIM(CAST(i.PagoTPV AS nvarchar(20)))) NOT IN (N'0000', N'000', N'0'))
        """;

    public async Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct)
    {
        // Torneo_Inscritos.asp de la web del circuito: con el torneo «Especial», la lista lleva también las no pagadas, con
        // «Pagar» o, con Newsletters = 'S', «Llamar a FEP». También si Redsys cobró otro importe
        // (IMPORTE): lo mira la FEP y no se cobra otra vez. Se quitan las que ya pagaron con otra inscripción.
        static string Nombre(int n) => $"LTRIM(RTRIM(COALESCE({Txt($"i.Jug{n}_Nombre")}, N'') + N' ' + COALESCE({Txt($"i.Jug{n}_Apellido1")}, N'') + N' ' + COALESCE({Txt($"i.Jug{n}_Apellido2")}, N'')))";
        var sql = $"""
            SELECT i.IdInsc AS Id, {Txt("i.Genero", 10)} AS Genero, {Txt("i.Categoria", 50)} AS Categoria, {Txt("i.PlazaPremium", 50)} AS Plaza,
                   CAST(CASE WHEN {Txt("i.Newsletters", 10)} = N'S' OR {Txt("i.PagoTPV", 20)} = N'IMPORTE' THEN 1 ELSE 0 END AS bit) AS Llamar,
                   COALESCE(i.Jug1_Licencia, 0) AS Licencia1, COALESCE(i.Jug2_Licencia, 0) AS Licencia2, {Nombre(1)} AS Jugador1, {Nombre(2)} AS Jugador2
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            WHERE i.IdPrueba = @Id AND t.IdFederacion = 0 AND {Txt("t.Especial", 10)} = N'S' AND {SinPagar}
              AND NOT EXISTS (SELECT 1 FROM SFEP_Inscripciones AS o
                              WHERE o.IdPrueba = i.IdPrueba AND o.Borrado = 'N' AND o.Categoria = i.Categoria
                                AND (o.Jug1_Licencia IN (i.Jug1_Licencia, NULLIF(i.Jug2_Licencia, 0)) OR NULLIF(o.Jug2_Licencia, 0) IN (i.Jug1_Licencia, i.Jug2_Licencia)))
            ORDER BY i.IdInsc DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaPendiente>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new InscripcionPendienteFila(f.Id, f.Genero, f.Categoria, f.Plaza, f.Llamar,
            [.. new[] { f.Licencia1, f.Licencia2 }.Where(l => l > 0)],
            [.. new[] { f.Jugador1, f.Licencia2 > 0 ? f.Jugador2 : null }.Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => string.Join(' ', n!.Split(' ', StringSplitOptions.RemoveEmptyEntries)))]))];
    }

    public async Task<InscripcionGuardada?> PrepararPagoAsync(int id, decimal cuota, int sufijo, CancellationToken ct)
    {
        // Pagar-Inscripcion.asp daba un pedido nuevo cada vez: si se abría dos veces y se pagaba el primero, ese pago ya no se
        // encontraba. Aquí se repite el que tiene mientras Redsys no haya contestado (rechaza un pedido ya cobrado, así que
        // no se cobra dos veces) y solo se da otro si no lo tiene, no es de nuestro contador, es de otra o ya se rechazó.
        // El pedido se compara como texto: IdTPV puede tener letras en filas antiguas.
        var sql = $"""
            SET NOCOUNT ON;
            DECLARE @Contador int, @Pedido int, @Pago nvarchar(20), @Codigo nvarchar(100), @Torneo int;
            SELECT @Contador = COALESCE({Entero("ContadorPasarela")}, 0) FROM SFEP_Federaciones WITH (UPDLOCK) WHERE IdFederacion = 0;
            SELECT @Torneo = i.IdPrueba, @Pedido = {Entero("i.IdTPV")}, @Pago = COALESCE({Txt("i.PagoTPV", 20)}, N''), @Codigo = COALESCE({Txt("i.Aleatorio", 100)}, N'')
            FROM SFEP_Inscripciones AS i WITH (UPDLOCK)
            WHERE i.IdInsc = @Id AND {SinPagar} AND COALESCE({Txt("i.PagoTPV", 20)}, N'') <> N'IMPORTE';
            IF @Torneo IS NOT NULL
            BEGIN
                IF @Pago <> N'' OR @Pedido IS NULL OR @Pedido < 1 OR @Pedido > @Contador
                   OR EXISTS (SELECT 1 FROM SFEP_Inscripciones AS o WHERE o.IdTPV = CAST(@Pedido AS varchar(12)) AND o.IdInsc <> @Id)
                    UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = @Contador + 1 WHERE IdFederacion = 0;
                IF @Codigo = N''
                    SET @Codigo = CAST(@Torneo AS varchar(12)) + '-' + CAST(@Id AS varchar(12)) + '-' + CAST(@Sufijo AS varchar(6));
                UPDATE SFEP_Inscripciones SET IdTPV = @Pedido, PagoTPV = NULL, Aleatorio = @Codigo, ImporteJug1 = @Cuota, ImporteJug2 = @Cuota
                WHERE IdInsc = @Id;
                SELECT @Id AS Id, @Pedido AS Pedido, @Codigo AS Codigo;
            END
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var g = (await conexion.QueryAsync<FilaGuardada>(new CommandDefinition(sql, new { Id = id, Cuota = cuota, Sufijo = sufijo }, transaccion,
            cancellationToken: ct)).ConfigureAwait(false)).SingleOrDefault();
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return g is null ? null : new(g.Id, g.Pedido, g.Codigo ?? "");
    }

    private sealed class FilaPendiente
    {
        public int Id { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Plaza { get; set; }
        public bool Llamar { get; set; }
        public int Licencia1 { get; set; }
        public int Licencia2 { get; set; }
        public string? Jugador1 { get; set; }
        public string? Jugador2 { get; set; }
    }

    public async Task<InscripcionPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct)
    {
        // Como Camp_Parejas_TPV_Pago.asp: la inscripción del pedido en un torneo de la FEP (IdFederacion 0), con la cuota de su género.
        var sql = $"""
            SELECT TOP (1) i.IdInsc AS Id, i.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("i.Aleatorio", 100)} AS Codigo,
                   {Txt("i.Genero", 10)} AS Genero, {Txt("i.Categoria", 50)} AS Categoria,
                   LTRIM(RTRIM(COALESCE({Txt("i.Jug1_Nombre")}, N'') + N' ' + COALESCE({Txt("i.Jug1_Apellido1")}, N'') + N' ' + COALESCE({Txt("i.Jug1_Apellido2")}, N''))) AS Jugador1,
                   CASE WHEN COALESCE(i.Jug2_Licencia, 0) <> 0 THEN
                       LTRIM(RTRIM(COALESCE({Txt("i.Jug2_Nombre")}, N'') + N' ' + COALESCE({Txt("i.Jug2_Apellido1")}, N'') + N' ' + COALESCE({Txt("i.Jug2_Apellido2")}, N''))) END AS Jugador2,
                   {Txt("i.Jug1_Email", 200)} AS Email1, {Txt("i.Jug2_Email", 200)} AS Email2,
                   (SELECT TOP (1) {Decimal("d.Cuota")} FROM SFEP_Torneos_Desglose AS d
                    WHERE d.IdPrueba = i.IdPrueba AND d.Genero = i.Genero AND (d.Borrado IS NULL OR d.Borrado <> 'S')
                    ORDER BY CASE WHEN d.Tipo = i.Categoria THEN 0 ELSE 1 END) AS Cuota,
                   CAST(CASE WHEN {Txt("i.PagoTPV", 20)} IN (N'0000', N'000', N'0') THEN 1 ELSE 0 END AS bit) AS Pagada,
                   {Txt("t.ModalidadTorneo", 50)} AS Modalidad
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = i.IdPrueba
            WHERE i.IdTPV = CAST(@Pedido AS varchar(12)) AND t.IdFederacion = 0
            ORDER BY i.IdInsc DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPago>(new CommandDefinition(sql, new { Pedido = pedido }, cancellationToken: ct)).ConfigureAwait(false);
        if (f is null)
        {
            return null;
        }

        var jugadores = new[] { f.Jugador1, f.Jugador2 }.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => string.Join(' ', n!.Split(' ', StringSplitOptions.RemoveEmptyEntries))).ToList();
        var emails = new[] { f.Email1, f.Email2 }.Where(e => !string.IsNullOrWhiteSpace(e)).Select(e => e!).ToList();
        return new(f.Id, f.IdTorneo, f.Torneo, f.Codigo, f.Genero, f.Categoria, jugadores, emails, f.Cuota, f.Pagada, f.Modalidad);
    }

    public async Task<bool> MarcarPagadaAsync(int id, string respuesta, CancellationToken ct)
    {
        // Como Camp_Parejas_TPV_Pago.asp con un pago autorizado: PagoTPV con la respuesta y Borrado 'N'. Solo si aún no constaba el
        // pago: una inscripción pagada y luego eliminada no vuelve.
        const string sql = """
            UPDATE SFEP_Inscripciones SET PagoTPV = @Respuesta, Borrado = 'N'
            WHERE IdInsc = @Id AND (PagoTPV IS NULL OR LTRIM(RTRIM(CAST(PagoTPV AS nvarchar(20)))) NOT IN (N'0000', N'000', N'0'));
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteAsync(new CommandDefinition(sql,
            new { Id = id, Respuesta = new DbString { Value = respuesta, IsAnsi = true, Length = 10 } }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task AnotarMenoresAsync(int id, DateTime ahora, CancellationToken ct)
    {
        // Como Torneo_intro.asp de la web del circuito, que lo hacía antes de pagar: así un intento sin pagar no deja un coach
        // apuntado ni quita a nadie de «Busco pareja». 48 es el usuario con el que lo apuntaba. Los dos pasos van por separado.
        const string coach = """
            INSERT INTO SFEP_Torneos_Coach (IdPrueba, Coach, Tecnico, Fechains, Borrado, FechaMod, QuienMod)
            SELECT i.IdPrueba, i.Coach,
                   COALESCE((SELECT TOP (1) LTRIM(RTRIM(COALESCE(f.Nombre, '') + ' ' + COALESCE(f.Apellido1, '') + ' ' + COALESCE(f.Apellido2, '')))
                             FROM SFEP_Fichas AS f WHERE f.LicenciaTecnico = i.Coach), ''), @Ahora, 'N', @Ahora, 48
            FROM SFEP_Inscripciones AS i
            WHERE i.IdInsc = @Id AND i.Coach > 0
              AND NOT EXISTS (SELECT 1 FROM SFEP_Torneos_Coach AS c WHERE c.IdPrueba = i.IdPrueba AND c.Coach = i.Coach AND c.Borrado = 'N');
            """;
        const string busco = """
            UPDATE b SET Estado = 'V', FechaEstado = @Ahora
            FROM SFEP_Torneos_BuscoPareja AS b
            INNER JOIN SFEP_Inscripciones AS i ON i.IdPrueba = b.Torneo AND b.Licencia IN (i.Jug1_Licencia, i.Jug2_Licencia)
            WHERE i.IdInsc = @Id AND b.Estado = 'P';
            """;
        foreach (var sql in new[] { coach, busco })
        {
            try
            {
                await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
                await conexion.ExecuteAsync(new CommandDefinition(sql, new { Id = id, Ahora = ahora }, cancellationToken: ct)).ConfigureAwait(false);
            }
            catch (DbException ex)
            {
                log?.LogWarning(ex, "No se ha podido anotar el coach o «Busco pareja» de la inscripción de menores {Id}, ya pagada.", id);
            }
        }
    }

    public async Task AnotarRechazoAsync(int id, string respuesta, CancellationToken ct)
    {
        const string sql = """
            UPDATE SFEP_Inscripciones SET PagoTPV = @Respuesta
            WHERE IdInsc = @Id AND (PagoTPV IS NULL OR LTRIM(RTRIM(CAST(PagoTPV AS nvarchar(20)))) NOT IN (N'0000', N'000', N'0'));
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql,
            new { Id = id, Respuesta = new DbString { Value = respuesta, IsAnsi = true, Length = 10 } }, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaTorneo
    {
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Visible { get; set; }
        public int IdFederacion { get; set; }
        public int? Anio { get; set; }
        public string? TipoTorneo { get; set; }
        public string? ModalidadTorneo { get; set; }
        public string? Circuito { get; set; }
        public string? Liga { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? InscripcionSolo { get; set; }
        public string? ObsInscripcion { get; set; }
        public int? NumCaracteresObs { get; set; }
        public string? InfoInscripcion { get; set; }
        public string? InfFormulario { get; set; }
    }

    private sealed class FilaDesglose
    {
        public string? Genero { get; set; }
        public string? Tipo { get; set; }
        public decimal? Cuota { get; set; }
        public int? AnoMin { get; set; }
        public int? AnoMax { get; set; }
        public string? ResidenciaAutonomiaNombre { get; set; }
        public string? ResidenciaProvinciaNombre { get; set; }
        public string? ClubAutonomiaNombre { get; set; }
        public string? ClubProvinciaNombre { get; set; }
        public int? ResidenciaAutonomia { get; set; }
        public int? ResidenciaProvincia { get; set; }
        public int? ClubAutonomia { get; set; }
        public int? ClubProvincia { get; set; }
        public string? Comunitarios { get; set; }
        public string? Residentes { get; set; }
        public string? Extranjeros { get; set; }
        public int? RankingSorteo { get; set; }
        public string? Visible { get; set; }
        public string? DosCategorias { get; set; }
    }

    private sealed class FilaJugador
    {
        public int Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Dni { get; set; }
        public string? Genero { get; set; }
        public int? Comunidad { get; set; }
        public int? Provincia { get; set; }
        public string? Tramitado { get; set; }
        public string? ClubLicencia { get; set; }
        public int? ClubComunidad { get; set; }
        public int? ClubProvincia { get; set; }
        public string? Espanol { get; set; }
        public string? Comunitario { get; set; }
        public string? Residente { get; set; }
        public string? AutorizadoFep { get; set; }
    }

    private sealed class FilaGuardada
    {
        public int Id { get; set; }
        public int Pedido { get; set; }
        public string? Codigo { get; set; }
    }

    private sealed class FilaPago
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Codigo { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Jugador1 { get; set; }
        public string? Jugador2 { get; set; }
        public string? Email1 { get; set; }
        public string? Email2 { get; set; }
        public decimal? Cuota { get; set; }
        public bool Pagada { get; set; }
        public string? Modalidad { get; set; }
    }
}
