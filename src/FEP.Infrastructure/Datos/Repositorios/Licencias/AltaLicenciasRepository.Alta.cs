using System.Data;
using System.Data.Common;
using System.Globalization;
using Dapper;
using FEP.Application.Licencias;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Licencias;

/// <summary>Alta de la licencia de jugador (Licencias_Nueva2.asp y Nueva_Licencia.asp de la API antigua).</summary>
internal sealed partial class AltaLicenciasRepository
{
    private static string DniLimpio => $"REPLACE(REPLACE(REPLACE({Txt("f.DNI", 30)}, '-', ''), '.', ''), ' ', '')";

    /// <summary>Misma persona: el DNI sin espacios, guiones ni puntos, o el nombre (sin mayúsculas ni tildes) y la fecha de nacimiento.</summary>
    private static string MismaPersona => $"""
        ((@Dni <> N'' AND {DniLimpio} = @Dni)
            OR ({Txt("f.Nombre", 100)} COLLATE Modern_Spanish_CI_AI = @Nombre
                AND {Txt("f.Apellido1", 100)} COLLATE Modern_Spanish_CI_AI = @Apellido1
                AND COALESCE({Txt("f.Apellido2", 100)}, N'') COLLATE Modern_Spanish_CI_AI = @Apellido2
                AND {Fecha("f.FechaNac")} = @Nacimiento))
        """;

    public async Task<IReadOnlyList<TarifaLicenciaFila>> TarifasJugadorAsync(int federacion, string anio, CancellationToken ct)
    {
        var sql = $"""
            SELECT CAST(t.Texto AS nvarchar(200)) AS Texto, CAST(t.Tipo AS nvarchar(10)) AS Tipo, {Entero("t.AnoInicial")} AS AnoInicial,
                   {Entero("t.AnoFinal")} AS AnoFinal, CAST(t.Precio AS decimal(18, 4)) AS Precio
            FROM SFEP_TarifasLicencia AS t
            WHERE t.IdFederacion = @Federacion AND t.Tipo = 'J'
              AND {Entero("t.Ano")} = (SELECT MAX({Entero("u.Ano")}) FROM SFEP_TarifasLicencia AS u
                                       WHERE u.IdFederacion = @Federacion AND u.Tipo = 'J' AND {Entero("u.Ano")} <= @Anio)
            ORDER BY t.AnoInicial, t.IdTarifa;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTarifaCompleta>(new CommandDefinition(
            sql, new { Federacion = federacion, Anio = int.TryParse(anio, out var a) ? a : 0 }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(t => new TarifaLicenciaFila(t.Texto, t.Tipo, t.AnoInicial, t.AnoFinal, t.Precio))];
    }

    public async Task<IReadOnlyList<ClubAltaFila>> ClubesAsync(int comunidad, CancellationToken ct)
    {
        // Los de las provincias de la comunidad que no están de baja y están renovados. «Independiente» sale siempre: no es un
        // club de verdad y no se renueva.
        var sql = $"""
            SELECT {Txt("c.IdClub", 20)} AS IdClub, {Txt("c.Club", 200)} AS Nombre, {Txt("c.Localidad", 150)} AS Localidad,
                   CASE WHEN c.Independiente = 'S' OR {Txt("c.Club", 200)} LIKE N'INDEPENDIENTE%' THEN 1 ELSE 0 END AS Suelto
            FROM SFEP_Clubes AS c
            INNER JOIN SFEP_Provincias AS p ON p.IdProvincia = c.Provincia
            WHERE p.IdComunidad = @Comunidad AND c.Baja = 'N'
              AND (c.Renovado = 'S' OR c.Independiente = 'S' OR {Txt("c.Club", 200)} LIKE N'INDEPENDIENTE%')
              AND {Txt("c.Club", 200)} <> N'' AND {Txt("c.Club", 200)} NOT LIKE N'%NO ELEGIR%'
            ORDER BY Suelto, Nombre;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClub>(new CommandDefinition(sql, new { Comunidad = comunidad }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(c => new ClubAltaFila(c.IdClub ?? "", c.Nombre, c.Localidad, c.Suelto == 1))];
    }

    public async Task<IReadOnlyList<FichaAltaFila>> FichasAltaAsync(
        string dni, string nombre, string apellido1, string apellido2, DateOnly fechaNacimiento, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT f.IdFicha, {Txt("f.DNI", 30)} AS Dni, {Txt("f.Nombre", 100)} AS Nombre, {Txt("f.Apellido1", 100)} AS Apellido1,
                   {Txt("f.Apellido2", 100)} AS Apellido2, {Fecha("f.FechaNac")} AS FechaNac
            FROM SFEP_Fichas AS f
            WHERE {MismaPersona}
            ORDER BY f.IdFicha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaFichaAlta>(new CommandDefinition(sql, new
        {
            Dni = dni,
            Nombre = nombre,
            Apellido1 = apellido1,
            Apellido2 = apellido2,
            Nacimiento = fechaNacimiento.ToDateTime(TimeOnly.MinValue),
        }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new FichaAltaFila(f.IdFicha, f.Dni, f.Nombre, f.Apellido1, f.Apellido2, f.FechaNac))];
    }

    public async Task<IReadOnlyList<LicenciaFichaFila>> LicenciasFichaAsync(int idFicha, CancellationToken ct)
    {
        var sql = $"""
            SELECT l.IdLicencia AS Licencia, {Entero("l.Año")} AS Anio, {Entero("l.Federacion")} AS Federacion,
                   {Txt("l.Estado", 10)} AS Estado, {Txt("l.Tramitado", 60)} AS Tramitado
            FROM SFEP_Licencia AS l
            WHERE l.IdFicha = @Ficha AND l.Tipo = 'J';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaLicenciaFicha>(new CommandDefinition(sql, new { Ficha = idFicha }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(l => new LicenciaFichaFila(l.Licencia, l.Anio, l.Federacion, l.Estado, l.Tramitado))];
    }

    public async Task<(int Licencia, int Pedido)?> GuardarAltaAsync(NuevaLicenciaJugador n, Func<int, Task<string>>? guardarJustificante, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);

        // El bloqueo del último número de ficha pone en fila las altas: la segunda ya ve lo que ha guardado la primera.
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Ultima int, @Ficha int, @Lic int, @Pedido int;
            SELECT @Ultima = COALESCE(MAX(IdFicha), 0) FROM SFEP_Fichas WITH (UPDLOCK, HOLDLOCK);
            SELECT @Ficha = @IdFicha, @Lic = @Licencia, @Pedido = 0;
            IF (@Ficha IS NULL AND EXISTS (SELECT 1 FROM SFEP_Fichas AS f WHERE {MismaPersona}))
               OR (@Ficha IS NOT NULL AND @Lic IS NULL AND EXISTS (SELECT 1 FROM SFEP_Licencia WHERE IdFicha = @Ficha AND Tipo = 'J'))
            BEGIN
                SELECT 0 AS Licencia, 0 AS Pedido, 0 AS Ficha;
                RETURN;
            END;
            IF @Fp = 'P'
                UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            IF @Lic IS NULL
                SELECT @Lic = COALESCE(MAX(IdLicencia), 0) + 1 FROM SFEP_Licencia WITH (UPDLOCK, HOLDLOCK) WHERE Tipo = 'J';
            IF @Ficha IS NULL
            BEGIN
                SET @Ficha = @Ultima + 1;
                INSERT INTO SFEP_Fichas (IdFicha, Nombre, Apellido1, Apellido2, DNI, Genero, FechaNac, Menor, Nacionalidad, Espanol,
                    Comunitario, Residente, AfiliadoFIP, DobleNacionalidad, SegundaNacionalidad, Domicilio, Comunidad, Localidad, CP,
                    Provincia, LicenciaJugador, Telefono, Movil, Email, FP, IBAN, Banco, Oficina, DC, Cuenta, ModUsuario, ModFecha,
                    Apellidos, NombreCompleto,
                    ResidenciaPermanente)
                VALUES (@Ficha, @Nombre, @Apellido1, @Apellido2, @Dni, @Genero, @FechaNac, @Menor, @Nacionalidad, @Espanol,
                    @Comunitario, @Residente, 'N', @Doble, @SegundaNacionalidad, @Domicilio, @Comunidad, @Localidad, @Cp,
                    @Provincia, @Lic, @Telefono, @Telefono, @Email, @Fp, '', '', '', '', '', @Quien, @Fecha,
                    @Apellidos, @NombreCompleto,
                    @Permanente);
            END
            ELSE
                UPDATE SFEP_Fichas SET LicenciaJugador = @Lic,
                    Email = CASE WHEN COALESCE({Txt("Email", 150)}, N'') = N'' THEN @Email ELSE Email END,
                    Movil = CASE WHEN COALESCE({Txt("Movil", 30)}, N'') = N'' THEN @Telefono ELSE Movil END,
                    ModUsuario = @Quien, ModFecha = @Fecha
                WHERE IdFicha = @Ficha;
            IF @Licencia IS NULL
                INSERT INTO SFEP_Licencia (IdFicha, Año, IdLicencia, Tipo, Precio, Categoria, ClubLicencia, ClubNacional, ClubLicenciaOriginal,
                    NumCambiosClub, FechaRenovacion, FP, Estado, FechaCambioEstado, Tramitado, Federacion, Modfecha, ModUsuario,
                    Inhabilitada, OrderPasarela, IBAN, Banco, Oficina, DC, Cuenta, FechaTramitado, FechaFinLicencia1, TorneoLicencia1)
                VALUES (@Ficha, @Anio, @Lic, 'J', @Precio, @Categoria, @Club, @Club, @Club,
                    0, @Fecha, @Fp, 'PE', @Fecha, 'N', @Federacion, @Fecha, @Quien,
                    'N', @Pedido, '', '', '', '', '', @Fecha, '01/01/1900', 0);
            ELSE
                UPDATE SFEP_Licencia SET Precio = @Precio, Categoria = @Categoria, ClubLicencia = @Club, ClubNacional = @Club,
                    ClubLicenciaOriginal = @Club, FechaRenovacion = @Fecha, FP = @Fp, FechaCambioEstado = @Fecha, Modfecha = @Fecha,
                    ModUsuario = @Quien, OrderPasarela = @Pedido
                WHERE IdFicha = @Ficha AND Tipo = 'J' AND {Txt("Año", 10)} = @Anio AND Estado = 'PE';
            IF @Tutor <> N''
                INSERT INTO SFEP_HistorialCambios (IdFicha, Campo, DatoAnterior, DatoNuevo, modFecha, ModQuien)
                VALUES (@Ficha, 'Tutor', '--',
                    CASE WHEN COL_LENGTH('SFEP_HistorialCambios', 'DatoNuevo') IN (-1, 16) THEN @Tutor
                         ELSE LEFT(@Tutor, COL_LENGTH('SFEP_HistorialCambios', 'DatoNuevo')) END, @Fecha, @Quien);
            IF @Fp = 'T' AND @Espanol = 'N'
                UPDATE SFEP_Fichas SET AutorizadoFEP = 'N', ARevisarFEP = 'S', CambiosNac = @Cambios WHERE IdFicha = @Ficha;
            SELECT @Lic AS Licencia, @Pedido AS Pedido, @Ficha AS Ficha;
            """;
        var parametros = new DynamicParameters(new
        {
            n.IdFicha,
            n.Licencia,
            Anio = Ansi(n.Anio, 10),
            n.Precio,
            n.Categoria,
            n.Federacion,
            Club = Ansi(n.IdClub, 20),
            Fp = Ansi(n.FormaPago, 1),
            n.Dni,
            n.Nombre,
            n.Apellido1,
            n.Apellido2,
            Genero = Ansi(n.Genero, 1),
            FechaNac = Ansi(n.FechaNacimiento.ToString("d/M/yyyy", CultureInfo.InvariantCulture), 10),
            Nacimiento = n.FechaNacimiento.ToDateTime(TimeOnly.MinValue),
            Menor = SiNo(n.Menor),
            n.Nacionalidad,
            n.SegundaNacionalidad,
            Doble = SiNo(n.SegundaNacionalidad > 0),
            Espanol = SiNo(n.Espanol),
            Comunitario = SiNo(n.Comunitario),
            Residente = SiNo(n.Residente),
            Permanente = SiNo(n.ResidenciaPermanente),
            n.Domicilio,
            n.Comunidad,
            n.Provincia,
            n.Localidad,
            n.Cp,
            n.Telefono,
            n.Email,
            Apellidos = $"{n.Apellido1} {n.Apellido2}".Trim(),
            NombreCompleto = $"{n.Nombre} {n.Apellido1} {n.Apellido2}".Trim(),
            Tutor = n.Tutor ?? "",
            Cambios = "Alta " + n.Anio,
            Quien = QuienWeb,
            Fecha = Ahora,
        });
        var r = await conexion.QuerySingleAsync<FilaAlta>(new CommandDefinition(sql, parametros, tx, cancellationToken: ct)).ConfigureAwait(false);
        if (r.Licencia == 0)
        {
            return null;
        }

        if (guardarJustificante is not null)
        {
            await AdjuntarAsync(conexion, tx, r.Ficha, n.Anio, await guardarJustificante(r.Licencia).ConfigureAwait(false), ct).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return (r.Licencia, r.Pedido);
    }

    /// <summary>Justificante de la transferencia en los adjuntos de la ficha, como Licencias_RenovarJugador.asp.</summary>
    private async Task AdjuntarAsync(DbConnection conexion, DbTransaction tx, int ficha, string anio, string archivo, CancellationToken ct)
    {
        const string sql = """
            SET DATEFORMAT dmy;
            INSERT INTO SFEP_Fichas_Adjuntos (IdFicha, Descripcion, Archivo, Icono, Borrado, QuienMod, FechaMod)
            VALUES (@Ficha, @Texto, @Archivo, @Icono, 'N', @Quien, @Fecha);
            """;
        await conexion.ExecuteAsync(new CommandDefinition(sql, new
        {
            Ficha = ficha,
            Texto = "Resguardo Transferencia " + anio,
            Archivo = archivo,
            Icono = Path.GetExtension(archivo).TrimStart('.'),
            Quien = QuienWeb,
            Fecha = Ahora,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
    }

    private static DbString SiNo(bool valor) => Ansi(valor ? "S" : "N", 1);

    private sealed class FilaTarifaCompleta
    {
        public string? Texto { get; set; }
        public string? Tipo { get; set; }
        public int? AnoInicial { get; set; }
        public int? AnoFinal { get; set; }
        public decimal? Precio { get; set; }
    }

    private sealed class FilaClub
    {
        public string? IdClub { get; set; }
        public string? Nombre { get; set; }
        public string? Localidad { get; set; }
        public int Suelto { get; set; }
    }

    private sealed class FilaFichaAlta
    {
        public int IdFicha { get; set; }
        public string? Dni { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public DateTime? FechaNac { get; set; }
    }

    private sealed class FilaLicenciaFicha
    {
        public int Licencia { get; set; }
        public int? Anio { get; set; }
        public int? Federacion { get; set; }
        public string? Estado { get; set; }
        public string? Tramitado { get; set; }
    }

    private sealed class FilaAlta
    {
        public int Licencia { get; set; }
        public int Pedido { get; set; }
        public int Ficha { get; set; }
    }
}
