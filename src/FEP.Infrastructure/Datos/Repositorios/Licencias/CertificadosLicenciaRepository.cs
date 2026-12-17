using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Licencias;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// Solicitudes de certificados (SFEP_Certificados). Origen: Certificado_Intro.asp, Certificado_TPV.asp, Certificado_Pago.asp y
/// Certificado_OK.asp. Todo con parámetros (el ASP concatenaba lo tecleado) y lectura tolerante (BD en compatibilidad 100,
/// sin TRY_CONVERT). Como no hay esquema documentado de la tabla, el tipo y el largo de sus columnas se leen de sys.columns:
/// las fechas se escriben como texto dd/mm/aaaa si la columna es de texto (como el ASP) y los textos se recortan a su largo.
/// </summary>
internal sealed class CertificadosLicenciaRepository(IDbConnectionFactory conexiones) : ICertificadosLicenciaRepository
{
    private static string Txt(string columna, int largo = 100) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo.ToString(CultureInfo.InvariantCulture)}))))";

    public async Task<SolicitanteCertificadoFila?> PersonaAsync(string tipoLicencia, int licencia, int anio, CancellationToken ct)
    {
        // Como Certificado_Intro.asp: la ficha por su número de licencia de ese tipo, y federado si tiene la licencia del año tramitada.
        var columna = tipoLicencia switch { "S" => "f.LicenciaSilla", "T" => "f.LicenciaTecnico", _ => "f.LicenciaJugador" };
        var sql = $"""
            SELECT TOP (1) {Txt("f.NombreCompleto", 200)} AS NombreCompleto, {Txt("f.Nombre", 100)} AS Nombre, {Txt("f.Apellido1", 100)} AS Apellido1,
                   {Txt("f.Apellido2", 100)} AS Apellido2, {Fecha("f.FechaNac")} AS FechaNac,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Licencia AS l
                        WHERE l.IdLicencia = @Licencia AND l.Tipo = @Tipo AND l.Tramitado = 'S' AND {Entero("l.[Año]")} = @Anio) THEN 1 ELSE 0 END AS bit) AS Federado
            FROM SFEP_Fichas AS f
            WHERE {columna} = @Licencia;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPersona>(new CommandDefinition(sql,
            new { Licencia = licencia, Tipo = new DbString { Value = tipoLicencia, IsAnsi = true, Length = 1 }, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        if (f is null)
        {
            return null;
        }

        var nombre = !string.IsNullOrWhiteSpace(f.NombreCompleto)
            ? f.NombreCompleto
            : string.Join(' ', new[] { f.Nombre, f.Apellido1, f.Apellido2 }.Where(p => !string.IsNullOrWhiteSpace(p)));
        return new(string.Join(' ', nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries)), f.FechaNac, f.Federado);
    }

    public async Task<SolicitanteCertificadoFila?> ClubAsync(string idClub, int anio, CancellationToken ct)
    {
        // Como Certificado_Intro.asp y comboclubesCertificado.asp: un club que no está de baja (ni el 0000000 ni los «NO ELEGIR»,
        // como el buscador de clubes); federado si ha renovado este año.
        var sql = $"""
            SELECT TOP (1) {Txt("c.Club", 200)} AS Nombre,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Clubes_Licencia AS cl
                        WHERE cl.IdClub = c.IdClub AND cl.Renovado = 'S' AND {Entero("cl.[Año]")} = @Anio) THEN 1 ELSE 0 END AS bit) AS Federado
            FROM SFEP_Clubes AS c
            WHERE c.IdClub = @IdClub AND c.IdClub <> '0000000' AND c.Baja = 'N' AND (c.Club IS NULL OR c.Club NOT LIKE '%NO ELEGIR%');
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaClub>(new CommandDefinition(sql,
            new { IdClub = new DbString { Value = idClub, IsAnsi = true, Length = 20 }, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return f?.Nombre is { Length: > 0 } n ? new(n, null, f.Federado) : null;
    }

    public async Task<CertificadoGuardado> GuardarAsync(NuevoCertificado c, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(c);
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var cols = await ColumnasAsync(conexion, ct).ConfigureAwait(false);

        // Como Certificado_Intro.asp: pedido = contador de la pasarela de la FEP + 1 (aquí en la misma sentencia, sin carreras),
        // la solicitud con ese IdTPV y Fed 0. ResultadoTPV y FechaPago quedan vacíos hasta el pago.
        var sql = $"""
            SET NOCOUNT ON;
            DECLARE @Pedido int;
            UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = COALESCE({Entero("ContadorPasarela")}, 0) + 1 WHERE IdFederacion = 0;
            INSERT INTO SFEP_Certificados (FechaSolicitud, TipoCertificado, Anos, FechaRanking, Detalles, TipoSolicitante, NumLicencia, Jugador,
                DNI, Tutor, Movil, Email, IdTPV, Importe, idclub, club, Fed)
            VALUES (@Fecha, @Tipo, @Anos, @FechaRanking, @Detalles, @TipoSolicitante, @Licencia, @Jugador,
                @Dni, @Tutor, @Movil, @Email, @Pedido, @Importe, @IdClub, @Club, 0);
            SELECT CONVERT(int, SCOPE_IDENTITY()) AS Id, @Pedido AS Pedido;
            """;
        // DynamicParameters: con un objeto anónimo, Dapper no sabe mandar un DbString guardado en una propiedad «object».
        var parametros = new DynamicParameters();
        void Fecha(string nombre, string columna, string? texto, DateTime? valor)
        {
            if (cols.TryGetValue(columna, out var col) && col.Texto)
            {
                parametros.Add(nombre, Ansi(texto, col.Largo));
            }
            else
            {
                parametros.Add(nombre, valor, DbType.DateTime);
            }
        }

        DateTime? ranking = DateTime.TryParseExact(c.FechaRanking, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fr) ? fr : null;
        Fecha("Fecha", "FechaSolicitud", c.Ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), c.Ahora);
        Fecha("FechaRanking", "FechaRanking", c.FechaRanking, ranking);
        parametros.Add("Importe", c.Importe == decimal.Truncate(c.Importe) ? (int)c.Importe : c.Importe);   // el ASP guardaba enteros (5 o 15)
        parametros.AddDynamicParams(new
        {
            Tipo = Ansi(c.TipoCertificado, Largo(cols, "TipoCertificado")),
            Anos = Ansi(c.Anios, Largo(cols, "Anos")),
            Detalles = Ansi(c.Detalles, Largo(cols, "Detalles")),
            TipoSolicitante = Ansi(c.TipoSolicitante, Largo(cols, "TipoSolicitante")),
            c.Licencia,
            Jugador = Ansi(c.Solicitante, Largo(cols, "Jugador")),
            Dni = Ansi(c.Dni, Largo(cols, "DNI")),
            Tutor = Ansi(c.Tutor, Largo(cols, "Tutor")),
            Movil = Ansi(c.Movil, Largo(cols, "Movil")),
            Email = Ansi(c.Email, Largo(cols, "Email")),
            IdClub = Ansi(c.IdClub, Largo(cols, "idclub")),
            Club = Ansi(c.Club, Largo(cols, "club")),
        });

        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var g = await conexion.QuerySingleAsync<FilaGuardada>(new CommandDefinition(sql, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        await transaccion.CommitAsync(ct).ConfigureAwait(false);
        return new(g.Id, g.Pedido);
    }

    public async Task<CertificadoPagoFila?> PorPedidoAsync(int pedido, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP (1) c.Id, {Txt("c.TipoCertificado", 50)} AS TipoCertificado, {Txt("c.Anos", 200)} AS Anios,
                   {Txt("c.FechaRanking", 30)} AS FechaRanking, CAST(c.Detalles AS nvarchar(2000)) AS Detalles,
                   {Txt("c.TipoSolicitante", 30)} AS TipoSolicitante, {Entero("c.NumLicencia")} AS Licencia, {Txt("c.Jugador", 200)} AS Solicitante,
                   {Txt("c.club", 200)} AS Club, {Txt("c.Movil", 50)} AS Movil, {Txt("c.Email", 200)} AS Email, {Decimal("c.Importe")} AS Importe,
                   CAST(CASE WHEN {Txt("c.ResultadoTPV", 20)} IN (N'0000', N'000', N'0') THEN 1 ELSE 0 END AS bit) AS Pagado
            FROM SFEP_Certificados AS c
            WHERE {Entero("c.IdTPV")} = @Pedido
            ORDER BY c.Id DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPago>(new CommandDefinition(sql, new { Pedido = pedido }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new(f.Id, f.TipoCertificado, f.Anios, f.FechaRanking, f.Detalles, f.TipoSolicitante, f.Licencia, f.Solicitante,
            f.Club, f.Movil, f.Email, f.Importe, f.Pagado);
    }

    public Task<bool> MarcarPagadoAsync(int id, DateTime ahora, CancellationToken ct) => AnotarAsync(id, "0000", ahora, ct);

    public Task AnotarRechazoAsync(int id, string respuesta, DateTime ahora, CancellationToken ct) => AnotarAsync(id, respuesta, ahora, ct);

    /// <summary>Como Certificado_Pago.asp: ResultadoTPV con la respuesta de Redsys y FechaPago. Nunca pisa un pago ya bueno.</summary>
    private async Task<bool> AnotarAsync(int id, string respuesta, DateTime ahora, CancellationToken ct)
    {
        const string sql = """
            UPDATE SFEP_Certificados SET ResultadoTPV = @Respuesta, FechaPago = @Fecha
            WHERE Id = @Id AND (ResultadoTPV IS NULL OR LTRIM(RTRIM(CAST(ResultadoTPV AS nvarchar(20)))) NOT IN (N'0000', N'000', N'0'));
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var cols = await ColumnasAsync(conexion, ct).ConfigureAwait(false);
        var parametros = new DynamicParameters(new { Id = id, Respuesta = Ansi(respuesta, Largo(cols, "ResultadoTPV")) });
        if (cols.TryGetValue("FechaPago", out var col) && col.Texto)
        {
            parametros.Add("Fecha", Ansi(ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), col.Largo));
        }
        else
        {
            parametros.Add("Fecha", ahora, DbType.DateTime);
        }

        return await conexion.ExecuteAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    /// <summary>Columnas de texto de SFEP_Certificados con su largo (-1 = max), y las de fecha.</summary>
    private static async Task<Dictionary<string, Columna>> ColumnasAsync(System.Data.Common.DbConnection conexion, CancellationToken ct)
    {
        const string sql = """
            SELECT c.name AS Nombre,
                   CAST(CASE WHEN TYPE_NAME(c.system_type_id) IN (N'char', N'nchar', N'varchar', N'nvarchar', N'text', N'ntext') THEN 1 ELSE 0 END AS bit) AS Texto,
                   CASE WHEN c.max_length = -1 OR TYPE_NAME(c.system_type_id) IN (N'text', N'ntext') THEN -1
                        WHEN TYPE_NAME(c.system_type_id) IN (N'nchar', N'nvarchar') THEN c.max_length / 2 ELSE c.max_length END AS Largo
            FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID(N'dbo.SFEP_Certificados');
            """;
        var filas = await conexion.QueryAsync<Columna>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
        return filas.ToDictionary(f => f.Nombre, StringComparer.OrdinalIgnoreCase);
    }

    private static int Largo(Dictionary<string, Columna> cols, string columna) =>
        cols.TryGetValue(columna, out var c) && c.Texto ? c.Largo : -1;

    /// <summary>Texto como varchar, recortado al largo de la columna (sin largo conocido, hasta 4000).</summary>
    private static DbString Ansi(string? valor, int largo)
    {
        var v = valor ?? "";
        var max = largo > 0 ? largo : 4000;
        if (v.Length > max)
        {
            v = v[..max];
        }

        return new DbString { Value = v, IsAnsi = true, Length = Math.Max(v.Length, 1) };
    }

    private sealed class Columna
    {
        public string Nombre { get; set; } = "";
        public bool Texto { get; set; }
        public int Largo { get; set; }
    }

    private sealed class FilaPersona
    {
        public string? NombreCompleto { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public DateTime? FechaNac { get; set; }
        public bool Federado { get; set; }
    }

    private sealed class FilaClub
    {
        public string? Nombre { get; set; }
        public bool Federado { get; set; }
    }

    private sealed class FilaGuardada
    {
        public int Id { get; set; }
        public int Pedido { get; set; }
    }

    private sealed class FilaPago
    {
        public int Id { get; set; }
        public string? TipoCertificado { get; set; }
        public string? Anios { get; set; }
        public string? FechaRanking { get; set; }
        public string? Detalles { get; set; }
        public string? TipoSolicitante { get; set; }
        public int? Licencia { get; set; }
        public string? Solicitante { get; set; }
        public string? Club { get; set; }
        public string? Movil { get; set; }
        public string? Email { get; set; }
        public decimal? Importe { get; set; }
        public bool Pagado { get; set; }
    }
}
