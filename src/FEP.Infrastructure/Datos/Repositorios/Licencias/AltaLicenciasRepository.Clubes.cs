using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Licencias;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>
/// Alta y renovación de clubes, como Clubes_Nuevo.asp y Clubes_LIcenciaNueva.asp de la gestión. <c>SFEP_Clubes_Licencia</c> no tiene
/// dónde guardar el pedido de Redsys, así que cada paso se anota en <c>SFEP_Clubes_HistorialCambios</c>, que la gestión ya enseña en la
/// ficha del club: «Alta web» o «Renovación web» (año → pedido), «Contacto web», «Pago web» y «Rechazo web» (código → pedido).
/// </summary>
internal sealed partial class AltaLicenciasRepository
{
    private const string AltaWeb = "Alta web";
    private const string RenovacionWeb = "Renovación web";
    private const string Anotar = "INSERT INTO SFEP_Clubes_HistorialCambios (IdClub, Campo, DatoAnterior, DatoNuevo, FechaMod, QuienMod)";

    /// <summary>Al día: renovado, pagado o con la domiciliación en curso.</summary>
    private static string AlDia(string l) => $"({Txt(l + ".Renovado", 5)} = N'S' OR {Txt(l + ".Estado", 10)} IN (N'PA', N'EC'))";

    private static string CifLimpio(string columna) => $"REPLACE(REPLACE(REPLACE({Txt(columna, 30)}, '-', ''), '.', ''), ' ', '')";

    public async Task<IReadOnlyList<ClubAfiliadoFila>> ClubesAfiliablesAsync(int comunidad, string anio, CancellationToken ct)
    {
        var sql = $"""
            SELECT {Txt("c.IdClub", 20)} AS IdClub, {Txt("c.Club", 200)} AS Nombre, {Txt("c.Localidad", 150)} AS Localidad,
                   CASE WHEN EXISTS (SELECT 1 FROM SFEP_Clubes_Licencia AS l
                                     WHERE l.IdClub = c.IdClub AND {Txt("l.Año", 10)} = @Anio AND {AlDia("l")}) THEN 1 ELSE 0 END AS AlDia
            FROM SFEP_Clubes AS c
            INNER JOIN SFEP_Provincias AS p ON p.IdProvincia = c.Provincia
            WHERE p.IdComunidad = @Comunidad AND c.Baja = 'N'
              AND COALESCE(c.Independiente, 'N') <> 'S' AND {Txt("c.Club", 200)} NOT LIKE N'INDEPENDIENTE%'
              AND {Txt("c.Club", 200)} <> N'' AND {Txt("c.Club", 200)} NOT LIKE N'%NO ELEGIR%'
            ORDER BY Nombre;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClubAfiliado>(new CommandDefinition(
            sql, new { Comunidad = comunidad, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(c => new ClubAfiliadoFila(c.IdClub ?? "", c.Nombre, c.Localidad, c.AlDia == 1))];
    }

    /// <summary>La cuota del año en PE (nueva o la que hubiera sin pagar), su pedido y las anotaciones del historial.</summary>
    private static string CuotaPendiente => $"""
        UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
        IF EXISTS (SELECT 1 FROM SFEP_Clubes_Licencia WHERE IdClub = @Id AND {Txt("Año", 10)} = @Anio)
            UPDATE SFEP_Clubes_Licencia SET Importe = @Importe, Estado = 'PE', FP = 'P', QuienMod = @Quien, FechaMod = @Fecha
            WHERE IdClub = @Id AND {Txt("Año", 10)} = @Anio;
        ELSE
            INSERT INTO SFEP_Clubes_Licencia (IdClub, Año, Importe, Renovado, Estado, FP, IBAN, Banco, Oficina, DC, Cuenta, QuienMod, FechaMod)
            VALUES (@Id, @Anio, @Importe, 'N', 'PE', 'P', '', '', '', '', '', @Quien, @Fecha);
        {Anotar}
        VALUES (@Id, @Que, @Anio, CAST(@Pedido AS varchar(12)), @Fecha, @Quien);
        {Anotar}
        VALUES (@Id, 'Contacto web', CAST(@Pedido AS varchar(12)),
            CASE WHEN COL_LENGTH('SFEP_Clubes_HistorialCambios', 'DatoNuevo') IN (-1, 16) THEN @Contacto
                 ELSE LEFT(@Contacto, COL_LENGTH('SFEP_Clubes_HistorialCambios', 'DatoNuevo')) END, @Fecha, @Quien);
        """;

    public async Task<int?> RenovarClubAsync(string idClub, string anio, decimal importe, string contacto, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Pedido int = 0;
            IF EXISTS (SELECT 1 FROM SFEP_Clubes_Licencia AS l WITH (UPDLOCK, HOLDLOCK)
                       WHERE l.IdClub = @Id AND {Txt("l.Año", 10)} = @Anio AND {AlDia("l")})
            BEGIN
                SELECT 0;
                RETURN;
            END;
            {CuotaPendiente}
            SELECT @Pedido;
            """;
        var pedido = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new
        {
            Id = Ansi(idClub, 20),
            Anio = Ansi(anio, 10),
            Importe = importe,
            Que = Ansi(RenovacionWeb, 30),
            Contacto = contacto,
            Quien = QuienWeb,
            Fecha = Ahora,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return pedido > 0 ? pedido : null;
    }

    public async Task<(ResultadoAltaClub Resultado, string IdClub, int Pedido)> GuardarClubAsync(
        NuevoClub n, string anio, decimal importe, string contacto, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);

        // El código es el de la gestión: comunidad (CodigoClub), provincia con dos cifras y el siguiente de tres. El bloqueo de los
        // clubes pone las altas en fila.
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Pedido int, @Prefijo varchar(10), @Ultimo int, @Id varchar(20), @Baja nvarchar(5);
            SET @Pedido = 0;
            SELECT @Prefijo = {Txt("CodigoClub", 5)} + RIGHT('0' + CAST(@Provincia AS varchar(5)), 2) FROM SFEP_Comunidades WHERE IdComunidad = @Comunidad;
            SELECT @Ultimo = COALESCE(MAX({Entero("RIGHT(RTRIM(IdClub), 3)")}), 0) FROM SFEP_Clubes WITH (UPDLOCK, HOLDLOCK) WHERE LEFT(IdClub, 4) = @Prefijo;
            SELECT TOP 1 @Baja = COALESCE({Txt("c.Baja", 5)}, N'N')
            FROM SFEP_Clubes AS c
            WHERE c.Comunidad = @Comunidad
              AND ({CifLimpio("c.CIF")} = @Cif OR {CifLimpio("c.Ciffiscal")} = @Cif OR {Txt("c.Club", 200)} COLLATE Modern_Spanish_CI_AI = @Nombre)
            ORDER BY CASE WHEN c.Baja = 'S' THEN 1 ELSE 0 END;
            IF @Baja IS NOT NULL
            BEGIN
                SELECT CASE WHEN @Baja = N'S' THEN 2 ELSE 1 END AS Resultado, '' AS IdClub, 0 AS Pedido;
                RETURN;
            END;
            IF @Prefijo IS NULL OR LEN(@Prefijo) <> 4 OR @Ultimo >= 999
            BEGIN
                RAISERROR('No se puede dar un codigo al club nuevo.', 16, 1);
                RETURN;
            END;
            SET @Id = @Prefijo + RIGHT('000' + CAST(@Ultimo + 1 AS varchar(5)), 3);
            INSERT INTO SFEP_Clubes (IdClub, Club, NumPistas, Email, Renovado, Contacto, Presidente, Pais, Comunidad, Provincia, Localidad, CP,
                Telefono, Telefono2, Fax, Direccion, CIF, Web, ModUsuario, ModFecha, Independiente, fp, IBAN, Banco, Oficina, DC, Cuenta, Baja,
                NumRegistro, PistasCubMuro, PistasCubCristal, PistasDesCristal, PistasDesMuro, PistasInd, ReservaWeb, ReservaSMS, ReservaTelf,
                Clases, OrganizaPartidos, DireccionFiscal, LocalidadFiscal, CPFiscal, ProvinciaFiscal, TPV, MailingFEP, MailingProv,
                NombreFiscal, EmailFiscal, Ciffiscal, Isla)
            VALUES (@Id, @Nombre, @NumPistas, @Email, 'N', @Persona, @Presidente, 71, @Comunidad, @Provincia, @Localidad, @Cp,
                @Telefono, '', '', @Direccion, @Cif, @Web, @Quien, @Fecha, 'N', 'P', '', '', '', '', '', 'N',
                '', @MuroCubiertas, @CristalCubiertas, @CristalDescubiertas, @MuroDescubiertas, @Individuales, 'N', 'N', 'N',
                'N', 'N', @Direccion, @Localidad, @Cp, @Provincia, 'N', 'S', 'S',
                @Nombre, @Email, @Cif, '');
            {CuotaPendiente}
            SELECT 0 AS Resultado, @Id AS IdClub, @Pedido AS Pedido;
            """;
        var r = await conexion.QuerySingleAsync<FilaAltaClub>(new CommandDefinition(sql, new
        {
            n.Nombre,
            n.Cif,
            n.Presidente,
            Persona = n.Contacto,
            n.Direccion,
            n.Localidad,
            n.Cp,
            n.Comunidad,
            n.Provincia,
            n.Telefono,
            n.Email,
            n.Web,
            n.CristalCubiertas,
            n.CristalDescubiertas,
            n.MuroCubiertas,
            n.MuroDescubiertas,
            n.Individuales,
            NumPistas = n.CristalCubiertas + n.CristalDescubiertas + n.MuroCubiertas + n.MuroDescubiertas + n.Individuales,
            Anio = Ansi(anio, 10),
            Importe = importe,
            Que = Ansi(AltaWeb, 30),
            Contacto = contacto,
            Quien = QuienWeb,
            Fecha = Ahora,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return ((ResultadoAltaClub)r.Resultado, r.IdClub ?? "", r.Pedido);
    }

    public async Task<PedidoClubFila?> PedidoClubAsync(int pedido, CancellationToken ct)
    {
        var sql = $"""
            SELECT TOP 1 {Txt("h.IdClub", 20)} AS IdClub, {Txt("h.DatoAnterior", 10)} AS Anio, {Txt("c.Club", 200)} AS Club,
                   CAST(l.Importe AS decimal(18, 4)) AS Importe, CASE WHEN {Txt("h.Campo", 60)} = @Alta THEN 1 ELSE 0 END AS EsAlta,
                   (SELECT TOP 1 {Txt("k.DatoNuevo", 300)} FROM SFEP_Clubes_HistorialCambios AS k
                    WHERE k.IdClub = h.IdClub AND {Txt("k.Campo", 60)} = N'Contacto web' AND {Txt("k.DatoAnterior", 60)} = @Pedido) AS Contacto,
                   CASE WHEN EXISTS (SELECT 1 FROM SFEP_Clubes_HistorialCambios AS k
                                     WHERE k.IdClub = h.IdClub AND {Txt("k.Campo", 60)} = N'Pago web' AND {Txt("k.DatoNuevo", 60)} = @Pedido) THEN 1 ELSE 0 END AS Pagado
            FROM SFEP_Clubes_HistorialCambios AS h
            LEFT JOIN SFEP_Clubes AS c ON c.IdClub = {Txt("h.IdClub", 20)}
            LEFT JOIN SFEP_Clubes_Licencia AS l ON l.IdClub = {Txt("h.IdClub", 20)} AND {Txt("l.Año", 10)} = {Txt("h.DatoAnterior", 10)}
            WHERE {Txt("h.Campo", 60)} IN (@Alta, @Renovacion) AND {Txt("h.DatoNuevo", 60)} = @Pedido;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaPedidoClub>(new CommandDefinition(sql, new
        {
            Pedido = pedido.ToString(CultureInfo.InvariantCulture),
            Alta = AltaWeb,
            Renovacion = RenovacionWeb,
        }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new PedidoClubFila(f.IdClub ?? "", f.Anio ?? "", f.Club, f.Importe, f.EsAlta == 1, f.Contacto, f.Pagado == 1);
    }

    public async Task<MarcaPagoClub> MarcarClubPagadoAsync(PedidoClubFila p, int pedido, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);

        // El bloqueo de la cuota pone en fila la notificación y la vuelta a la web, que llegan a la vez.
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @AlDia int;
            SELECT @AlDia = CASE WHEN {AlDia("l")} THEN 1 ELSE 0 END
            FROM SFEP_Clubes_Licencia AS l WITH (UPDLOCK, HOLDLOCK) WHERE l.IdClub = @Id AND {Txt("l.Año", 10)} = @Anio;
            IF EXISTS (SELECT 1 FROM SFEP_Clubes_HistorialCambios
                       WHERE IdClub = @Id AND {Txt("Campo", 60)} = N'Pago web' AND {Txt("DatoNuevo", 60)} = @Pedido)
            BEGIN
                SELECT 0;
                RETURN;
            END;
            {Anotar}
            VALUES (@Id, 'Pago web', @Anio, @Pedido, @Fecha, @Quien);
            IF @AlDia = 1
            BEGIN
                SELECT 2;
                RETURN;
            END;
            UPDATE SFEP_Clubes_Licencia SET Estado = 'PA', QuienMod = @Quien, FechaMod = @Fecha WHERE IdClub = @Id AND {Txt("Año", 10)} = @Anio;
            SELECT 1;
            """;
        var marca = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, Anotacion(p, pedido, p.Anio), tx, cancellationToken: ct)).ConfigureAwait(false);
        await tx.CommitAsync(ct).ConfigureAwait(false);
        return (MarcaPagoClub)marca;
    }

    public async Task AnotarRechazoClubAsync(PedidoClubFila p, int pedido, string codigo, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            IF NOT EXISTS (SELECT 1 FROM SFEP_Clubes_HistorialCambios
                           WHERE IdClub = @Id AND {Txt("Campo", 60)} = N'Rechazo web' AND {Txt("DatoNuevo", 60)} = @Pedido)
                {Anotar}
                VALUES (@Id, 'Rechazo web', @Anio, @Pedido, @Fecha, @Quien);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, Anotacion(p, pedido, codigo), cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <summary>Parámetros de una anotación del historial; <paramref name="anterior"/> va a <c>DatoAnterior</c> (el año, o el código del rechazo).</summary>
    private object Anotacion(PedidoClubFila p, int pedido, string anterior) => new
    {
        Id = Ansi(p.IdClub, 20),
        Anio = Ansi(anterior, 10),
        Pedido = Ansi(pedido.ToString(CultureInfo.InvariantCulture), 12),
        Quien = QuienWeb,
        Fecha = Ahora,
    };

    private sealed class FilaClubAfiliado
    {
        public string? IdClub { get; set; }
        public string? Nombre { get; set; }
        public string? Localidad { get; set; }
        public int AlDia { get; set; }
    }

    private sealed class FilaAltaClub
    {
        public int Resultado { get; set; }
        public string? IdClub { get; set; }
        public int Pedido { get; set; }
    }

    private sealed class FilaPedidoClub
    {
        public string? IdClub { get; set; }
        public string? Anio { get; set; }
        public string? Club { get; set; }
        public decimal? Importe { get; set; }
        public int EsAlta { get; set; }
        public string? Contacto { get; set; }
        public int Pagado { get; set; }
    }
}
