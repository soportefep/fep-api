using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Equipos de la Copa que se quedan sin pagar con tarjeta (<see cref="EliminacionCopaSinPagar"/>, <see cref="AccesoPagoCopa"/>).
/// Lectura tolerante (sin TRY_CONVERT: la BD está en compatibilidad 100) y con parámetros.
/// </summary>
internal sealed class CopaSinPagarRepository(IDbConnectionFactory conexiones) : ICopaSinPagarRepository
{
    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    private static readonly string Select = $"""
        SELECT {Entero("e.IdEquipo")} AS IdEquipo, {Entero("e.IdPrueba")} AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Fecha("t.FechaInscripcion")} AS FinInscripcion,
               {Txt("e.NombreEquipo", 200)} AS NombreEquipo, {Txt("e.Genero", 10)} AS Genero, {Entero("e.PuntosInicio")} AS Categoria,
               {Decimal("e.importe")} AS Importe, {Entero("e.Grupo2")} AS IdFederacion, {Txt("fe.Federacion", 200)} AS Federacion,
               {Txt("e.Email", 300)} AS Email
        FROM SFEP_Inscripciones_Equipos AS e
        INNER JOIN SFEP_Torneos AS t ON t.IdPrueba = e.IdPrueba
        LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = {Entero("e.Grupo2")}
        """;

    // Sin pagar: ni pasarela (0000) ni justificante de transferencia.
    private static readonly string SinPagar =
        $"COALESCE({Txt("e.ResultadoTPV", 20)}, '') <> '{PagoEquipos.Pagado}' AND COALESCE({Txt("e.archivotransferencia", 300)}, '') = ''";

    public async Task<IReadOnlyList<EquipoSinPagarFila>> DelPedidoAsync(int pedido, bool eliminados, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            {Select}
            WHERE {Entero("e.IdTPV")} = @Pedido AND e.Borrado = @Borrado AND {Entero("e.Grupo2")} > 0 AND {Entero("t.IdFederacion")} = 0
              AND {SinPagar}
            ORDER BY e.IdEquipo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return Filas(await conexion.QueryAsync<Fila>(new CommandDefinition(sql,
            new { Pedido = pedido, Borrado = new DbString { Value = eliminados ? "S" : "N", IsAnsi = true, IsFixedLength = true, Length = 1 } },
            cancellationToken: ct)).ConfigureAwait(false));
    }

    public async Task<IReadOnlyList<EquipoSinPagarFila>> EliminadosAsync(int idTorneo, int idFederacion, CancellationToken ct)
    {
        // Con un pago con tarjeta rechazado anotado (ResultadoTPV con el código de Redsys). Sin mirar FechaMod: según la tabla es
        // texto o fecha, y no se puede leer igual en los dos casos sin TRY_CONVERT.
        var sql = $"""
            SET DATEFORMAT dmy;
            {Select}
            WHERE e.IdPrueba = @Torneo AND e.Borrado = 'S' AND {Entero("e.Grupo2")} = @Federacion AND {Entero("e.IdTPV")} > 0
              AND COALESCE({Txt("e.ResultadoTPV", 20)}, '') <> '' AND {SinPagar}
            ORDER BY {Txt("e.Genero", 10)}, {Entero("e.PuntosInicio")}, e.IdEquipo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return Filas(await conexion.QueryAsync<Fila>(new CommandDefinition(sql,
            new { Torneo = idTorneo, Federacion = idFederacion }, cancellationToken: ct)).ConfigureAwait(false));
    }

    public async Task<DateTime?> FinInscripcionAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"SET DATEFORMAT dmy; SELECT {Fecha("t.FechaInscripcion")} FROM SFEP_Torneos AS t WHERE t.IdPrueba = @Torneo AND t.Borrado = 'N';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<DateTime?>(new CommandDefinition(sql, new { Torneo = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
    }

    // Lectura con tipos que admiten nulos (las columnas son de tipos variados); se descartan las filas sin equipo o torneo.
    private static List<EquipoSinPagarFila> Filas(IEnumerable<Fila> filas) => [.. filas
        .Where(f => f.IdEquipo is not null && f.IdTorneo is not null)
        .Select(f => new EquipoSinPagarFila(f.IdEquipo!.Value, f.IdTorneo!.Value, f.Torneo, f.FinInscripcion, f.NombreEquipo, f.Genero,
            f.Categoria, f.Importe, f.IdFederacion, f.Federacion, f.Email))];

    private sealed class Fila
    {
        public int? IdEquipo { get; set; }
        public int? IdTorneo { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FinInscripcion { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Genero { get; set; }
        public int? Categoria { get; set; }
        public decimal? Importe { get; set; }
        public int? IdFederacion { get; set; }
        public string? Federacion { get; set; }
        public string? Email { get; set; }
    }
}
