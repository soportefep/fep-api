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
/// club nacional, federación e inhabilitación de la última) y Licencias_Intro.asp (ficha y licencia de silla: número = el mayor
/// de silla + 1, desde 1000). El pedido de Redsys sale del contador de la FEP (federación 0) y se guarda en
/// <c>SFEP_Licencia.OrderPasarela</c>. Todo con parámetros y, al escribir, en una transacción con los números tomados con bloqueo.
/// </summary>
internal sealed class AltaLicenciasRepository(IDbConnectionFactory conexiones, IReloj reloj) : IAltaLicenciasRepository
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

    public async Task<TarifaEncontrada?> TarifaAsync(int federacion, string tipo, int anioNacimiento, string? anio, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP 1 CAST(t.Texto AS nvarchar(200)) AS Texto, CAST(t.Precio AS decimal(18, 4)) AS Precio
            FROM SFEP_TarifasLicencia AS t
            WHERE t.IdFederacion = @Federacion AND t.Tipo = @Tipo
              AND {Entero("t.AnoInicial")} <= @Nacimiento AND {Entero("t.AnoFinal")} >= @Nacimiento
              AND (@Anio IS NULL OR {Entero("t.Ano")} <= @Anio)
            ORDER BY {Entero("t.Ano")} DESC, t.IdTarifa;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var t = await conexion.QueryFirstOrDefaultAsync<FilaTarifa>(new CommandDefinition(sql, new
        {
            Federacion = federacion,
            Tipo = Ansi(tipo, 5),
            Nacimiento = anioNacimiento,
            Anio = int.TryParse(anio, out var a) ? a : (int?)null,
        }, cancellationToken: ct)).ConfigureAwait(false);
        return t?.Precio is { } p ? new TarifaEncontrada(t.Texto, p) : null;
    }

    public async Task<IReadOnlyList<TarifaLicenciaFila>> TarifasSillaAsync(string anio, CancellationToken ct)
    {
        var sql = $"""
            SELECT CAST(t.Texto AS nvarchar(200)) AS Texto, CAST(t.Tipo AS nvarchar(10)) AS Tipo, {Entero("t.AnoInicial")} AS AnoInicial,
                   {Entero("t.AnoFinal")} AS AnoFinal, CAST(t.Precio AS decimal(18, 4)) AS Precio
            FROM SFEP_TarifasLicencia AS t
            WHERE t.IdFederacion = 0 AND t.Tipo = 'S'
              AND {Entero("t.Ano")} = (SELECT MAX({Entero("u.Ano")}) FROM SFEP_TarifasLicencia AS u
                                       WHERE u.IdFederacion = 0 AND u.Tipo = 'S' AND {Entero("u.Ano")} <= @Anio)
            ORDER BY t.AnoInicial, t.IdTarifa;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTarifaCompleta>(new CommandDefinition(sql, new { Anio = int.TryParse(anio, out var a) ? a : 0 }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(t => new TarifaLicenciaFila(t.Texto, t.Tipo, t.AnoInicial, t.AnoFinal, t.Precio))];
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
            var archivo = await guardarJustificante().ConfigureAwait(false);
            const string sqlAdjunto = """
                SET DATEFORMAT dmy;
                INSERT INTO SFEP_Fichas_Adjuntos (IdFicha, Descripcion, Archivo, Icono, Borrado, QuienMod, FechaMod)
                VALUES (@Ficha, @Texto, @Archivo, @Icono, 'N', @Quien, @Fecha);
                """;
            await conexion.ExecuteAsync(new CommandDefinition(sqlAdjunto, new
            {
                Ficha = r.IdFicha,
                Texto = "Resguardo Transferencia " + r.Anio,
                Archivo = archivo,
                Icono = Path.GetExtension(archivo).TrimStart('.'),
                Quien = QuienWeb,
                Fecha = Ahora,
            }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return pedido;
    }

    public async Task<IReadOnlyList<FichaSillaFila>> FichasSillaAsync(
        string dni, string nombre, string apellido1, string apellido2, DateOnly fechaNacimiento, CancellationToken ct)
    {
        // El DNI se compara sin espacios, guiones ni puntos; el nombre, sin mayúsculas ni tildes (intercalación AI).
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT f.IdFicha, {Txt("f.DNI", 30)} AS Dni, {Txt("f.Nombre", 100)} AS Nombre, {Txt("f.Apellido1", 100)} AS Apellido1,
                   {Txt("f.Apellido2", 100)} AS Apellido2, {Fecha("f.FechaNac")} AS FechaNac, {Entero("f.LicenciaSilla")} AS LicenciaSilla
            FROM SFEP_Fichas AS f
            WHERE REPLACE(REPLACE(REPLACE({Txt("f.DNI", 30)}, '-', ''), '.', ''), ' ', '') = @Dni
               OR ({Txt("f.Nombre", 100)} COLLATE Modern_Spanish_CI_AI = @Nombre
                   AND {Txt("f.Apellido1", 100)} COLLATE Modern_Spanish_CI_AI = @Apellido1
                   AND {Txt("f.Apellido2", 100)} COLLATE Modern_Spanish_CI_AI = @Apellido2
                   AND {Fecha("f.FechaNac")} = @FechaNac);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaFichaSilla>(new CommandDefinition(sql, new
        {
            Dni = dni,
            Nombre = nombre,
            Apellido1 = apellido1,
            Apellido2 = apellido2,
            FechaNac = fechaNacimiento.ToDateTime(TimeOnly.MinValue),
        }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new FichaSillaFila(f.IdFicha, f.Dni, f.Nombre, f.Apellido1, f.Apellido2, f.FechaNac, f.LicenciaSilla))];
    }

    public async Task<LicenciaSillaAnioFila?> LicenciaSillaAsync(int idFicha, string anio, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP 1 {Txt("l.Estado", 10)} AS Estado, {Txt("l.Tramitado", 60)} AS Tramitado
            FROM SFEP_Licencia AS l
            WHERE l.IdFicha = @Ficha AND l.Tipo = 'S' AND {Txt("l.Año", 10)} = @Anio;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaEstado>(new CommandDefinition(sql, new { Ficha = idFicha, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new LicenciaSillaAnioFila(f.Estado, f.Tramitado);
    }

    public async Task<(int Licencia, int Pedido)> GuardarSillaAsync(NuevaLicenciaSilla s, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Pedido int;
            UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            DECLARE @Lic int = @Licencia;
            IF @Lic IS NULL
                SET @Lic = (SELECT COALESCE(MAX(IdLicencia) + 1, 1000) FROM SFEP_Licencia WITH (UPDLOCK, HOLDLOCK) WHERE Tipo = 'S');
            DECLARE @Ficha int = @IdFicha;
            IF @Ficha IS NULL
            BEGIN
                SET @Ficha = (SELECT COALESCE(MAX(IdFicha), 0) + 1 FROM SFEP_Fichas WITH (UPDLOCK, HOLDLOCK));
                INSERT INTO SFEP_Fichas (IdFicha, Nombre, Apellido1, Apellido2, DNI, Genero, FechaNac, Menor, Nacionalidad, Espanol,
                    Comunitario, Residente, AfiliadoFIP, DobleNacionalidad, SegundaNacionalidad, Domicilio, Comunidad, Localidad, CP,
                    Provincia, LicenciaSilla, Telefono, Movil, Email, FP, ModUsuario, ModFecha, Apellidos, NombreCompleto,
                    ResidenciaPermanente, Funcionalidad)
                VALUES (@Ficha, @Nombre, @Apellido1, @Apellido2, @Dni, @Genero, @FechaNac, @Menor, @Nacionalidad, @Espanol,
                    @Comunitario, @Residente, 'N', 'N', 0, @Domicilio, @Comunidad, @Localidad, @Cp,
                    @Provincia, @Lic, @Telefono, @Telefono, @Email, 'P', @Quien, @Fecha, @Apellidos, @NombreCompleto,
                    'N', @Funcionalidad);
            END
            ELSE
                UPDATE SFEP_Fichas SET LicenciaSilla = @Lic, Domicilio = @Domicilio, Comunidad = @Comunidad, Localidad = @Localidad,
                    CP = @Cp, Provincia = @Provincia, Movil = @Telefono, Email = @Email, Funcionalidad = @Funcionalidad,
                    ModUsuario = @Quien, ModFecha = @Fecha
                WHERE IdFicha = @Ficha;
            IF EXISTS (SELECT 1 FROM SFEP_Licencia WITH (UPDLOCK, HOLDLOCK) WHERE IdFicha = @Ficha AND Tipo = 'S' AND {Txt("Año", 10)} = @Anio)
                UPDATE SFEP_Licencia SET IdLicencia = @Lic, Precio = @Precio, Categoria = @Categoria, FechaRenovacion = @Fecha, FP = 'P',
                    Estado = 'PE', FechaCambioEstado = @Fecha, Tramitado = 'N', Modfecha = @Fecha, ModUsuario = @Quien, OrderPasarela = @Pedido
                WHERE IdFicha = @Ficha AND Tipo = 'S' AND {Txt("Año", 10)} = @Anio;
            ELSE
                INSERT INTO SFEP_Licencia (IdFicha, Año, IdLicencia, Tipo, Precio, Categoria, ClubLicencia, ClubNacional, FechaRenovacion,
                    FP, Estado, FechaCambioEstado, Tramitado, FechaTramitado, Federacion, Modfecha, ModUsuario, Inhabilitada, OrderPasarela)
                VALUES (@Ficha, @Anio, @Lic, 'S', @Precio, @Categoria, '-', '-', @Fecha,
                    'P', 'PE', @Fecha, 'N', @Fecha, 0, @Fecha, @Quien, 'N', @Pedido);
            SELECT @Lic AS Licencia, @Pedido AS Pedido;
            """;
        var (lic, pedido) = await conexion.QuerySingleAsync<(int, int)>(new CommandDefinition(sql, new
        {
            s.IdFicha,
            s.Licencia,
            Anio = Ansi(s.Anio, 10),
            s.Precio,
            s.Categoria,
            s.Dni,
            s.Nombre,
            s.Apellido1,
            s.Apellido2,
            Genero = Ansi(s.Genero, 1),
            FechaNac = Ansi(s.FechaNacimiento.ToString("d/M/yyyy", CultureInfo.InvariantCulture), 10),
            Menor = Ansi(s.Menor ? "S" : "N", 1),
            s.Nacionalidad,
            Espanol = Ansi(s.Espanol ? "S" : "N", 1),
            Comunitario = Ansi(s.Comunitario ? "S" : "N", 1),
            Residente = Ansi(s.Residente ? "S" : "N", 1),
            s.Domicilio,
            s.Comunidad,
            s.Localidad,
            s.Cp,
            s.Provincia,
            s.Telefono,
            s.Email,
            Apellidos = $"{s.Apellido1} {s.Apellido2}".Trim(),
            NombreCompleto = $"{s.Nombre} {s.Apellido1} {s.Apellido2}".Trim(),
            s.Funcionalidad,
            Quien = QuienWeb,
            Fecha = Ahora,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return (lic, pedido);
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

    public async Task MarcarPagadoAsync(PedidoLicenciaFila p, int pedido, CancellationToken ct)
    {
        // Como Licencias_TPV_Ok.asp / Licencias_TPV_Pago.asp: pagada, a falta de tramitar. Un jugador no español queda
        // para revisar por la FEP (Licencias_TPV_Jugador.asp).
        var sql = $"""
            SET DATEFORMAT dmy;
            UPDATE SFEP_Licencia SET Estado = 'PA', CodigoPasarela = '0000', FechaCambioEstado = @Fecha, Modfecha = @Fecha
            WHERE OrderPasarela = @Pedido AND IdFicha = @Ficha AND Tipo = @Tipo;
            IF @Tipo = 'J' AND @Espanol <> 'S'
                UPDATE SFEP_Fichas SET AutorizadoFEP = 'N', ARevisarFEP = 'S', CambiosNac = @Cambios WHERE IdFicha = @Ficha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, new
        {
            Pedido = pedido,
            Ficha = p.IdFicha,
            Tipo = Ansi(p.Tipo, 1),
            Espanol = Ansi((p.Espanol ?? "S").Trim().ToUpperInvariant(), 1),
            Cambios = "Renovado " + p.Anio,
            Fecha = Ahora,
        }, cancellationToken: ct)).ConfigureAwait(false);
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

    private sealed class FilaTarifaCompleta
    {
        public string? Texto { get; set; }
        public string? Tipo { get; set; }
        public int? AnoInicial { get; set; }
        public int? AnoFinal { get; set; }
        public decimal? Precio { get; set; }
    }

    private sealed class FilaFichaSilla
    {
        public int IdFicha { get; set; }
        public string? Dni { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public DateTime? FechaNac { get; set; }
        public int? LicenciaSilla { get; set; }
    }

    private sealed class FilaEstado
    {
        public string? Estado { get; set; }
        public string? Tramitado { get; set; }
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
}
