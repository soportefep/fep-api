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
            SET DATEFORMAT dmy;
            SELECT a.IdAcceso, a.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("a.NombreClub", 300)} AS Club,
                   {Decimal("a.Precio")} AS Precio, {Txt("a.CodigoPasarela", 20)} AS CodigoPasarela, {Txt("a.FP", 10)} AS Fp,
                   {Entero("t.IdFederacion")} AS IdFederacion, {Txt("t.Empresas", 10)} AS Empresas,
                   {AccesosSql.CierreSinFinalizar} AS Cierre
            FROM SFEP_TorneosEquipos_Acesso AS a
            INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = a.IdPrueba
            WHERE a.IdAcceso = @Id AND {AccesosSql.Vigente("a")} AND t.Borrado = 'N';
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
                SELECT CASE WHEN {Txt("t.Empresas", 10)} = 'S' THEN '{PagoEquipos.Empresa}' ELSE '{PagoEquipos.Preinscripcion}' END AS Tipo, a.IdAcceso AS Id, a.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo,
                       {Txt("a.NombreClub", 300)} AS Nombre, {Decimal("a.Precio")} AS Importe,
                       CAST(CASE WHEN {Txt("a.CodigoPasarela", 20)} = '{PagoEquipos.Pagado}' THEN 1 ELSE 0 END AS bit) AS Pagado, 1 AS Equipos,
                       CAST(NULL AS int) AS IdFederacion
                FROM SFEP_TorneosEquipos_Acesso AS a
                INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = a.IdPrueba
                WHERE {Entero("a.OrderPasarela")} = @Pedido AND {AccesosSql.Vigente("a")} AND {Entero("t.IdFederacion")} = 0
                UNION ALL
                -- Los equipos del pedido: uno, o varios de una federación en la Copa (Copa_AbonoFed_TPV.asp), que se pagan juntos.
                SELECT '{PagoEquipos.Equipo}', MIN(e.IdEquipo), e.IdPrueba, {Txt("t.Torneo", 400)}, MIN({Txt("e.NombreEquipo", 200)}),
                       SUM({Decimal("e.importe")}),
                       CAST(MIN(CASE WHEN {Txt("e.ResultadoTPV", 20)} = '{PagoEquipos.Pagado}' THEN 1 ELSE 0 END) AS bit), COUNT(*),
                       MIN({Entero("e.Grupo2")})
                FROM SFEP_Inscripciones_Equipos AS e
                INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
                WHERE {Entero("e.IdTPV")} = @Pedido AND e.Borrado = 'N' AND {Entero("t.IdFederacion")} = 0
                GROUP BY e.IdPrueba, {Txt("t.Torneo", 400)}
            ) AS p;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<PedidoEquiposFila>(
            new CommandDefinition(sql, new { Pedido = pedido }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<bool> RecuperarPedidoAsync(bool deAcceso, IReadOnlyCollection<int> ids, int pedido, CancellationToken ct)
    {
        var sql = deAcceso
            ? $"UPDATE SFEP_TorneosEquipos_Acesso SET OrderPasarela = @Pedido WHERE IdAcceso IN @Ids AND {AccesosSql.Vigente("SFEP_TorneosEquipos_Acesso")} AND COALESCE({Txt("CodigoPasarela", 20)}, '') <> '{PagoEquipos.Pagado}';"
            : $"UPDATE SFEP_Inscripciones_Equipos SET IdTPV = @Pedido WHERE IdEquipo IN @Ids AND Borrado = 'N' AND COALESCE({Txt("ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteAsync(new CommandDefinition(sql, new { Pedido = pedido, Ids = ids.ToArray() }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<bool> MarcarPagadoAsync(PedidoEquiposFila p, int pedido, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(p);
        // Como Camp_Equipos_TPV_Ok.asp (FP 'P', CodigoPasarela) y Camp_Liga/Copa_TPV_Pago.asp (ResultadoTPV de todos los
        // equipos del torneo con ese pedido), solo lo que no lo estaba. La preinscripción sin finalizar pasa a Borrado 'N'.
        var sql = PagoEquipos.EsDeAcceso(p.Tipo)
            ? $"UPDATE SFEP_TorneosEquipos_Acesso SET CodigoPasarela = '{PagoEquipos.Pagado}', FP = 'P', Borrado = 'N' WHERE IdAcceso = @Id AND {AccesosSql.Vigente("SFEP_TorneosEquipos_Acesso")} AND COALESCE({Txt("CodigoPasarela", 20)}, '') <> '{PagoEquipos.Pagado}';"
            : $"UPDATE SFEP_Inscripciones_Equipos SET ResultadoTPV = '{PagoEquipos.Pagado}' WHERE IdPrueba = @Torneo AND {Entero("IdTPV")} = @Pedido AND Borrado = 'N' AND COALESCE({Txt("ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteAsync(new CommandDefinition(sql, new { p.Id, Torneo = p.IdTorneo, Pedido = pedido }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task AnotarRechazoAsync(PedidoEquiposFila p, int pedido, string respuesta, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(p);
        var sql = PagoEquipos.EsDeAcceso(p.Tipo)
            ? $"UPDATE SFEP_TorneosEquipos_Acesso SET CodigoPasarela = @Respuesta WHERE IdAcceso = @Id AND COALESCE({Txt("CodigoPasarela", 20)}, '') <> '{PagoEquipos.Pagado}';"
            : $"UPDATE SFEP_Inscripciones_Equipos SET ResultadoTPV = @Respuesta WHERE IdPrueba = @Torneo AND {Entero("IdTPV")} = @Pedido AND Borrado = 'N' AND COALESCE({Txt("ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql,
            new { p.Id, Torneo = p.IdTorneo, Pedido = pedido, Respuesta = new DbString { Value = respuesta, IsAnsi = true, Length = 10 } }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<TorneoPagoFila?> TorneoAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT t.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Entero("t.IdFederacion")} AS IdFederacion
            FROM SFEP_Torneos AS t WHERE t.IdPrueba = @Id AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<TorneoPagoFila>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<FederacionCopaFila>> FederacionesCopaAsync(int idTorneo, CancellationToken ct)
    {
        // Como sql_feds de Copa_AbonoFed.asp: federaciones (Grupo2) con equipos aceptados en el torneo (aquí, no borrados).
        // También las que solo tienen equipos eliminados porque el pago con tarjeta no se completó (norma del 22/12/2026),
        // para que entren con su clave a verlos y vuelvan a inscribirlos.
        var sql = $"""
            SELECT f.IdFederacion, {Txt("f.Abreviatura", 50)} AS Abreviatura, {Txt("f.Federacion", 200)} AS Nombre
            FROM SFEP_Federaciones AS f
            WHERE EXISTS (SELECT 1 FROM SFEP_Inscripciones_Equipos AS e
                          WHERE e.IdPrueba = @Torneo AND e.Aceptado = 'S' AND {Entero("e.Grupo2")} = f.IdFederacion
                            AND (e.Borrado = 'N' OR ({Entero("e.IdTPV")} > 0 AND COALESCE({Txt("e.ResultadoTPV", 20)}, '') NOT IN ('', '{PagoEquipos.Pagado}')
                                 AND COALESCE({Txt("e.archivotransferencia", 300)}, '') = '')))
            ORDER BY {Txt("f.Abreviatura", 50)};
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<FederacionCopaFila>(new CommandDefinition(sql, new { Torneo = idTorneo }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<EquipoCopaFila>> EquiposCopaAsync(int idTorneo, int idFederacion, CancellationToken ct)
    {
        // Como sql_equipos de Copa_AbonoFed.asp: aceptados y no borrados de esa federación, por género y categoría.
        var sql = $"""
            SELECT e.IdEquipo, {Txt("e.NombreEquipo", 200)} AS NombreEquipo, {Txt("e.Genero", 10)} AS Genero,
                   {Entero("e.PuntosInicio")} AS Categoria, {CuotaEquipo} AS Cuota, {Txt("e.ResultadoTPV", 20)} AS ResultadoTpv,
                   {Txt("e.archivotransferencia", 300)} AS Transferencia
            FROM SFEP_Inscripciones_Equipos AS e
            WHERE e.IdPrueba = @Torneo AND e.Borrado = 'N' AND e.Aceptado = 'S' AND {Entero("e.Grupo2")} = @Federacion
            ORDER BY {Txt("e.Genero", 10)}, {Entero("e.PuntosInicio")}, e.IdEquipo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<EquipoCopaFila>(
            new CommandDefinition(sql, new { Torneo = idTorneo, Federacion = idFederacion }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<int> NuevoPedidoCopaAsync(int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(equipos);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        var pedido = await conexion.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SET NOCOUNT ON;
            DECLARE @Pedido int;
            UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            SELECT @Pedido;
            """, transaction: transaccion, cancellationToken: ct)).ConfigureAwait(false);
        foreach (var (idEquipo, importe) in equipos)
        {
            await conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE SFEP_Inscripciones_Equipos SET IdTPV = @Pedido, importe = @Importe WHERE IdEquipo = @Id AND IdPrueba = @Torneo;",
                new { Pedido = pedido, Importe = importe, Id = idEquipo, Torneo = idTorneo }, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        }

        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return pedido;
    }

    public async Task<IReadOnlyList<ClaveFederacionFila>> ClavesFederacionAsync(int idTorneo, int idFederacion, CancellationToken ct)
    {
        // La clave que comprueban Camp_Parejas_Copa_intro.asp y Camp_Equipos_Copa_Mandar.asp.
        var sql = $"""
            SELECT {Txt("a.CodigoAcceso", 100)} AS Clave, {Txt("a.Email", 200)} AS Email
            FROM SFEP_TorneosEquipos_Acesso AS a
            WHERE a.IdPrueba = @Torneo AND a.Borrado = 'N' AND {Entero("a.IdFederacion")} = @Federacion;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<ClaveFederacionFila>(
            new CommandDefinition(sql, new { Torneo = idTorneo, Federacion = idFederacion }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<bool> TransferenciaAsync(
        int idTorneo, IReadOnlyList<(int IdEquipo, decimal Importe)> equipos, string archivo, DateTime ahora, Func<Task> guardar, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(equipos);
        ArgumentNullException.ThrowIfNull(guardar);

        // FechaPago se escribe según su tipo en la BD: si es texto, como el ASP (dd/mm/aaaa hh:mm:ss); si es fecha, como fecha.
        var donde = $"""
            WHERE IdEquipo = @Id AND IdPrueba = @Torneo AND Borrado = 'N' AND COALESCE({Txt("ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}'
              AND COALESCE({Txt("archivotransferencia", 300)}, '') = '';
            """;
        var sql = $"""
            DECLARE @Tipo sysname = (SELECT TYPE_NAME(c.system_type_id) FROM sys.columns AS c
                                     WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Inscripciones_Equipos') AND c.name = N'FechaPago');
            IF @Tipo IN (N'char', N'nchar', N'varchar', N'nvarchar')
                UPDATE SFEP_Inscripciones_Equipos SET importe = @Importe, archivotransferencia = @Archivo, FechaPago = @FechaTexto {donde}
            ELSE
                UPDATE SFEP_Inscripciones_Equipos SET importe = @Importe, archivotransferencia = @Archivo, FechaPago = @Fecha {donde}
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(ct).ConfigureAwait(false);
        foreach (var (idEquipo, importe) in equipos)
        {
            var filas = await conexion.ExecuteAsync(new CommandDefinition(sql, new
            {
                Id = idEquipo,
                Torneo = idTorneo,
                Importe = importe,
                Archivo = archivo,
                Fecha = ahora,
                FechaTexto = new DbString { Value = ahora.ToString("dd/MM/yyyy HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture), IsAnsi = true, Length = 30 },
            }, transaccion, cancellationToken: ct)).ConfigureAwait(false);
            if (filas == 0)
            {
                return false;   // sin confirmar la transacción: no queda nada
            }
        }

        await guardar().ConfigureAwait(false);
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return true;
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
