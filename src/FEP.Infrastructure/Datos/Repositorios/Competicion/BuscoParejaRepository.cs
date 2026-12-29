using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// «Busco pareja» de los torneos de menores. Origen: la web de menores (Busco-Pareja, Contactar-BuscoPareja,
/// Acceso-BuscoPareja), cuyo ASP no está en el repositorio de la web antigua, y Camp_Parejas_Menores_intro.asp.
/// <para>
/// Columnas confirmadas en la BD real el 29/12/2026: el alta es <c>IdBP</c> en las dos tablas y la fecha del contacto,
/// <c>FechaContacto</c>. Estado: 'P' en la lista, 'V' inscrito, 'B' baja. Ver docs/bd/busco-pareja.md.
/// </para>
/// La clave personal (<c>SFEP_Fichas.ClaveMod</c>) solo se compara en la BD (distinguiendo mayúsculas): nunca se lee.
/// Todo va con parámetros y sin funciones de SQL Server 2012 o posteriores (la BD está en compatibilidad 100).
/// </summary>
internal sealed class BuscoParejaRepository(IDbConnectionFactory conexiones) : IBuscoParejaRepository
{
    private const string Columnas = """
        CAST(b.IdBP AS int) AS Id, CAST(b.Torneo AS int) AS IdTorneo, CAST(b.Licencia AS int) AS Licencia, b.Jugador,
        b.Genero, b.Categoria, RTRIM(b.Lado) AS Lado, b.Provincia, b.Email, b.Observaciones, b.Fecha, b.Estado
        """;

    private static string Fecha(string columna) =>
        $"(CASE WHEN ISDATE(CAST({columna} AS nvarchar(60))) = 1 THEN CONVERT(datetime, {columna}, 103) END)";

    private static string Entero(string columna) =>
        $"(CASE WHEN LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) <= 9 AND LTRIM(RTRIM(CAST({columna} AS nvarchar(60)))) NOT LIKE '%[^0-9]%' THEN CONVERT(int, LTRIM(RTRIM(CAST({columna} AS nvarchar(60))))) END)";

    public async Task<TorneoBuscoPareja?> TorneoAsync(int idTorneo, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(t.IdPrueba AS int) AS IdTorneo, t.Torneo AS Nombre, t.ModalidadTorneo AS Modalidad, t.Circuito,
                   t.FechaInscripcion AS FinInscripcion
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N' AND t.Visible = 'S';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaTorneo>(new CommandDefinition(sql, new { Id = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : new TorneoBuscoPareja(fila.IdTorneo, fila.Nombre, fila.Modalidad, fila.Circuito, fila.FinInscripcion);
    }

    public async Task<IReadOnlyList<AltaBuscoParejaFila>> DisponiblesAsync(int idTorneo, CancellationToken ct)
    {
        var sql = $"""
            SELECT {Columnas}
            FROM SFEP_Torneos_BuscoPareja AS b
            WHERE b.Torneo = @Torneo AND b.Estado = 'P'
            ORDER BY b.Fecha, b.IdBP;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaAlta>(new CommandDefinition(sql, new { Torneo = idTorneo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.ADominio())];
    }

    public async Task<AltaBuscoParejaFila?> AltaAsync(int id, CancellationToken ct)
    {
        var sql = $"SELECT {Columnas} FROM SFEP_Torneos_BuscoPareja AS b WHERE b.IdBP = @Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaAlta>(new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
        return fila?.ADominio();
    }

    public async Task<bool> EnListaAsync(int idTorneo, int licencia, CancellationToken ct)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM SFEP_Torneos_BuscoPareja AS b WHERE b.Torneo = @Torneo AND b.Licencia = @Licencia AND b.Estado = 'P'
            ) THEN 1 ELSE 0 END;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { Torneo = idTorneo, Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false) == 1;
    }

    public async Task<FichaBuscoPareja?> FichaAsync(int licencia, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(f.LicenciaJugador AS int) AS Licencia, f.Nombre, f.Apellido1, f.Apellido2, f.Genero
            FROM SFEP_Fichas AS f
            WHERE f.LicenciaJugador = @Licencia
            ORDER BY f.IdFicha DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaFicha>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : new FichaBuscoPareja(fila.Licencia, fila.Nombre, fila.Apellido1, fila.Apellido2, fila.Genero);
    }

    public async Task<SituacionBuscoPareja> SituacionAsync(int idTorneo, int licencia, string categoria, CancellationToken ct)
    {
        // Ya inscrito, como al inscribir en menores: en esa categoría o, si el torneo no deja jugar dos (DosCategorias «N»),
        // en cualquiera.
        var sql = $"""
            SET DATEFORMAT dmy;
            SELECT
                (SELECT TOP (1) YEAR({Fecha("f.FechaNac")}) FROM SFEP_Fichas AS f WHERE f.LicenciaJugador = @Licencia ORDER BY f.IdFicha DESC) AS AnioNacimiento,
                (SELECT MIN(NULLIF({Entero("d.AnoMin")}, 0)) FROM SFEP_Torneos_Desglose AS d
                 WHERE d.IdPrueba = @Torneo AND (d.Borrado IS NULL OR d.Borrado <> 'S')) AS AnioMinimo,
                CASE WHEN EXISTS (
                    SELECT 1 FROM SFEP_Inscripciones AS i
                    WHERE i.IdPrueba = @Torneo AND i.Borrado = 'N' AND (i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia)
                      AND (i.Categoria = @Categoria OR EXISTS (
                            SELECT 1 FROM SFEP_Torneos_Desglose AS d
                            WHERE d.IdPrueba = @Torneo AND (d.Borrado IS NULL OR d.Borrado <> 'S') AND d.Tipo = @Categoria AND d.DosCategorias = 'N'))
                ) THEN 1 ELSE 0 END AS YaInscrito;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleAsync<FilaSituacion>(new CommandDefinition(sql,
            new { Torneo = idTorneo, Licencia = licencia, Categoria = new DbString { Value = categoria, IsAnsi = true, Length = 50 } }, cancellationToken: ct)).ConfigureAwait(false);
        return new SituacionBuscoPareja(fila.AnioNacimiento, fila.AnioMinimo, fila.YaInscrito == 1);
    }

    public async Task<bool> ClaveCorrectaAsync(int licencia, string clave, CancellationToken ct)
    {
        // Solo dice sí o no: la clave nunca sale de la BD.
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await ClavePersonal.CorrectaAsync(conexion, licencia, clave, ct).ConfigureAwait(false);
    }

    public async Task<int> CrearAsync(NuevaAltaBuscoPareja alta, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(alta);
        const string sql = """
            INSERT INTO SFEP_Torneos_BuscoPareja
                (Torneo, Licencia, Jugador, Genero, Categoria, Lado, Provincia, Email, Observaciones, Fecha, Estado, FechaEstado)
            VALUES
                (@IdTorneo, @Licencia, @Jugador, @Genero, @Categoria, @Lado, @Provincia, @Email, @Observaciones, @Fecha, 'P', @Fecha);
            SELECT CAST(SCOPE_IDENTITY() AS int);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<int>(new CommandDefinition(sql, alta, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task ModificarAsync(CambioAltaBuscoPareja cambio, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(cambio);
        const string sql = """
            UPDATE SFEP_Torneos_BuscoPareja
            SET Categoria = @Categoria, Lado = @Lado, Provincia = @Provincia, Email = @Email, Observaciones = @Observaciones
            WHERE IdBP = @Id AND Estado = 'P';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, cambio, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task BajaAsync(int id, DateTime fecha, CancellationToken ct)
    {
        const string sql = "UPDATE SFEP_Torneos_BuscoPareja SET Estado = 'B', FechaEstado = @Fecha WHERE IdBP = @Id AND Estado = 'P';";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, new { Id = id, Fecha = fecha }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<ContactosRecientes> ContactosRecientesAsync(int idAlta, int quienLicencia, string quienEmail, DateTime desde, CancellationToken ct)
    {
        const string sql = """
            SELECT
                SUM(CASE WHEN c.QuienLicencia = @Licencia AND c.IdBP = @IdAlta THEN 1 ELSE 0 END) AS MismoRemitenteYDestino,
                SUM(CASE WHEN c.QuienLicencia = @Licencia THEN 1 ELSE 0 END) AS DelRemitente,
                SUM(CASE WHEN c.QuienEmail = @Email THEN 1 ELSE 0 END) AS DelEmail,
                SUM(CASE WHEN c.IdBP = @IdAlta THEN 1 ELSE 0 END) AS AlDestinatario
            FROM SFEP_Torneos_BuscoPareja_Contactos AS c
            WHERE c.FechaContacto >= @Desde AND (c.QuienLicencia = @Licencia OR c.QuienEmail = @Email OR c.IdBP = @IdAlta);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleAsync<FilaRecientes>(new CommandDefinition(
            sql, new { IdAlta = idAlta, Licencia = quienLicencia, Email = quienEmail, Desde = desde }, cancellationToken: ct)).ConfigureAwait(false);
        return new ContactosRecientes(fila.MismoRemitenteYDestino ?? 0, fila.DelRemitente ?? 0, fila.DelEmail ?? 0, fila.AlDestinatario ?? 0);
    }

    public async Task GuardarContactoAsync(NuevoContactoBuscoPareja contacto, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(contacto);
        const string sql = """
            INSERT INTO SFEP_Torneos_BuscoPareja_Contactos (IdBP, QuienLicencia, QuienJugador, QuienEmail, Mensaje, FechaContacto)
            VALUES (@IdAlta, @QuienLicencia, @QuienJugador, @QuienEmail, @Mensaje, @Fecha);
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        await conexion.ExecuteAsync(new CommandDefinition(sql, contacto, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaTorneo
    {
        public int IdTorneo { get; set; }
        public string? Nombre { get; set; }
        public string? Modalidad { get; set; }
        public string? Circuito { get; set; }
        public DateTime? FinInscripcion { get; set; }
    }

    private sealed class FilaSituacion
    {
        public int? AnioNacimiento { get; set; }
        public int? AnioMinimo { get; set; }
        public int YaInscrito { get; set; }
    }

    private sealed class FilaFicha
    {
        public int Licencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Genero { get; set; }
    }

    private sealed class FilaRecientes
    {
        public int? MismoRemitenteYDestino { get; set; }
        public int? DelRemitente { get; set; }
        public int? DelEmail { get; set; }
        public int? AlDestinatario { get; set; }
    }

    private sealed class FilaAlta
    {
        public int Id { get; set; }
        public int IdTorneo { get; set; }
        public int Licencia { get; set; }
        public string? Jugador { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Lado { get; set; }
        public string? Provincia { get; set; }
        public string? Email { get; set; }
        public string? Observaciones { get; set; }
        public DateTime? Fecha { get; set; }
        public string? Estado { get; set; }

        public AltaBuscoParejaFila ADominio() =>
            new(Id, IdTorneo, Licencia, Jugador, Genero, Categoria, Lado, Provincia, Email, Observaciones, Fecha, Estado);
    }
}
