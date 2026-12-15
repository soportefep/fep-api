using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Comun;
using FEP.Application.Licencias;
using FEP.Infrastructure.Datos.Repositorios.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// Licencias que se piden y pagan en la web, como Licencias_RenovarJugador.asp (licencia de jugador del año copiando club,
/// club nacional, federación e inhabilitación de la última). El pedido de Redsys sale del contador de la FEP (federación 0) y se guarda en
/// <c>SFEP_Licencia.OrderPasarela</c>. Todo con parámetros y, al escribir, en una transacción con los números tomados con bloqueo.
/// </summary>
internal sealed partial class AltaLicenciasRepository(IDbConnectionFactory conexiones, IReloj reloj) : IAltaLicenciasRepository
{
    /// <summary>Usuario «web» de ModUsuario/QuienMod, como el ASP.</summary>
    private const int QuienWeb = 48;

    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    private static DbString Ansi(string? valor, int largo) => new() { Value = valor ?? "", IsAnsi = true, Length = largo };

    private DbString Ahora => Ansi(reloj.AhoraMadrid.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), 30);

    public async Task<LicenciaJugadorFila?> LicenciaJugadorAsync(int licencia, string anio, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT TOP 1 f.IdFicha, l.IdLicencia AS Licencia, {Txt("f.Nombre", 100)} AS Nombre, {Txt("f.Apellido1", 100)} AS Apellido1,
                   {Txt("f.Apellido2", 100)} AS Apellido2, {Txt("f.Email", 150)} AS Email, {Fecha("f.FechaNac")} AS FechaNac,
                   {Txt("f.Espanol", 5)} AS Espanol, {Txt("l.Año", 10)} AS Anio, {Entero("l.Federacion")} AS Federacion,
                   {Txt("fe.Federacion", 200)} AS NombreFederacion, {Txt("fe.GestInd", 5)} AS GestInd,
                   {Txt("l.Tramitado", 60)} AS Tramitado, {Txt("l.Estado", 10)} AS Estado
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Fichas AS f ON f.LicenciaJugador = l.IdLicencia
            LEFT JOIN SFEP_Federaciones AS fe ON fe.IdFederacion = l.Federacion
            WHERE l.IdLicencia = @Licencia AND l.Tipo = 'J' AND {Entero("l.Año")} <= @AnioNum
            ORDER BY {Entero("l.Año")} DESC, f.IdFicha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaJugador>(new CommandDefinition(sql, new
        {
            Licencia = licencia,
            AnioNum = int.Parse(anio, CultureInfo.InvariantCulture),
        }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new LicenciaJugadorFila(f.IdFicha, f.Licencia, f.Nombre, f.Apellido1, f.Apellido2, f.Email, f.FechaNac,
            f.Espanol, f.Anio, f.Federacion, f.NombreFederacion, f.GestInd, f.Tramitado, f.Estado);
    }

    public async Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await ClavePersonal.CorrectaAsync(conexion, licencia, clave, ct).ConfigureAwait(false);
    }

    public async Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string anio, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP 1 CAST(t.Texto AS nvarchar(200)) AS Texto, CAST(t.Precio AS decimal(18, 4)) AS Precio
            FROM SFEP_TarifasLicencia AS t
            WHERE t.IdFederacion = @Federacion AND t.Tipo = @Tipo
              AND {Entero("t.AnoInicial")} <= @Nacimiento AND {Entero("t.AnoFinal")} >= @Nacimiento
              AND {Entero("t.Ano")} = @Anio
            ORDER BY t.IdTarifa;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var t = await conexion.QueryFirstOrDefaultAsync<FilaTarifa>(new CommandDefinition(sql, new
        {
            Federacion = federacion,
            Tipo = Ansi(tipo, 5),
            Nacimiento = anioNacimiento,
            Anio = int.Parse(anio, CultureInfo.InvariantCulture),
        }, cancellationToken: ct)).ConfigureAwait(false);
        return t?.Precio is { } p ? new TarifaEncontrada(t.Texto, p) : null;
    }

    public async Task<int> RenovarJugadorAsync(RenovacionJugador r, Func<Task<string>>? guardarJustificante, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Pedido int = 0;
            IF @Fp = 'P'
                UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            IF EXISTS (SELECT 1 FROM SFEP_Licencia WITH (UPDLOCK, HOLDLOCK) WHERE IdLicencia = @Licencia AND Tipo = 'J' AND {Txt("Año", 10)} = @Anio)
                UPDATE SFEP_Licencia SET Precio = @Precio, Categoria = @Categoria, FechaRenovacion = @Fecha, FP = @Fp, Estado = 'PE',
                    FechaCambioEstado = @Fecha, Tramitado = 'N', Modfecha = @Fecha, ModUsuario = @Quien, OrderPasarela = @Pedido
                WHERE IdLicencia = @Licencia AND Tipo = 'J' AND {Txt("Año", 10)} = @Anio;
            ELSE
                INSERT INTO SFEP_Licencia (IdFicha, IdLicencia, Tipo, Año, Precio, Categoria, ClubLicencia, ClubNacional, FechaRenovacion,
                    FP, Estado, FechaCambioEstado, Tramitado, Federacion, ModUsuario, Modfecha, InhabilitadaAut, Inhabilitada, OrderPasarela)
                SELECT TOP 1 @Ficha, l.IdLicencia, 'J', @Anio, @Precio, @Categoria, l.ClubLicencia, l.ClubNacional, @Fecha,
                    @Fp, 'PE', @Fecha, 'N', l.Federacion, @Quien, @Fecha, l.InhabilitadaAut, l.Inhabilitada, @Pedido
                FROM SFEP_Licencia AS l
                WHERE l.IdLicencia = @Licencia AND l.Tipo = 'J'
                ORDER BY {Entero("l.Año")} DESC;
            SELECT @Pedido;
            """;
        var pedido = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new
        {
            Ficha = r.IdFicha,
            r.Licencia,
            Anio = Ansi(r.Anio, 10),
            r.Precio,
            Categoria = r.Categoria,
            Fp = Ansi(r.FormaPago, 1),
            Fecha = Ahora,
            Quien = QuienWeb,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);

        if (guardarJustificante is not null)
        {
            await AdjuntarAsync(conexion, tx, r.IdFicha, r.Anio, await guardarJustificante().ConfigureAwait(false), ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return pedido;
    }

    public async Task<PedidoLicenciaFila?> PorPedidoAsync(int pedido, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP 1 l.IdFicha, l.IdLicencia AS Licencia, {Txt("l.Tipo", 5)} AS Tipo, {Txt("l.Año", 10)} AS Anio,
                   CAST(l.Precio AS decimal(18, 4)) AS Precio, {Txt("l.CodigoPasarela", 20)} AS CodigoPasarela, {Txt("l.Estado", 10)} AS Estado,
                   {Txt("f.Nombre", 100)} + N' ' + {Txt("f.Apellido1", 100)} AS Nombre, {Txt("f.Email", 150)} AS Email,
                   {Txt("f.Espanol", 5)} AS Espanol
            FROM SFEP_Licencia AS l
            LEFT JOIN SFEP_Fichas AS f ON f.IdFicha = l.IdFicha
            WHERE l.OrderPasarela = @Pedido AND l.Tipo IN ('J', 'S');
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPedido>(new CommandDefinition(sql, new { Pedido = pedido }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new PedidoLicenciaFila(f.IdFicha, f.Licencia, f.Tipo ?? "", f.Anio ?? "", f.Precio, f.CodigoPasarela, f.Estado, f.Nombre, f.Email, f.Espanol);
    }

    public async Task<DatosAvisoLicencia?> DatosAvisoAsync(PedidoLicenciaFila p, CancellationToken ct)
    {
        // El alta deja al padre, la madre o el tutor/a en el historial de la ficha.
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT TOP 1 {Txt("f.DNI", 30)} AS Dni, {Fecha("f.FechaNac")} AS FechaNac,
                   COALESCE(NULLIF({Txt("f.Movil", 30)}, N''), {Txt("f.Telefono", 30)}) AS Telefono, {Txt("l.Categoria", 50)} AS Categoria,
                   (SELECT TOP 1 {Txt("c.Club", 200)} FROM SFEP_Clubes AS c WHERE c.IdClub = l.ClubLicencia) AS Club,
                   CASE WHEN EXISTS (SELECT 1 FROM SFEP_Licencia AS o WHERE o.IdFicha = l.IdFicha AND o.Tipo = 'J'
                                     AND {Entero("o.Año")} < {Entero("l.Año")}) THEN 0 ELSE 1 END AS EsAlta,
                   (SELECT TOP 1 {Txt("h.DatoNuevo", 300)} FROM SFEP_HistorialCambios AS h
                    WHERE h.IdFicha = l.IdFicha AND h.Campo = 'Tutor' ORDER BY {Fecha("h.modFecha")} DESC) AS Tutor
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Fichas AS f ON f.IdFicha = l.IdFicha
            WHERE l.IdFicha = @Ficha AND l.IdLicencia = @Licencia AND l.Tipo = 'J' AND {Txt("l.Año", 10)} = @Anio;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaAviso>(new CommandDefinition(
            sql, new { Ficha = p.IdFicha, p.Licencia, Anio = Ansi(p.Anio, 10) }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new DatosAvisoLicencia(f.EsAlta == 1, f.Dni, f.FechaNac, f.Telefono, f.Club, f.Categoria, f.EsAlta == 1 ? f.Tutor : null);
    }

    public async Task<bool> MarcarPagadoAsync(PedidoLicenciaFila p, int pedido, CancellationToken ct)
    {
        // Como Licencias_TPV_Ok.asp / Licencias_TPV_Pago.asp: pagada, a falta de tramitar. Un jugador no español queda
        // para revisar por la FEP (Licencias_TPV_Jugador.asp).
        var sql = $"""
            SET DATEFORMAT dmy;
            DECLARE @Hechas int;
            UPDATE SFEP_Licencia SET Estado = 'PA', CodigoPasarela = '0000', FechaCambioEstado = @Fecha, Modfecha = @Fecha
            WHERE OrderPasarela = @Pedido AND IdFicha = @Ficha AND Tipo = @Tipo
              AND (CodigoPasarela IS NULL OR CAST(CodigoPasarela AS nvarchar(20)) <> N'0000');
            SET @Hechas = @@ROWCOUNT;
            IF @Hechas > 0 AND @Tipo = 'J' AND @Espanol <> 'S'
                UPDATE SFEP_Fichas SET AutorizadoFEP = 'N', ARevisarFEP = 'S', CambiosNac = @Cambios WHERE IdFicha = @Ficha;
            SELECT @Hechas;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new
        {
            Pedido = pedido,
            Ficha = p.IdFicha,
            Tipo = Ansi(p.Tipo, 1),
            Espanol = Ansi((p.Espanol ?? "S").Trim().ToUpperInvariant(), 1),
            Cambios = "Renovado " + p.Anio,
            Fecha = Ahora,
        }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task AnotarRechazoAsync(PedidoLicenciaFila p, int pedido, string codigo, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(
            "UPDATE SFEP_Licencia SET CodigoPasarela = @Codigo WHERE OrderPasarela = @Pedido AND IdFicha = @Ficha AND Tipo = @Tipo AND (CodigoPasarela IS NULL OR CAST(CodigoPasarela AS nvarchar(20)) <> N'0000');",
            new { Codigo = Ansi(codigo, 10), Pedido = pedido, Ficha = p.IdFicha, Tipo = Ansi(p.Tipo, 1) }, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaJugador
    {
        public int IdFicha { get; set; }
        public int Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Email { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Espanol { get; set; }
        public string? Anio { get; set; }
        public int? Federacion { get; set; }
        public string? NombreFederacion { get; set; }
        public string? GestInd { get; set; }
        public string? Tramitado { get; set; }
        public string? Estado { get; set; }
    }

    private sealed class FilaTarifa
    {
        public string? Texto { get; set; }
        public decimal? Precio { get; set; }
    }

    private sealed class FilaPedido
    {
        public int IdFicha { get; set; }
        public int Licencia { get; set; }
        public string? Tipo { get; set; }
        public string? Anio { get; set; }
        public decimal? Precio { get; set; }
        public string? CodigoPasarela { get; set; }
        public string? Estado { get; set; }
        public string? Nombre { get; set; }
        public string? Email { get; set; }
        public string? Espanol { get; set; }
    }

    private sealed class FilaAviso
    {
        public string? Dni { get; set; }
        public DateTime? FechaNac { get; set; }
        public string? Telefono { get; set; }
        public string? Categoria { get; set; }
        public string? Club { get; set; }
        public int EsAlta { get; set; }
        public string? Tutor { get; set; }
    }
}
