using System.Data;
using System.Globalization;
using System.Security.Cryptography;
using Dapper;
using FEP.Application.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Inscripciones de empresas en torneos de empresas, como Empr_Equipos_Intro.asp y Empr_Parejas_Intro.asp:
/// <c>SFEP_TorneosEquipos_Acesso</c> (club «0099999», CIF en <c>DNI</c>, precio sin IVA, <c>FP</c>, pedido de la pasarela),
/// <c>SFEP_Inscripciones_Equipos</c> (aceptado), <c>SFEP_Inscripciones_Equipos_Jugadores</c> y, en femenina, una fila de
/// <c>SFEP_Inscripciones</c> por pareja (<c>CatLiga</c> = el equipo). Quien no tiene ficha o licencia de jugador queda con
/// ellas (licencia del año del torneo, pendiente, del club independiente de la provincia del torneo). Todo con parámetros,
/// en una transacción y con los números nuevos (ficha, licencia, pedido) tomados con bloqueo, sin carreras.
/// </summary>
internal sealed class InscripcionesEmpresaRepository(IDbConnectionFactory conexiones) : IInscripcionesEmpresaRepository
{
    /// <summary>Usuario «web» de QuienMod/ModUsuario, como el ASP.</summary>
    private const int QuienWeb = 48;

    private const string ClubEmpresa = "0099999";

    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo}))))";

    private static DbString Ansi(string? valor, int largo) => new() { Value = valor ?? "", IsAnsi = true, Length = largo };

    private static readonly string SelectFicha = $"""
        SELECT f.IdFicha, {Entero("f.LicenciaJugador")} AS LicenciaJugador, {Txt("f.LicenciaTecnico", 30)} AS LicenciaTecnico,
               {Txt("f.Nombre", 100)} AS Nombre, {Txt("f.Apellido1", 100)} AS Apellido1, {Txt("f.Apellido2", 100)} AS Apellido2,
               {Txt("f.DNI", 30)} AS Dni, {Fecha("f.FechaNac")} AS FechaNac, {Txt("f.Movil", 30)} AS Movil, {Txt("f.Email", 150)} AS Email
        FROM SFEP_Fichas AS f
        """;

    public async Task<TorneoEmpresaFila?> TorneoAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT t.IdPrueba AS IdTorneo, {Txt("t.Torneo", 400)} AS Torneo, {Txt("t.Visible", 10)} AS Visible,
                   {Txt("t.Empresas", 10)} AS Empresas, {Txt("t.TipoTorneo", 50)} AS TipoTorneo, {Txt("t.ModalidadTorneo", 50)} AS ModalidadTorneo,
                   {Fecha("t.FechaInscripcion")} AS FechaInscripcion, {Entero("t.IdFederacion")} AS IdFederacion, {Txt("t.Año", 10)} AS Anio
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QueryFirstOrDefaultAsync<TorneoEmpresaFila>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<DesgloseEmpresaFila>> DesgloseAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT {Txt("d.Genero", 10)} AS Genero, {Entero("d.NumJugMin")} AS NumJugMin, {Entero("d.NumJugMax")} AS NumJugMax
            FROM SFEP_Torneos_Desglose AS d
            WHERE d.IdPrueba = @Id AND COALESCE({Txt("d.Borrado", 10)}, 'N') <> 'S';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<DesgloseEmpresaFila>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<FichaEmpresaFila>> FichasPorLicenciaAsync(IReadOnlyCollection<int> licencias, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<FichaEmpresaFila>(new CommandDefinition(
            $"SET DATEFORMAT dmy; {SelectFicha} WHERE {Entero("f.LicenciaJugador")} IN @Ids;", new { Ids = licencias.ToArray() }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<IReadOnlyList<FichaEmpresaFila>> FichasPorDniAsync(IReadOnlyCollection<string> dnis, CancellationToken ct)
    {
        // Como el ASP, el DNI sin espacios, guiones ni puntos.
        var dni = "UPPER(REPLACE(REPLACE(REPLACE(" + Txt("f.DNI", 30) + ", ' ', ''), '-', ''), '.', ''))";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<FichaEmpresaFila>(new CommandDefinition(
            $"SET DATEFORMAT dmy; {SelectFicha} WHERE {dni} IN @Dnis;", new { Dnis = dnis.ToArray() }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<bool> CodigoUsadoAsync(int idTorneo, string codigo, CancellationToken ct)
    {
        var sql = $"""
            SELECT COUNT(*) FROM SFEP_TorneosEquipos_Acesso AS a
            WHERE a.IdPrueba = @Id AND {Txt("a.CodigoAcceso", 100)} = @Codigo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Id = idTorneo, Codigo = codigo }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<EmpresaGuardada> GuardarAsync(NuevaInscripcionEmpresa e, Func<int, Task<string>>? guardarJustificante, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(e);
        var inv = CultureInfo.InvariantCulture;
        // Fechas como el ASP (texto dd/mm/aaaa hh:mm:ss); con DATEFORMAT dmy valen también si la columna es de fecha.
        var fecha = Ansi(e.Ahora.ToString("dd/MM/yyyy HH:mm:ss", inv), 30);
        var masc = e.Genero == "M" ? 1 : 0;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var tx = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);

        // 1. Acceso de la empresa, con el pedido de la pasarela si paga con tarjeta.
        var sqlAcceso = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Pedido int = NULL;
            IF @Fp = 'P'
                UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = {Entero("ContadorPasarela")} + 1 WHERE IdFederacion = 0;
            INSERT INTO SFEP_TorneosEquipos_Acesso (IdClub, NombreClub, IdPrueba, DNI, Responsable, Email, Telefono, CodigoAcceso,
                FechaMod, QuienMod, Borrado, idFederacion, EquiposMasc, EquiposFem, EquiposMix, Precio, FP, Resguardo1, Resguardo2, OrderPasarela)
            VALUES (@Club, @Empresa, @Torneo, @Cif, @Responsable, @Email, @Telefono, @Codigo,
                @Fecha, @Quien, 'N', 0, @Masc, @Fem, 0, @Precio, @Fp, '', '', @Pedido);
            SELECT CONVERT(int, SCOPE_IDENTITY());
            """;
        var idAcceso = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sqlAcceso, new
        {
            Club = ClubEmpresa,
            e.Empresa,
            Torneo = e.IdTorneo,
            e.Cif,
            e.Responsable,
            e.Email,
            e.Telefono,
            e.Codigo,
            Fecha = fecha,
            Quien = QuienWeb,
            Masc = masc,
            Fem = 1 - masc,
            Precio = (int)Math.Round(e.Precio, MidpointRounding.AwayFromZero),
            Fp = Ansi(e.FormaPago, 1),
        }, tx, cancellationToken: ct)).ConfigureAwait(false);

        // 2. El equipo (aceptado, como el ASP).
        var sqlEquipo = """
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            INSERT INTO SFEP_Inscripciones_Equipos (IdPrueba, Equipo, FechaInsc, Quien, Capitan, Telefono, Email, Genero, Aleatorio,
                Puntos, NumEquipo, Borrado, FechaMod, QuienMod, NombreEquipo, Aceptado, Idacceso)
            VALUES (@Torneo, @Club, @Fecha, @Cif, @Responsable, @Telefono, @Email, @Genero, @Codigo,
                0, 0, 'N', @Fecha, @Quien, @Empresa, 'S', @IdAcceso);
            SELECT TOP (1) IdEquipo FROM SFEP_Inscripciones_Equipos WHERE Idacceso = @IdAcceso ORDER BY IdEquipo DESC;
            """;
        var idEquipo = await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sqlEquipo, new
        {
            Torneo = e.IdTorneo,
            Club = ClubEmpresa,
            Fecha = fecha,
            e.Cif,
            e.Responsable,
            e.Telefono,
            e.Email,
            Genero = Ansi(e.Genero, 1),
            e.Codigo,
            Quien = QuienWeb,
            e.Empresa,
            IdAcceso = idAcceso,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);

        // 3. Club independiente y federación de la provincia del torneo, para las licencias nuevas (como el ASP).
        var sqlProvincia = $"""
            SELECT TOP (1) {Txt("c.IdClub", 20)} AS IdClub, {Entero("fe.IdFederacion")} AS IdFederacion, {Entero("p.IdComunidad")} AS IdComunidad,
                   {Entero("t.Provincia")} AS Provincia
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = t.Provincia
            LEFT JOIN SFEP_Federaciones AS fe ON fe.Comunidad = p.IdComunidad
            LEFT JOIN SFEP_Clubes AS c ON c.Provincia = p.IdProvincia AND c.Independiente = 'S'
            WHERE t.IdPrueba = @Torneo;
            """;
        var prov = await conexion.QueryFirstOrDefaultAsync<FilaProvincia>(new CommandDefinition(sqlProvincia, new { Torneo = e.IdTorneo }, tx, cancellationToken: ct)).ConfigureAwait(false)
            ?? new FilaProvincia();

        // 4. Jugadores.
        var licencias = new List<int>();
        foreach (var j in e.Jugadores)
        {
            var licencia = j.Licencia ?? await NuevaLicenciaAsync(conexion, tx, e, j, prov, fecha, ct).ConfigureAwait(false);
            licencias.Add(licencia);
            const string sqlJugador = """
                SET DATEFORMAT dmy;
                INSERT INTO SFEP_Inscripciones_Equipos_Jugadores (IdEquipo, NumLicencia, Nombre, Apellido1, Apellido2, Nacionalidad, DNI,
                    FechaNac, Telefono, Email, Puntos, Borrado, Genero, QuienMod, FechaMod, Categoria, Publi, Talla, Empresa)
                VALUES (@IdEquipo, @Licencia, @Nombre, @Apellido1, @Apellido2, 'ES', @Dni,
                    @FechaNac, @Telefono, @Email, 0, 'N', @Genero, @Quien, @Fecha, 'ABS', @Publi, @Talla, @Empresa);
                """;
            await conexion.ExecuteAsync(new CommandDefinition(sqlJugador, new
            {
                IdEquipo = idEquipo,
                Licencia = licencia,
                j.Nombre,
                j.Apellido1,
                j.Apellido2,
                j.Dni,
                FechaNac = FechaTexto(j.FechaNac),
                j.Telefono,
                j.Email,
                Genero = Ansi(e.Genero, 1),
                Quien = QuienWeb,
                Fecha = fecha,
                Publi = Ansi(j.Publicidad ? "S" : "N", 1),
                Talla = Ansi(j.Talla, 5),
                Empresa = Ansi(j.Vinculado ? "S" : "N", 1),
            }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        // 5. Femenina: una inscripción por pareja, unida al equipo por CatLiga.
        if (e.Genero == "F")
        {
            const string sqlPareja = """
                SET DATEFORMAT dmy;
                INSERT INTO SFEP_Inscripciones (IdPrueba, Jug1_Licencia, Jug1_Nombre, Jug1_Apellido1, Jug1_Apellido2, Jug1_FechaNac, Jug1_Telf,
                    Jug1_Email, Jug1_DNI, Jug1_Talla, Jug2_Licencia, Jug2_Nombre, Jug2_Apellido1, Jug2_Apellido2, Jug2_Telf, Jug2_Email,
                    Jug2_FechaNac, Jug2_DNI, Jug2_Talla, FechaInscripcion, EstadoInscripcion, Genero, Categoria, Aleatorio, Borrado,
                    ModFecha, ModQuien, PtJug1, PtJug2, PtPareja, catliga)
                VALUES (@Torneo, @L1, @N1, @A11, @A21, @F1, @T1, @E1, @D1, @Ta1, @L2, @N2, @A12, @A22, @T2, @E2, @F2, @D2, @Ta2,
                    @Fecha, 'A', 'F', 'ABSOLUTO', @Aleatorio, 'N', @Fecha, @Quien, 0, 0, 0, @IdEquipo);
                """;
            var indices = e.Jugadores.Select((j, i) => (j.Pareja, i)).GroupBy(x => x.Pareja).Select(g => g.Select(x => x.i).ToList());
            foreach (var par in indices)
            {
                var (a, b) = (e.Jugadores[par[0]], e.Jugadores[par[1]]);
                await conexion.ExecuteAsync(new CommandDefinition(sqlPareja, new
                {
                    Torneo = e.IdTorneo,
                    L1 = licencias[par[0]], N1 = a.Nombre, A11 = a.Apellido1, A21 = a.Apellido2, F1 = FechaTexto(a.FechaNac), T1 = a.Telefono,
                    E1 = a.Email, D1 = a.Dni, Ta1 = Ansi(a.Talla, 5),
                    L2 = licencias[par[1]], N2 = b.Nombre, A12 = b.Apellido1, A22 = b.Apellido2, T2 = b.Telefono, E2 = b.Email,
                    F2 = FechaTexto(b.FechaNac), D2 = b.Dni, Ta2 = Ansi(b.Talla, 5),
                    Fecha = fecha,
                    Aleatorio = RandomNumberGenerator.GetInt32(10_000, 100_000),
                    Quien = QuienWeb,
                    IdEquipo = idEquipo,
                }, tx, cancellationToken: ct)).ConfigureAwait(false);
            }
        }

        // 6. Justificante de la transferencia.
        if (guardarJustificante is not null)
        {
            var archivo = await guardarJustificante(idAcceso).ConfigureAwait(false);
            await conexion.ExecuteAsync(new CommandDefinition(
                "UPDATE SFEP_TorneosEquipos_Acesso SET Resguardo1 = @Archivo WHERE IdAcceso = @Id;",
                new { Archivo = archivo, Id = idAcceso }, tx, cancellationToken: ct)).ConfigureAwait(false);
        }

        await tx.CommitAsync(ct).ConfigureAwait(false);
        return new EmpresaGuardada(idAcceso, idEquipo);
    }

    /// <summary>
    /// Licencia de jugador pendiente del año del torneo para quien no la tiene (y su ficha, si tampoco la tiene), como el
    /// ASP: número = el mayor + 1, aquí con bloqueo en la transacción.
    /// </summary>
    private static async Task<int> NuevaLicenciaAsync(
        IDbConnection conexion, IDbTransaction tx, NuevaInscripcionEmpresa e, JugadorEmpresaNuevo j, FilaProvincia prov, DbString fecha, CancellationToken ct)
    {
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Licencia int = (SELECT COALESCE(MAX(IdLicencia), 0) + 1 FROM SFEP_Licencia WITH (UPDLOCK, HOLDLOCK));
            DECLARE @Ficha int = @IdFicha;
            IF @Ficha IS NULL
            BEGIN
                SET @Ficha = (SELECT COALESCE(MAX(IdFicha), 0) + 1 FROM SFEP_Fichas WITH (UPDLOCK, HOLDLOCK));
                INSERT INTO SFEP_Fichas (IdFicha, Nombre, Apellido1, Apellido2, Genero, DNI, FechaNac, Menor, Nacionalidad, Espanol,
                    Comunitario, Residente, AfiliadoFIP, ResidenciaPermanente, DobleNacionalidad, SegundaNacionalidad, Comunidad,
                    Domicilio, Localidad, CP, Provincia, Email, Movil, FP, ModUsuario, ModFecha, Apellidos, NombreCompleto, Envio,
                    Fallecido, EnvioEmail, Discapacitado, Foto, LicenciaJugador)
                VALUES (@Ficha, @Nombre, @Apellido1, @Apellido2, @Genero, @Dni, @FechaNac, 'N', 71, 'S',
                    'N', 'N', 'N', 'N', 'N', 0, @Comunidad,
                    @Domicilio, @Localidad, @Cp, @Provincia, @Email, @Telefono, 'T', @Quien, @Fecha, @Apellidos, @NombreCompleto, 'S',
                    'N', 'S', 'N', 'N', @Licencia);
            END
            ELSE
                UPDATE SFEP_Fichas SET LicenciaJugador = @Licencia WHERE IdFicha = @Ficha;
            INSERT INTO SFEP_Licencia (IdFicha, Año, IdLicencia, Tipo, Precio, ClubLicencia, ClubNacional, FP, Estado, Tramitado,
                Federacion, ModUsuario, Modfecha, Inhabilitada)
            VALUES (@Ficha, @Anio, @Licencia, 'J', 0, @Club, '--', 'T', 'PE', 'N', @Federacion, @Quien, @Fecha, 'N');
            SELECT @Licencia;
            """;
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new
        {
            j.IdFicha,
            j.Nombre,
            j.Apellido1,
            j.Apellido2,
            Genero = Ansi(e.Genero, 1),
            j.Dni,
            FechaNac = FechaTexto(j.FechaNac),
            Comunidad = prov.IdComunidad ?? 0,
            j.Domicilio,
            j.Localidad,
            j.Cp,
            Provincia = prov.Provincia ?? 0,
            j.Email,
            j.Telefono,
            Quien = QuienWeb,
            Fecha = fecha,
            Apellidos = $"{j.Apellido1} {j.Apellido2}".Trim(),
            NombreCompleto = $"{j.Nombre} {j.Apellido1} {j.Apellido2}".Trim(),
            Anio = Ansi(e.Anio, 10),
            Club = Ansi(prov.IdClub ?? "-", 20),
            Federacion = prov.IdFederacion ?? 0,
        }, tx, cancellationToken: ct)).ConfigureAwait(false);
    }

    /// <summary>Fecha de nacimiento como el ASP (d/m/aaaa); vale también si la columna es de fecha (DATEFORMAT dmy).</summary>
    private static DbString? FechaTexto(DateTime? f) =>
        f is { } v ? Ansi(v.ToString("d/M/yyyy", CultureInfo.InvariantCulture), 10) : null;

    private sealed class FilaProvincia
    {
        public string? IdClub { get; set; }
        public int? IdFederacion { get; set; }
        public int? IdComunidad { get; set; }
        public int? Provincia { get; set; }
    }
}
