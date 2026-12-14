using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Pagos con tarjeta de los torneos por equipos. Origen: Camp_Equipos_TPV.asp (+ _Pago, _Ok) para la preinscripción del
/// club en <c>SFEP_TorneosEquipos_Acesso</c> (<c>Precio</c>, <c>OrderPasarela</c>, <c>FP</c>, <c>CodigoPasarela</c>) y
/// Camp_Liga_TPV.asp (+ Camp_Liga_TPV_Pago.asp, Camp_Copa_TPV_Pago.asp) para la cuota de cada equipo en
/// <c>SFEP_Inscripciones_Equipos</c> (<c>IdTPV</c>, <c>importe</c>, <c>ResultadoTPV</c>) con la cuota de
/// <c>SFEP_Torneos_Desglose</c> según el género del equipo. Todo con parámetros y lectura tolerante (BD en compatibilidad
/// 100, sin TRY_CONVERT). El número de pedido es el contador de la FEP (<c>ContadorPasarela</c>), como en el ASP, pero
/// subido en la misma sentencia (sin carreras).
/// </summary>
internal sealed class PagosEquiposRepository(IDbConnectionFactory conexiones) : IPagosEquiposRepository
{
    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    private static readonly string CuotaEquipo = $"""
        (SELECT TOP (1) {Decimal("d.Cuota")} FROM SFEP_Torneos_Desglose AS d
         WHERE d.IdPrueba = e.IdPrueba AND {Txt("d.Genero", 10)} = {Txt("e.Genero", 10)} AND {Decimal("d.Cuota")} > 0
         ORDER BY {Decimal("d.Cuota")} DESC)
        """;

    public async Task<PreinscripcionPagoFila?> PreinscripcionAsync(int idAcceso, CancellationToken ct)
    {
        var sql = $"""
            SELECT a.IdAcceso, a.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("a.NombreClub", 300)} AS Club,
                   {Decimal("a.Precio")} AS Precio, {Txt("a.CodigoPasarela", 20)} AS CodigoPasarela, {Txt("a.FP", 10)} AS Fp,
                   {Entero("t.IdFederacion")} AS IdFederacion
            FROM SFEP_TorneosEquipos_Acesso AS a
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = a.IdPrueba
            WHERE a.IdAcceso = @Id AND a.Borrado = 'N' AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<PreinscripcionPagoFila>(
            new CommandDefinition(sql, new { Id = idAcceso }, cancellationToken: ct)).ConfigureAwait(false);
    }

    private static readonly string SelectEquipo = $"""
            SELECT e.IdEquipo, e.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("e.NombreEquipo", 200)} AS NombreEquipo,
                   {Txt("e.Genero", 10)} AS Genero, {CuotaEquipo} AS Cuota, {Txt("e.ResultadoTPV", 20)} AS ResultadoTpv,
                   {Txt("e.archivotransferencia", 300)} AS Transferencia, {Entero("t.IdFederacion")} AS IdFederacion
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
            WHERE e.Borrado = 'N' AND t.Borrado = 'N'
        """;

    public async Task<IReadOnlyList<EquipoPagoFila>> EquiposAsync(IReadOnlyCollection<int> idEquipos, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<EquipoPagoFila>(
            new CommandDefinition(SelectEquipo + " AND e.IdEquipo IN @Ids;", new { Ids = idEquipos.Distinct().ToArray() }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<EquipoPagoFila?> EquipoAsync(int idEquipo, CancellationToken ct)
    {
        var sql = SelectEquipo + " AND e.IdEquipo = @Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<EquipoPagoFila>(
            new CommandDefinition(sql, new { Id = idEquipo }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public Task<int> NuevoPedidoPreinscripcionAsync(int idAcceso, CancellationToken ct) => NuevoPedidoAsync(
        // FP 'P': ha elegido pagar con tarjeta (la gestión distingue así pasarela de transferencia).
        "UPDATE SFEP_TorneosEquipos_Acesso SET OrderPasarela = @Pedido, FP = 'P' WHERE IdAcceso = @Id;",
        new DynamicParameters(new { Id = idAcceso }), ct);

    public Task<int> NuevoPedidoEquipoAsync(int idEquipo, decimal importe, CancellationToken ct) => NuevoPedidoAsync(
        "UPDATE SFEP_Inscripciones_Equipos SET IdTPV = @Pedido, importe = @Importe WHERE IdEquipo = @Id;",
        new DynamicParameters(new { Id = idEquipo, Importe = importe }), ct);

    public async Task<PedidoEquiposFila?> PorPedidoAsync(int pedido, CancellationToken ct)
    {
        // Solo en torneos de la FEP (IdFederacion 0), como Camp_Copa_TPV_Pago.asp: el contador es el de la FEP.
        var sql = $"""
            SELECT TOP (1) * FROM (
                SELECT '{PagoEquipos.Preinscripcion}' AS Tipo, a.IdAcceso AS Id, a.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo,
                       {Txt("a.NombreClub", 300)} AS Nombre, {Decimal("a.Precio")} AS Importe,
                       CAST(CASE WHEN {Txt("a.CodigoPasarela", 20)} = '{PagoEquipos.Pagado}' THEN 1 ELSE 0 END AS bit) AS Pagado
                FROM SFEP_TorneosEquipos_Acesso AS a
                INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = a.IdPrueba
                WHERE {Entero("a.OrderPasarela")} = @Pedido AND a.Borrado = 'N' AND {Entero("t.IdFederacion")} = 0
                UNION ALL
                SELECT '{PagoEquipos.Equipo}', e.IdEquipo, e.IdPrueba, {Txt("t.Torneo", 400)}, {Txt("e.NombreEquipo", 200)},
                       {Decimal("e.importe")},
                       CAST(CASE WHEN {Txt("e.ResultadoTPV", 20)} = '{PagoEquipos.Pagado}' THEN 1 ELSE 0 END AS bit)
                FROM SFEP_Inscripciones_Equipos AS e
                INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
                WHERE {Entero("e.IdTPV")} = @Pedido AND e.Borrado = 'N' AND {Entero("t.IdFederacion")} = 0
            ) AS p;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<PedidoEquiposFila>(
            new CommandDefinition(sql, new { Pedido = pedido }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<bool> MarcarPagadoAsync(string tipo, int id, CancellationToken ct)
    {
        // Como Camp_Equipos_TPV_Ok.asp (FP 'P', CodigoPasarela) y Camp_Liga_TPV_Pago.asp (ResultadoTPV), solo si no lo estaba.
        var sql = tipo == PagoEquipos.Preinscripcion
            ? $"UPDATE SFEP_TorneosEquipos_Acesso SET CodigoPasarela = '{PagoEquipos.Pagado}', FP = 'P' WHERE IdAcceso = @Id AND COALESCE({Txt("CodigoPasarela", 20)}, '') <> '{PagoEquipos.Pagado}';"
            : $"UPDATE SFEP_Inscripciones_Equipos SET ResultadoTPV = '{PagoEquipos.Pagado}' WHERE IdEquipo = @Id AND COALESCE({Txt("ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task AnotarRechazoAsync(string tipo, int id, string respuesta, CancellationToken ct)
    {
        var sql = tipo == PagoEquipos.Preinscripcion
            ? $"UPDATE SFEP_TorneosEquipos_Acesso SET CodigoPasarela = @Respuesta WHERE IdAcceso = @Id AND COALESCE({Txt("CodigoPasarela", 20)}, '') <> '{PagoEquipos.Pagado}';"
            : $"UPDATE SFEP_Inscripciones_Equipos SET ResultadoTPV = @Respuesta WHERE IdEquipo = @Id AND COALESCE({Txt("ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql,
            new { Id = id, Respuesta = new DbString { Value = respuesta, IsAnsi = true, Length = 10 } }, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <summary>Sube el contador de la FEP y guarda el pedido con <paramref name="guardar"/>, en una transacción.</summary>
    private async Task<int> NuevoPedidoAsync(string guardar, DynamicParameters parametros, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            DECLARE @Pedido int;
            UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            {guardar}
            SELECT @Pedido;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var pedido = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return pedido;
    }
}
