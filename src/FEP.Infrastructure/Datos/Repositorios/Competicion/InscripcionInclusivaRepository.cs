using System.Data;
using System.Globalization;
using Dapper;
using FEP.Application.Competicion;
using FEP.Contracts.Competicion;
using static FEP.Infrastructure.Datos.SqlTolerante;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Inscripción en los torneos del circuito inclusivo. Origen: Camp_Parejas_Inclusivo_intro.asp. Todo con parámetros; la ficha,
/// la licencia y la inscripción se guardan en la misma transacción. Compatibilidad 100: sin TRY_CONVERT.
/// </summary>
internal sealed class InscripcionInclusivaRepository(IDbConnectionFactory conexiones) : IInscripcionInclusivaRepository
{
    /// <summary>Usuario «web» de ModUsuario, como el ASP.</summary>
    private const int QuienWeb = 48;

    private static string DniLimpio => $"REPLACE(REPLACE(REPLACE({Txt("f.DNI", 30)}, '-', ''), '.', ''), ' ', '')";

    /// <summary>La ficha tiene ese DNI, sin mirar guiones, puntos, espacios ni los ceros de delante (Texto.MismoDni).</summary>
    private static string EseDni => $"{SinCeros(DniLimpio)} = {SinCeros("@Dni")}";

    private static string SinCeros(string dni) => $"SUBSTRING({dni}, PATINDEX('%[^0]%', {dni} + '.'), 30)";

    private static string Txt(string columna, int largo) => $"LTRIM(RTRIM(CAST({columna} AS nvarchar({largo.ToString(CultureInfo.InvariantCulture)}))))";

    private static DbString Ansi(string? valor, int largo) => new() { Value = valor ?? "", IsAnsi = true, Length = largo };

    public async Task<IReadOnlyList<ComunidadInclusivoDto>> ComunidadesAsync(CancellationToken ct)
    {
        var sql = $"SELECT c.IdComunidad AS Id, {Txt("c.Comunidad", 100)} AS Nombre FROM SFEP_Comunidades AS c WHERE c.IdComunidad BETWEEN 1 AND 19 ORDER BY Nombre;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaComunidad>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Where(c => !string.IsNullOrEmpty(c.Nombre)).Select(c => new ComunidadInclusivoDto(c.Id, c.Nombre!))];
    }

    public async Task<IReadOnlyList<FichaInclusivaFila>> FichasAsync(
        string dni, string nombre, string apellido1, string? apellido2, DateOnly fechaNacimiento, CancellationToken ct)
    {
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT f.IdFicha, {Txt("f.DNI", 30)} AS Dni, {Txt("f.Nombre", 100)} AS Nombre, {Txt("f.Apellido1", 100)} AS Apellido1,
                   {Txt("f.Apellido2", 100)} AS Apellido2, {Fecha("f.FechaNac")} AS FechaNac, COALESCE({Entero("f.LicenciaJugador")}, 0) AS Licencia,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Sanciones AS s WHERE s.IdFicha = f.IdFicha AND {InhabilitacionNacionalVigente("s")})
                        THEN 1 ELSE 0 END AS bit) AS Sancionada
            FROM SFEP_Fichas AS f
            WHERE {EseDni}
               OR ({Txt("f.Nombre", 100)} COLLATE Modern_Spanish_CI_AI = @Nombre
                   AND {Txt("f.Apellido1", 100)} COLLATE Modern_Spanish_CI_AI = @Apellido1
                   AND COALESCE({Txt("f.Apellido2", 100)}, N'') COLLATE Modern_Spanish_CI_AI = @Apellido2
                   AND {Fecha("f.FechaNac")} = @Nacimiento)
            ORDER BY f.IdFicha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaFicha>(new CommandDefinition(sql, new
        {
            Dni = dni,
            Nombre = nombre,
            Apellido1 = apellido1,
            Apellido2 = apellido2 ?? "",
            Nacimiento = fechaNacimiento.ToDateTime(TimeOnly.MinValue),
        }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new FichaInclusivaFila(f.IdFicha, f.Dni, f.Nombre, f.Apellido1, f.Apellido2, f.FechaNac, f.Licencia, f.Sancionada))];
    }

    public async Task<bool> EntreLosPrimerosAsync(int licencia, CancellationToken ct)
    {
        // Los mismos rankings (masculino y femenino de la FEP) y el mismo puesto que el ASP.
        const string sql = """
            SELECT COUNT(*) FROM SFEP_RankingFinal AS r
            WHERE r.NumLicencia = @Licencia AND r.IdFederacion = 0 AND r.TipoRanking IN (10000, 10001) AND r.Posicion < 2500;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false) > 0;
    }

    public async Task<InscripcionInclusivaGuardada> GuardarAsync(NuevaInscripcionInclusiva n, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(n);

        // El contador de la FEP va primero: su bloqueo pone en fila las inscripciones, y la segunda ya ve la primera. El de la
        // última ficha hace lo mismo con las altas de licencia (AltaLicenciasRepository).
        var alta = n.Alta is null ? "" : $"""
            DECLARE @Ultima int, @Club varchar(20), @Provincia int, @Federacion int;
            SELECT @Ultima = COALESCE(MAX(IdFicha), 0) FROM SFEP_Fichas WITH (UPDLOCK, HOLDLOCK);
            IF (@Ficha IS NULL AND EXISTS (SELECT 1 FROM SFEP_Fichas AS f WHERE {EseDni}))
               OR (@Ficha IS NOT NULL AND EXISTS (SELECT 1 FROM SFEP_Fichas AS f WHERE f.IdFicha = @Ficha AND COALESCE({Entero("f.LicenciaJugador")}, 0) > 0))
            BEGIN
                SELECT 0 AS Id, '' AS Codigo;
                RETURN;
            END;
            SELECT TOP (1) @Club = c.IdClub, @Provincia = {Entero("c.Provincia")} FROM SFEP_Clubes AS c
            WHERE {Entero("c.Comunidad")} = @Comunidad AND c.Independiente = 'S' ORDER BY c.IdClub;
            SELECT TOP (1) @Federacion = fe.IdFederacion FROM SFEP_Federaciones AS fe
            WHERE {Entero("fe.Comunidad")} = @Comunidad AND fe.IdFederacion > 0 AND fe.IdFederacion < 50 ORDER BY fe.IdFederacion;
            SELECT @Lic = COALESCE(MAX(IdLicencia), 0) + 1 FROM SFEP_Licencia WITH (UPDLOCK, HOLDLOCK) WHERE Tipo = 'J';
            IF @Ficha IS NULL
            BEGIN
                SET @Ficha = @Ultima + 1;
                INSERT INTO SFEP_Fichas (IdFicha, Nombre, Apellido1, Apellido2, DNI, Genero, FechaNac, Menor, Nacionalidad, Espanol,
                    Comunitario, Residente, AfiliadoFIP, DobleNacionalidad, SegundaNacionalidad, Domicilio, Comunidad, Localidad, CP,
                    Provincia, LicenciaJugador, Telefono, Movil, Email, FP, IBAN, Banco, Oficina, DC, Cuenta, ModUsuario, ModFecha,
                    Apellidos, NombreCompleto, ResidenciaPermanente)
                VALUES (@Ficha, @Nombre, @Apellido1, @Apellido2, @Dni, @GeneroFicha, @Nacimiento, @Menor, 71, 'S',
                    'N', 'N', 'N', 'N', 0, '', @Comunidad, '', '',
                    COALESCE(@Provincia, 0), @Lic, @Movil, @Movil, @Email, '', '', '', '', '', '', @Quien, @Ahora,
                    @Apellidos, @NombreCompleto, 'N');
            END
            ELSE
                UPDATE SFEP_Fichas SET LicenciaJugador = @Lic, ModUsuario = @Quien, ModFecha = @Ahora WHERE IdFicha = @Ficha;
            INSERT INTO SFEP_Licencia (IdFicha, Año, IdLicencia, Tipo, Precio, Categoria, ClubLicencia, FechaRenovacion, FP, Estado,
                FechaCambioEstado, Tramitado, FechaTramitado, Federacion, Modfecha, ModUsuario, Inhabilitada, OrderPasarela)
            VALUES (@Ficha, @Anio, @Lic, 'J', 0, 'SILLA RUEDAS', COALESCE(@Club, ''), @Ahora, '', 'PE',
                @Ahora, 'N', @Ahora, COALESCE(@Federacion, 0), @Ahora, @Quien, 'N', 0);
            """;
        var (suyo, otro) = n.Silla ? (1, 2) : (2, 1);
        var sql = $"""
            SET NOCOUNT ON;
            SET DATEFORMAT dmy;
            DECLARE @Pedido int, @Lic int, @Ficha int;
            SELECT @Lic = @Licencia, @Ficha = @IdFicha;
            UPDATE SFEP_Federaciones SET @Pedido = ContadorPasarela = COALESCE({Entero("ContadorPasarela")}, 0) + 1 WHERE IdFederacion = 0;
            IF @Lic > 0 AND EXISTS (SELECT 1 FROM SFEP_Inscripciones AS i WHERE i.IdPrueba = @IdPrueba AND i.Borrado = 'N' AND (i.Jug1_Licencia = @Lic OR i.Jug2_Licencia = @Lic))
            BEGIN
                SELECT 0 AS Id, '' AS Codigo;
                RETURN;
            END;
            {alta}
            INSERT INTO SFEP_Inscripciones (IdPrueba, Jug{suyo}_Licencia, Jug{suyo}_Nombre, Jug{suyo}_Apellido1, Jug{suyo}_Apellido2,
                Jug{suyo}_FechaNac, Jug{suyo}_Telf, Jug{suyo}_Email, Jug{suyo}_DNI, Jug{otro}_Licencia, EstadoInscripcion, FechaInscripcion, Genero,
                Aleatorio, Borrado, PtJug1, PtJug2, PtPareja, Categoria, Observaciones, Jug1_Talla, Jug2_Talla, Coach, IdTPV, reubicar,
                AceptaFotosJug1, AceptaFotosJug2, AceptaLOPDJug1, AceptaLOPDJug2, AceptaCOVIDJug1, AceptaCOVIDJug2)
            VALUES (@IdPrueba, @Lic, @Nombre, @Apellido1, @Apellido2,
                @Nacimiento, @Movil, @Email, @Dni, 0, 'A', @Ahora, 'X',
                '', 'N', {(n.Silla ? "@Puntos, 0" : "0, @Puntos")}, @Puntos, @Categoria, '', '', '', 0, @Pedido, '',
                '-', '-', '-', '-', '-', '-');
            DECLARE @Id int;
            SET @Id = CONVERT(int, SCOPE_IDENTITY());
            DECLARE @Codigo varchar(40);
            SET @Codigo = CAST(@IdPrueba AS varchar(12)) + '-' + CAST(@Id AS varchar(12)) + '-' + CAST(@Sufijo AS varchar(6));
            UPDATE SFEP_Inscripciones SET Aleatorio = @Codigo WHERE IdInsc = @Id;
            SELECT @Id AS Id, @Codigo AS Codigo;
            """;
        var parametros = new
        {
            IdPrueba = n.IdTorneo,
            n.Licencia,
            n.Alta?.IdFicha,
            Comunidad = n.Alta?.Comunidad ?? 0,
            Anio = Ansi(n.Alta?.Anio.ToString(CultureInfo.InvariantCulture), 10),
            GeneroFicha = Ansi(n.Alta?.Genero, 1),
            Menor = Ansi(n.Alta?.Menor == true ? "S" : "N", 1),
            Dni = Ansi(n.Dni, 30),
            Nombre = Ansi(n.Nombre, 100),
            Apellido1 = Ansi(n.Apellido1, 100),
            Apellido2 = Ansi(n.Apellido2, 100),
            Apellidos = Ansi($"{n.Apellido1} {n.Apellido2}".Trim(), 200),
            NombreCompleto = Ansi($"{n.Nombre} {n.Apellido1} {n.Apellido2}".Trim(), 300),
            Nacimiento = Ansi(n.FechaNacimiento.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), 10),
            Movil = Ansi(n.Movil, 30),
            Email = Ansi(n.Email, 150),
            Puntos = (int)Math.Round(n.Puntos, MidpointRounding.AwayFromZero),
            Categoria = Ansi(n.Categoria, 50),
            n.Sufijo,
            Ahora = Ansi(n.Ahora.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture), 30),
            Quien = QuienWeb,
        };

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await using var transaccion = await conexion.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct).ConfigureAwait(false);
        var g = await conexion.QuerySingleAsync<FilaGuardada>(new CommandDefinition(sql, parametros, transaccion, cancellationToken: ct)).ConfigureAwait(false);
        if (g.Id > 0)
        {
            await transaccion.CommitAsync(ct).ConfigureAwait(false);
        }
        return new(g.Id, g.Codigo ?? "");
    }

    private sealed class FilaComunidad
    {
        public int Id { get; set; }
        public string? Nombre { get; set; }
    }

    private sealed class FilaFicha
    {
        public int IdFicha { get; set; }
        public string? Dni { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public DateTime? FechaNac { get; set; }
        public int Licencia { get; set; }
        public bool Sancionada { get; set; }
    }

    private sealed class FilaGuardada
    {
        public int Id { get; set; }
        public string? Codigo { get; set; }
    }
}
