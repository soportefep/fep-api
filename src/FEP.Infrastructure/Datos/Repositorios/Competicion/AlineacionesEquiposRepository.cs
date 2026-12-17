using System.Globalization;
using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Alineaciones de las eliminatorias por equipos. Origen: Equipos-Alineaciones-*.asp (lectura) y
/// Equipos-Alineaciones_Intro.asp (guardado en <c>SFEP_Torneos_ResultadosEquipos</c> y su histórico,
/// <c>SFEP_Torneos_Alineaciones</c>). Con parámetros y lectura tolerante (BD en compatibilidad 100, sin TRY_CONVERT).
/// </summary>
internal sealed class AlineacionesEquiposRepository(IDbConnectionFactory conexiones) : IAlineacionesEquiposRepository
{
    /// <summary>Lo que escribía el ASP en <c>ModQuien</c> y <c>QuienIntro</c>.</summary>
    private const int QuienWeb = 48;

    private const string Partido = """
        IdPrueba = @Torneo AND Genero = @Genero AND Categoria = @Categoria AND Cuadro = @Cuadro
        AND Nivel = @Nivel AND Avance = @Avance AND Posicion = @Posicion AND Partido = @Partido
        """;

    private const string SqlLado1 = $"UPDATE SFEP_Torneos_ResultadosEquipos SET Equipo1 = @Equipo, Equipo1_Lic1 = @L1, Equipo1_Lic2 = @L2 WHERE {Partido};";

    private const string SqlLado2 = $"UPDATE SFEP_Torneos_ResultadosEquipos SET Equipo2 = @Equipo, Equipo2_Lic1 = @L1, Equipo2_Lic2 = @L2 WHERE {Partido};";

    private const string SqlNueva = """
        SET DATEFORMAT dmy;
        INSERT INTO SFEP_Torneos_ResultadosEquipos
            (IdPrueba, Categoria, Avance, Cuadro, Nivel, Genero, Posicion, Partido, Equipo1, Equipo1_Lic1, Equipo1_Lic2,
             Equipo2, Equipo2_Lic1, Equipo2_Lic2, Set1_Equipo1, Set1_Equipo2, Set2_Equipo1, Set2_Equipo2, Set3_Equipo1, Set3_Equipo2,
             Obs_Equipo1, Obs_Equipo2, GanaPareja1, GanaPareja2, ModQuien, FechaQuien)
        VALUES (@Torneo, @Categoria, @Avance, @Cuadro, @Nivel, @Genero, @Posicion, @Partido,
                CASE WHEN @Lado = 1 THEN @Equipo ELSE 0 END, CASE WHEN @Lado = 1 THEN @L1 ELSE 0 END, CASE WHEN @Lado = 1 THEN @L2 ELSE 0 END,
                CASE WHEN @Lado = 2 THEN @Equipo ELSE 0 END, CASE WHEN @Lado = 2 THEN @L1 ELSE 0 END, CASE WHEN @Lado = 2 THEN @L2 ELSE 0 END,
                0, 0, 0, 0, 0, 0, '', '', 0, 0, @Quien, @Fecha);
        """;

    private const string SqlHistorico = """
        SET DATEFORMAT dmy;
        INSERT INTO SFEP_Torneos_Alineaciones
            (IdEquipo, FechaIntro, QuienIntro, NumPartido, Numlicencia1, Jugador1, Puntos1, NumLIcencia2, Jugador2, Puntos2)
        VALUES (@Equipo, @Fecha, @Quien, @Partido, @L1, @Jugador1, 0, @L2, @Jugador2, 0);
        """;

    /// <summary>
    /// La fila del partido, si ya existe. El bloqueo dura hasta el final de la transacción: si los dos capitanes guardan a la
    /// vez, el segundo encuentra la fila del primero en lugar de crear otra.
    /// </summary>
    private static readonly string SqlFila = $"""
        SELECT TOP (1) {Entero("Equipo1")} AS Equipo1, {Entero("Equipo2")} AS Equipo2
        FROM SFEP_Torneos_ResultadosEquipos WITH (UPDLOCK, HOLDLOCK) WHERE {Partido};
        """;

    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    public async Task<EquipoAlineacionFila?> EquipoAsync(int id, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT e.IdEquipo AS Id, t.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("e.Aleatorio", 100)} AS Codigo,
                   {Txt("e.NombreEquipo", 200)} AS NombreEquipo, {Txt("e.Capitan", 300)} AS Capitan, {Entero("t.[Año]")} AS Anio,
                   {Txt("e.TipolicCapitan", 10)} AS TipoLicenciaCapitan, {Entero("e.LicenciaCapitan")} AS LicenciaCapitan,
                   {Txt("e.Email", 300)} AS Email
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            WHERE e.IdEquipo = @Id AND e.Borrado = 'N' AND t.Borrado = 'N';

            SELECT {Entero("j.NumLicencia")} AS Licencia,
                   LTRIM(RTRIM(COALESCE({Txt("j.Nombre", 100)}, N'') + N' ' + COALESCE({Txt("j.Apellido1", 100)}, N'') + N' ' + COALESCE({Txt("j.Apellido2", 100)}, N''))) AS Nombre,
                   {Txt("j.Categoria", 50)} AS Categoria, {Txt("j.Categoriasup", 50)} AS CategoriaSuperior, {Decimal("j.Puntos")} AS Puntos,
                   (SELECT TOP (1) YEAR({Fecha("f.FechaNac")}) FROM SFEP_Fichas AS f
                    WHERE f.LicenciaJugador = {Entero("j.NumLicencia")} ORDER BY f.IdFicha) AS AnioNacimiento,
                   (SELECT TOP (1) {Txt("f.Genero", 10)} FROM SFEP_Fichas AS f
                    WHERE f.LicenciaJugador = {Entero("j.NumLicencia")} ORDER BY f.IdFicha) AS Genero,
                   CAST(CASE WHEN j.AceptaFotosJug IS NULL THEN 0 ELSE 1 END AS bit) AS Firmado
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo = @Id AND j.Borrado = 'N'
            ORDER BY j.Nombre, j.Apellido1;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        var e = (await lector.ReadAsync<FilaEquipo>().ConfigureAwait(false)).FirstOrDefault();
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false)).ToList();
        return e is null ? null : new(
            e.Id, e.IdTorneo, e.Torneo, e.Codigo, e.NombreEquipo, e.Capitan, e.Anio,
            [.. jugadores.Where(j => j.Licencia is > 0).Select(j => new JugadorAlineacionFila(
                j.Licencia!.Value, j.Nombre, j.Categoria, j.CategoriaSuperior, j.Puntos, j.AnioNacimiento, j.Firmado, j.Genero))],
            e.TipoLicenciaCapitan, e.LicenciaCapitan, e.Email);
    }

    public async Task<IReadOnlyList<ParejaGuardadaFila>> GuardadasAsync(int idEquipo, int idTorneo, CancellationToken ct)
    {
        var (e1, e2) = (Entero("p.Equipo1"), Entero("p.Equipo2"));
        var sql = $"""
            SELECT {Txt("p.Genero", 10)} AS Genero, {Txt("p.Categoria", 100)} AS Categoria, {Txt("p.Cuadro", 50)} AS Cuadro,
                   {Entero("p.Nivel")} AS Nivel, {Entero("p.Avance")} AS Avance, {Entero("p.Posicion")} AS Posicion, {Entero("p.Partido")} AS Partido,
                   CASE WHEN {e1} = @Equipo THEN {Entero("p.Equipo1_Lic1")} ELSE {Entero("p.Equipo2_Lic1")} END AS Licencia1,
                   CASE WHEN {e1} = @Equipo THEN {Entero("p.Equipo1_Lic2")} ELSE {Entero("p.Equipo2_Lic2")} END AS Licencia2
            FROM SFEP_Torneos_ResultadosEquipos AS p
            WHERE p.IdPrueba = @Torneo AND ({e1} = @Equipo OR {e2} = @Equipo);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaPareja>(
            new CommandDefinition(sql, new { Equipo = idEquipo, Torneo = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(p => new ParejaGuardadaFila(
            p.Genero, p.Categoria, p.Cuadro, p.Nivel, p.Avance, p.Posicion, p.Partido, p.Licencia1, p.Licencia2))];
    }

    public async Task<IReadOnlyDictionary<int, string>> CapitanesAsync(int idTorneo, IReadOnlyCollection<int> equipos, CancellationToken ct)
    {
        var sql = $"""
            SELECT e.IdEquipo AS Id, {Txt("e.Capitan", 300)} AS Capitan
            FROM SFEP_Inscripciones_Equipos AS e
            WHERE e.IdPrueba = @Torneo AND e.Borrado = 'N' AND e.IdEquipo IN @Equipos;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<(int Id, string? Capitan)>(
            new CommandDefinition(sql, new { Torneo = idTorneo, Equipos = equipos }, cancellationToken: ct)).ConfigureAwait(false);
        return filas.Where(f => !string.IsNullOrWhiteSpace(f.Capitan)).ToDictionary(f => f.Id, f => f.Capitan!);
    }

    public async Task GuardarAsync(GuardadoAlineacion alineacion, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(alineacion);
        var a = alineacion;
        var fecha = a.Ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        for (var i = 0; i < a.Parejas.Count; i++)
        {
            var (j1, j2) = a.Parejas[i];
            var p = new
            {
                Torneo = a.IdTorneo, a.Genero, a.Categoria, a.Cuadro, a.Nivel, a.Avance, a.Posicion, Partido = i + 1, a.Lado, Equipo = a.IdEquipo,
                L1 = j1.Licencia, L2 = j2.Licencia, Jugador1 = j1.Nombre ?? string.Empty, Jugador2 = j2.Nombre ?? string.Empty,
                Quien = QuienWeb, Fecha = fecha,
            };
            var fila = await conexion.QueryFirstOrDefaultAsync<FilaLados>(new CommandDefinition(SqlFila, p, tx, cancellationToken: ct)).ConfigureAwait(false);
            var sql = fila is null ? SqlNueva
                : AlineacionesEquipo.LadoEnFila(a.IdEquipo, a.Rival, a.Lado, fila.Equipo1, fila.Equipo2) == 1 ? SqlLado1 : SqlLado2;
            await conexion.ExecuteAsync(new CommandDefinition(sql, p, tx, cancellationToken: ct)).ConfigureAwait(false);
            await conexion.ExecuteAsync(new CommandDefinition(SqlHistorico, p, tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
    }

    private sealed class FilaEquipo
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Codigo { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Capitan { get; set; }
        public int? Anio { get; set; }
        public string? TipoLicenciaCapitan { get; set; }
        public int? LicenciaCapitan { get; set; }
        public string? Email { get; set; }
    }

    private sealed class FilaJugador
    {
        public int? Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Categoria { get; set; }
        public string? CategoriaSuperior { get; set; }
        public decimal? Puntos { get; set; }
        public int? AnioNacimiento { get; set; }
        public bool Firmado { get; set; }
        public string? Genero { get; set; }
    }

    private sealed class FilaPareja
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Avance { get; set; }
        public int? Posicion { get; set; }
        public int? Partido { get; set; }
        public int? Licencia1 { get; set; }
        public int? Licencia2 { get; set; }
    }

    private sealed class FilaLados
    {
        public int? Equipo1 { get; set; }
        public int? Equipo2 { get; set; }
    }
}
