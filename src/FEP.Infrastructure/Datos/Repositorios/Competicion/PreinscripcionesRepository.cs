using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Preinscripción de clubes en torneos por equipos. Origen: Camp_Equipos_InscPrevia.asp, Camp_Equipos_AltaClubAA.asp,
/// Camp_Equipos_AltaClubAC.asp y Camp_Equipos_AltaSubir2.asp. Lectura tolerante (sin TRY_CONVERT: la BD está en
/// compatibilidad 100) y todo con parámetros.
/// </summary>
internal sealed class PreinscripcionesRepository(IDbConnectionFactory conexiones) : IPreinscripcionesRepository
{
    /// <summary>Lo que escribía el ASP en <c>QuienMod</c> desde la web.</summary>
    internal const int QuienModWeb = 48;

    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    private static string Decimal(string columna) =>
        $"(CASE WHEN ISNUMERIC(CAST({columna} AS nvarchar(60))) = 1 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9.,-]%' THEN CONVERT(decimal(12, 2), REPLACE(LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))), ',', '.')) END)";

    public async Task<TorneoPreinscripcionFila?> TorneoAsync(int idTorneo, CancellationToken ct)
    {
        const string sql = """
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            SELECT t.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, CAST(t.Visible AS nvarchar(10)) AS Visible,
                   CAST(t.Preinscripcion AS nvarchar(10)) AS Preinscripcion, CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos,
                   (CASE WHEN ISDATE(CAST(t.FechaPreInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaPreInscripcion, 103) END) AS FinPreinscripcion,
                   (CASE WHEN ISDATE(CAST(t.FechaInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInscripcion, 103) END) AS FinInscripcion,
                   CAST(t.Empresas AS nvarchar(10)) AS Empresas, CAST(t.IdFederacion AS nvarchar(20)) AS IdFederacion
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';

            SELECT LTRIM(RTRIM(CAST(p.Equipo AS nvarchar(60)))) FROM SFEP_Torneos_Equipos_Participantes AS p WHERE p.IdPrueba = @Id;

            -- Cerrado si algún participante es un club de verdad (la misma unión que la lista de clubes del torneo). «1111111»
            -- (todos) y «1111110» (renovados) no lo son, aunque la gestión tuviera una fila de club con ese número.
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM SFEP_Torneos_Equipos_Participantes AS p INNER JOIN SFEP_Clubes AS c ON c.IdClub = p.Equipo
                WHERE p.IdPrueba = @Id AND LTRIM(RTRIM(CAST(p.Equipo AS nvarchar(60)))) NOT IN (N'1111111', N'1111110')) THEN 1 ELSE 0 END;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        var t = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).FirstOrDefault();
        var participantes = (await lector.ReadAsync<string?>().ConfigureAwait(false)).OfType<string>().ToList();
        var cerrado = await lector.ReadSingleAsync<int>().ConfigureAwait(false) == 1;
        return t is null ? null : new(t.IdTorneo, t.Torneo, t.Visible, t.Preinscripcion, t.ClaseEquipos, t.FinPreinscripcion, participantes, cerrado,
            t.FinInscripcion, t.Empresas, int.TryParse(t.IdFederacion, NumberStyles.Integer, CultureInfo.InvariantCulture, out var f) ? f : null);
    }

    public async Task<IReadOnlyList<CategoriaPreinscripcionFila>> CategoriasAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT CAST(d.Genero AS nvarchar(10)) AS Genero, CAST(d.Tipo AS nvarchar(100)) AS Tipo, {Decimal("d.Cuota")} AS Cuota,
                   {Entero("d.NumEquiposMax")} AS NumEquiposMax
            FROM SFEP_Torneos_Desglose AS d
            WHERE d.IdPrueba = @Id AND d.Borrado = 'N' AND d.Visible = 'S';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCategoria>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CategoriaPreinscripcionFila(f.Genero, f.Tipo, f.Cuota, f.NumEquiposMax))];
    }

    public async Task<IReadOnlyList<ClubFila>> ClubesAsync(int idTorneo, bool todos, bool soloRenovados, int anio, CancellationToken ct)
    {
        // Como Camp_Equipos_AltaClubAC.asp: todos los activos, los de licencia de club renovada este año o la lista del torneo.
        var sql = todos
            ? """
              SELECT LTRIM(RTRIM(CAST(c.IdClub AS nvarchar(20)))) AS IdClub, CAST(c.Club AS nvarchar(300)) AS Club,
                     CAST(c.Localidad AS nvarchar(200)) AS Localidad, CAST(pr.Provincia AS nvarchar(100)) AS Provincia
              FROM SFEP_Clubes AS c
              LEFT JOIN SFEP_Provincias AS pr ON pr.IdProvincia = c.Provincia
              WHERE c.Independiente = 'N' AND c.Baja = 'N';
              """
            : soloRenovados
            ? """
              SELECT DISTINCT LTRIM(RTRIM(CAST(c.IdClub AS nvarchar(20)))) AS IdClub, CAST(c.Club AS nvarchar(300)) AS Club,
                     CAST(c.Localidad AS nvarchar(200)) AS Localidad, CAST(pr.Provincia AS nvarchar(100)) AS Provincia
              FROM SFEP_Clubes AS c INNER JOIN SFEP_Clubes_Licencia AS l ON l.IdClub = c.IdClub
              LEFT JOIN SFEP_Provincias AS pr ON pr.IdProvincia = c.Provincia
              WHERE c.Independiente = 'N' AND c.Baja = 'N' AND LTRIM(RTRIM(CAST(l.[Año] AS nvarchar(10)))) = @Anio AND l.Renovado = 'S';
              """
            : """
              SELECT DISTINCT LTRIM(RTRIM(CAST(c.IdClub AS nvarchar(20)))) AS IdClub, CAST(c.Club AS nvarchar(300)) AS Club,
                     CAST(c.Localidad AS nvarchar(200)) AS Localidad, CAST(pr.Provincia AS nvarchar(100)) AS Provincia
              FROM SFEP_Torneos_Equipos_Participantes AS p INNER JOIN SFEP_Clubes AS c ON c.IdClub = p.Equipo
              LEFT JOIN SFEP_Provincias AS pr ON pr.IdProvincia = c.Provincia
              WHERE p.IdPrueba = @Id;
              """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClub>(new CommandDefinition(sql,
            new { Id = idTorneo, Anio = new DbString { Value = anio.ToString(CultureInfo.InvariantCulture), IsAnsi = false, Length = 10 } },
            cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Where(f => !string.IsNullOrWhiteSpace(f.IdClub)).Select(f => new ClubFila(f.IdClub!, f.Club, f.Localidad, f.Provincia))];
    }

    public async Task<IReadOnlyList<YaPreinscritoFila>> YaPreinscritosAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT LTRIM(RTRIM(CAST(a.IdClub AS nvarchar(20)))) AS IdClub, COUNT(*) AS Solicitudes,
                   SUM(COALESCE({Entero("a.EquiposMasc")}, 0)) AS Masculinos, SUM(COALESCE({Entero("a.EquiposFem")}, 0)) AS Femeninos,
                   SUM(COALESCE({Entero("a.EquiposMix")}, 0)) AS Mixtos
            FROM SFEP_TorneosEquipos_Acesso AS a
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N' AND LTRIM(RTRIM(CAST(a.IdClub AS nvarchar(20)))) NOT IN ('', '0', '0099999')
            GROUP BY LTRIM(RTRIM(CAST(a.IdClub AS nvarchar(20))));
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaYa>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Where(f => !string.IsNullOrWhiteSpace(f.IdClub)).Select(f => new YaPreinscritoFila(f.IdClub!, f.Solicitudes, f.Masculinos, f.Femeninos, f.Mixtos))];
    }

    public async Task<PreinscripcionPendienteFila?> PendienteAsync(int idAcceso, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT a.IdAcceso, a.IdPrueba AS IdTorneo, CAST(t.Torneo AS nvarchar(400)) AS Torneo, CAST(a.NombreClub AS nvarchar(300)) AS Club,
                   CAST(a.DNI AS nvarchar(40)) AS Dni, CAST(a.Email AS nvarchar(200)) AS Email, {SqlTolerante.Decimal("a.Precio")} AS Precio,
                   CAST(a.CodigoPasarela AS nvarchar(20)) AS CodigoPasarela, CAST(a.FP AS nvarchar(10)) AS Fp,
                   {Entero("t.IdFederacion")} AS IdFederacion, CAST(t.Empresas AS nvarchar(10)) AS Empresas,
                   {AccesosSql.CierreSinFinalizar} AS Cierre
            FROM SFEP_TorneosEquipos_Acesso AS a
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = a.IdPrueba
            WHERE a.IdAcceso = @Id AND {AccesosSql.Vigente("a")} AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<PreinscripcionPendienteFila>(
            new CommandDefinition(sql, new { Id = idAcceso }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<bool> PorTransferenciaAsync(int idAcceso, Func<Task<string>> guardarJustificante, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(guardarJustificante);

        // Sin pedido ni respuesta de la pasarela, como las transferencias de Camp_Equipos_AltaSubir2.asp: con un intento de
        // tarjeta a medias, la gestión la enseñaría como «ERROR». Si ese intento acaba cobrándose, se recupera por sus datos.
        var sql = $"""
            UPDATE SFEP_TorneosEquipos_Acesso SET FP = 'T', OrderPasarela = NULL, CodigoPasarela = NULL, Borrado = 'N'
            WHERE IdAcceso = @Id AND {AccesosSql.Vigente("SFEP_TorneosEquipos_Acesso")} AND COALESCE(CAST(FP AS nvarchar(10)), '') <> 'T'
              AND COALESCE(LTRIM(RTRIM(CAST(CodigoPasarela AS nvarchar(20)))), '') <> '{PagoEquipos.Pagado}';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        if (await conexion.ExecuteAsync(new CommandDefinition(sql, new { Id = idAcceso }, transaccion, cancellationToken: ct)).ConfigureAwait(false) == 0)
        {
            return false;
        }

        var archivo = await guardarJustificante().ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE SFEP_TorneosEquipos_Acesso SET Resguardo1 = @Archivo WHERE IdAcceso = @Id;",
            new { Archivo = archivo, Id = idAcceso }, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct)
    {
        const string sql = """
            SELECT COUNT(*) FROM SFEP_TorneosEquipos_Acesso AS a
            WHERE a.IdPrueba = @Id AND LTRIM(RTRIM(CAST(a.CodigoAcceso AS nvarchar(100)))) = @Codigo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Id = idTorneo, Codigo = codigo }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<int> GuardarAsync(NuevaPreinscripcion p, Func<int, Task<ArchivosPreinscripcion>> guardarArchivos, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(p);
        ArgumentNullException.ThrowIfNull(guardarArchivos);

        // Como Camp_Equipos_AltaSubir2.asp: con la pasarela (FP 'P'), número de pedido = contador de la FEP + 1 (aquí en una
        // sola sentencia, sin carreras); por transferencia (FP 'T'), sin pedido. QuienMod 48 y la comunidad del club en
        // idFederacion (0 si no la tiene). Borrado 'S' mientras falte el pago con tarjeta (así no la ve la gestión, que solo
        // enseña las 'N'); al confirmarlo pasa a 'N'. El mismo club puede tener varias: cada una es otra solicitud.
        // FechaMod se escribe según su tipo en la BD: si es texto, como el ASP (dd/mm/aaaa hh:mm:ss); si es fecha, como fecha.
        var sql = $"""
            SET NOCOUNT ON;
            DECLARE @Pedido int;
            IF @Fp = 'P'
                UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            DECLARE @Comunidad int = COALESCE((SELECT TOP (1) {Entero("c.Comunidad")} FROM SFEP_Clubes AS c WHERE c.IdClub = @IdClub), 0);
            DECLARE @Tipo sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                     WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_TorneosEquipos_Acesso') AND c.name = N'FechaMod');
            IF @Tipo IN (N'char', N'nchar', N'varchar', N'nvarchar')
                INSERT INTO SFEP_TorneosEquipos_Acesso (IdClub, NombreClub, IdPrueba, DNI, Responsable, Email, Telefono, CodigoAcceso, QuienMod,
                    FechaMod, Borrado, idFederacion, EquiposMasc, EquiposFem, EquiposMix, Resguardo1, Resguardo2, FP, Precio, OrderPasarela)
                VALUES (@IdClub, @NombreClub, @IdPrueba, @Dni, @Responsable, @Email, @Telefono, @Codigo, @Quien,
                    @FechaTexto, @Borrado, @Comunidad, @Masc, @Fem, @Mix, '', '', @Fp, @Precio, @Pedido);
            ELSE
                INSERT INTO SFEP_TorneosEquipos_Acesso (IdClub, NombreClub, IdPrueba, DNI, Responsable, Email, Telefono, CodigoAcceso, QuienMod,
                    FechaMod, Borrado, idFederacion, EquiposMasc, EquiposFem, EquiposMix, Resguardo1, Resguardo2, FP, Precio, OrderPasarela)
                VALUES (@IdClub, @NombreClub, @IdPrueba, @Dni, @Responsable, @Email, @Telefono, @Codigo, @Quien,
                    @Fecha, @Borrado, @Comunidad, @Masc, @Fem, @Mix, '', '', @Fp, @Precio, @Pedido);
            SELECT CONVERT(int, SCOPE_IDENTITY());
            """;
        var parametros = new
        {
            p.IdClub,
            p.NombreClub,
            IdPrueba = p.IdTorneo,
            p.Dni,
            p.Responsable,
            p.Email,
            p.Telefono,
            p.Codigo,
            Quien = QuienModWeb,
            Fecha = p.Ahora,
            FechaTexto = new DbString { Value = p.Ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
            Masc = p.EquiposMasc,
            Fem = p.EquiposFem,
            Mix = p.EquiposMix,
            Fp = new DbString { Value = p.PorTransferencia ? "T" : "P", IsAnsi = true, Length = 1 },
            Borrado = new DbString { Value = p.SinFinalizar ? "S" : "N", IsAnsi = true, Length = 1 },
            // La pasarela de la web actual cobra Precio & "00": euros enteros (el caso de uso ya lo manda redondeado).
            Precio = (int)Math.Round(p.Precio, MidpointRounding.AwayFromZero),
        };

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var id = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        var archivos = await guardarArchivos(id).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE SFEP_TorneosEquipos_Acesso SET Resguardo1 = @Justificante, Resguardo2 = @Autorizacion WHERE IdAcceso = @Id;",
            new { Justificante = archivos.Justificante ?? "", archivos.Autorizacion, Id = id }, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return id;
    }

    private sealed class FilaTorneo
    {
        public int IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public string? Visible { get; set; }
        public string? Preinscripcion { get; set; }
        public string? ClaseEquipos { get; set; }
        public DateTime? FinPreinscripcion { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? Empresas { get; set; }
        public string? IdFederacion { get; set; }
    }

    private sealed class FilaCategoria
    {
        public string? Genero { get; set; }
        public string? Tipo { get; set; }
        public decimal? Cuota { get; set; }
        public int? NumEquiposMax { get; set; }
    }

    private sealed class FilaYa
    {
        public string? IdClub { get; set; }
        public int Solicitudes { get; set; }
        public int Masculinos { get; set; }
        public int Femeninos { get; set; }
        public int Mixtos { get; set; }
    }

    private sealed class FilaClub
    {
        public string? IdClub { get; set; }
        public string? Club { get; set; }
        public string? Localidad { get; set; }
        public string? Provincia { get; set; }
    }
}
