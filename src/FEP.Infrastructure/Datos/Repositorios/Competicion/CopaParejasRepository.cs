using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Copa por parejas. Origen: Camp_Parejas_Copa.asp (federaciones 1 a 50), Camp_Parejas_Copa_intro.asp (la clave, en
/// <c>SFEP_TorneosEquipos_Acesso</c>) y Camp_Parejas_TPV.asp (el pago con el código de la inscripción, <c>Aleatorio</c>).
/// </summary>
internal sealed class CopaParejasRepository(IDbConnectionFactory conexiones) : ICopaParejasRepository
{
    private const string PagoOk = "N'0000', N'000', N'0'";

    private static string Txt(string columna, int largo = 100) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo.ToString(CultureInfo.InvariantCulture)}))))";

    public async Task<IReadOnlyList<FederacionConClaveFila>> FederacionesAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT f.IdFederacion AS Id, {Txt("f.Federacion", 200)} AS Nombre, {Txt("a.CodigoAcceso")} AS Clave
            FROM SFEP_TorneosEquipos_Acesso AS a
            INNER JOIN SFEP_Federaciones AS f ON f.IdFederacion = {Entero("a.IdFederacion")}
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N' AND f.IdFederacion BETWEEN 1 AND 50 AND {Txt("a.CodigoAcceso")} <> N''
            ORDER BY Nombre, f.IdFederacion;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. (await conexion.QueryAsync<FilaFederacion>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false))
            .Select(f => new FederacionConClaveFila(f.Id, f.Nombre, f.Clave))];
    }

    public async Task<PendienteCopaFila?> PorCodigoAsync(int idTorneo, string codigo, CancellationToken ct)
    {
        static string Nombre(int n) => $"LTRIM(RTRIM(COALESCE({Txt($"i.Jug{n}_Nombre")}, N'') + N' ' + COALESCE({Txt($"i.Jug{n}_Apellido1")}, N'') + N' ' + COALESCE({Txt($"i.Jug{n}_Apellido2")}, N'')))";
        var sql = $"""
            SELECT TOP (1) i.IdInsc AS Id, {Txt("i.Genero", 10)} AS Genero, {Txt("i.Categoria", 50)} AS Categoria,
                   COALESCE(i.Jug1_Licencia, 0) AS Licencia1, COALESCE(i.Jug2_Licencia, 0) AS Licencia2,
                   {Nombre(1)} AS Jugador1, {Nombre(2)} AS Jugador2,
                   CAST(CASE WHEN i.Borrado = 'N' OR {Txt("i.PagoTPV", 20)} IN ({PagoOk}) THEN 1 ELSE 0 END AS bit) AS Cuenta,
                   CAST(CASE WHEN {Txt("i.PagoTPV", 20)} = N'IMPORTE' THEN 1 ELSE 0 END AS bit) AS EnRevision
            FROM SFEP_Inscripciones AS i
            WHERE i.IdPrueba = @Torneo AND {Txt("i.Aleatorio")} = @Codigo
            ORDER BY i.IdInsc DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPendiente>(new CommandDefinition(sql, new { Torneo = idTorneo, Codigo = codigo }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.Id, f.Genero, f.Categoria, [.. new[] { f.Licencia1, f.Licencia2 }.Where(l => l > 0)],
            Nombres(f), f.Cuenta, f.EnRevision);
    }

    public async Task<IReadOnlyList<InscripcionPendienteFila>> PendientesAsync(int idTorneo, CancellationToken ct)
    {
        static string Nombre(int n) => $"LTRIM(RTRIM(COALESCE({Txt($"i.Jug{n}_Nombre")}, N'') + N' ' + COALESCE({Txt($"i.Jug{n}_Apellido1")}, N'') + N' ' + COALESCE({Txt($"i.Jug{n}_Apellido2")}, N'')))";
        var sql = $"""
            SELECT i.IdInsc AS Id, {Txt("i.Genero", 10)} AS Genero, {Txt("i.Categoria", 50)} AS Categoria,
                   COALESCE(i.Jug1_Licencia, 0) AS Licencia1, COALESCE(i.Jug2_Licencia, 0) AS Licencia2,
                   {Nombre(1)} AS Jugador1, {Nombre(2)} AS Jugador2, {Txt("f.Federacion", 200)} AS Federacion,
                   CAST(CASE WHEN {Txt("i.PagoTPV", 20)} = N'IMPORTE' THEN 1 ELSE 0 END AS bit) AS EnRevision
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Federaciones AS f ON f.IdFederacion = {Entero("i.Ayuntamiento")}
            WHERE i.IdPrueba = @Torneo AND f.IdFederacion BETWEEN 1 AND 50
              AND (i.Borrado IS NULL OR i.Borrado <> 'N') AND COALESCE({Txt("i.PagoTPV", 20)}, N'') NOT IN ({PagoOk})
              AND NOT EXISTS (SELECT 1 FROM SFEP_Inscripciones AS o
                              WHERE o.IdPrueba = i.IdPrueba AND o.Borrado = 'N' AND o.Genero = i.Genero
                                AND (o.Jug1_Licencia IN (i.Jug1_Licencia, NULLIF(i.Jug2_Licencia, 0)) OR NULLIF(o.Jug2_Licencia, 0) IN (i.Jug1_Licencia, i.Jug2_Licencia)))
            ORDER BY i.IdInsc DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. (await conexion.QueryAsync<FilaPendiente>(new CommandDefinition(sql, new { Torneo = idTorneo }, cancellationToken: ct)).ConfigureAwait(false))
            .Select(f => new InscripcionPendienteFila(f.Id, f.Genero, f.Categoria, null, f.EnRevision,
                [.. new[] { f.Licencia1, f.Licencia2 }.Where(l => l > 0)], Nombres(f), f.Federacion))];
    }

    private static IReadOnlyList<string> Nombres(FilaPendiente f) =>
        [.. new[] { f.Jugador1, f.Licencia2 > 0 ? f.Jugador2 : null }.Where(n => !string.IsNullOrWhiteSpace(n))
            .Select(n => string.Join(' ', n!.Split(' ', StringSplitOptions.RemoveEmptyEntries)))];

    public async Task<InscripcionGuardada?> PrepararPagoAsync(int id, CancellationToken ct)
    {
        // Camp_Parejas_TPV.asp daba un pedido nuevo cada vez: con la página abierta dos veces se podía pagar dos veces. Aquí se
        // repite el que tiene (Redsys no cobra dos veces el mismo) y solo se da otro si ese ya se rechazó o no lo hay.
        var sql = $"""
            SET NOCOUNT ON;
            DECLARE @Contador int, @Existe int, @Pedido int, @Pago nvarchar(20);
            SELECT @Contador = COALESCE({Entero("ContadorPasarela")}, 0) FROM SFEP_Federaciones WITH (UPDLOCK) WHERE IdFederacion = 0;
            SELECT @Existe = i.IdInsc, @Pedido = {Entero("i.IdTPV")}, @Pago = COALESCE({Txt("i.PagoTPV", 20)}, N'')
            FROM SFEP_Inscripciones AS i WITH (UPDLOCK)
            WHERE i.IdInsc = @Id AND (i.Borrado IS NULL OR i.Borrado <> 'N') AND COALESCE({Txt("i.PagoTPV", 20)}, N'') NOT IN ({PagoOk}, N'IMPORTE');
            IF @Existe IS NOT NULL
            BEGIN
                IF @Pago <> N'' OR @Pedido IS NULL OR @Pedido < 1
                BEGIN
                    SET @Pedido = @Contador + 1;
                    UPDATE SFEP_Federaciones SET ContadorPasarela = @Pedido WHERE IdFederacion = 0;
                    UPDATE SFEP_Inscripciones SET IdTPV = @Pedido, PagoTPV = NULL WHERE IdInsc = @Id;
                END
                SELECT i.IdInsc AS Id, @Pedido AS Pedido, {Txt("i.Aleatorio")} AS Codigo FROM SFEP_Inscripciones AS i WHERE i.IdInsc = @Id;
            END
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var g = (await conexion.QueryAsync<FilaGuardada>(new CommandDefinition(sql, new { Id = id }, transaccion, cancellationToken: ct)).ConfigureAwait(false)).SingleOrDefault();
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return g is null ? null : new(g.Id, g.Pedido, g.Codigo ?? "");
    }

    private sealed class FilaFederacion
    {
        public int Id { get; set; }
        public string? Nombre { get; set; }
        public string? Clave { get; set; }
    }

    private sealed class FilaPendiente
    {
        public int Id { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public int Licencia1 { get; set; }
        public int Licencia2 { get; set; }
        public string? Jugador1 { get; set; }
        public string? Jugador2 { get; set; }
        public string? Federacion { get; set; }
        public bool Cuenta { get; set; }
        public bool EnRevision { get; set; }
    }

    private sealed class FilaGuardada
    {
        public int Id { get; set; }
        public int Pedido { get; set; }
        public string? Codigo { get; set; }
    }
}
