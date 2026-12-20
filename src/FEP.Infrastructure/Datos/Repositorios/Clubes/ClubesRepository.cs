using System.Text;
using Dapper;
using FEP.Application.Clubes;

namespace FEP.Infrastructure.Datos.Repositorios.Clubes;

/// <summary>
/// Origen: Clubes_Fed, Clubes_Listado, Clubes_Cercanos, Clubes_Localidades y club.asp de la API antigua (ver
/// docs/api-antigua/clubes.md). Las consultas «Legacy» reproducen sus filtros y su orden; todas usan parámetros (el ASP
/// concatenaba el SQL). Los campos que pueden ser numéricos en la BD real (CP, teléfonos, coordenadas) se leen como texto.
/// Nunca se leen columnas de claves de <c>SFEP_Clubes</c>.
/// </summary>
internal sealed class ClubesRepository(IDbConnectionFactory conexiones) : IClubesRepository
{
    private const string ColumnasResumen = """
        CAST(c.IdClub AS varchar(20)) AS IdClub, c.Club, c.Provincia AS IdProvincia, p.Provincia, c.Localidad, c.Direccion,
        CAST(c.CP AS nvarchar(20)) AS CP, CAST(c.Telefono AS nvarchar(30)) AS Telefono, c.Email, c.Web,
        CAST(c.Latitud AS nvarchar(40)) AS Latitud, CAST(c.Longitud AS nvarchar(40)) AS Longitud
        """;

    // ── Legacy ────────────────────────────────────────────────────────────────────────────────────────

    public async Task<IReadOnlyList<ClubFila>> PorFederacionLegacyAsync(
        int idFederacion, string? busqueda, OrdenClubesLegacy orden, bool descendente, CancellationToken ct)
    {
        // Columna de orden de una lista cerrada (nunca texto del usuario).
        var columna = orden switch
        {
            OrdenClubesLegacy.Provincia => "p.Provincia",
            OrdenClubesLegacy.Direccion => "c.Direccion",
            OrdenClubesLegacy.Email => "c.Email",
            OrdenClubesLegacy.Telefono => "c.Telefono",
            _ => "c.Club",
        };

        var sql = $"""
            SELECT {ColumnasResumen}
            FROM SFEP_Federaciones AS f
            INNER JOIN SFEP_Comunidades AS co ON f.Comunidad = co.IdComunidad
            INNER JOIN SFEP_Clubes AS c ON c.Comunidad = co.IdComunidad
            INNER JOIN SFEP_Provincias AS p ON c.Provincia = p.IdProvincia
            WHERE f.IdFederacion = @Federacion
              AND (   (@Patron IS NULL AND c.Baja = 'N')
                   OR (@Patron IS NOT NULL AND c.Borrado = 'N'
                       AND (c.Club LIKE @Patron OR c.Telefono LIKE @Patron OR c.Direccion LIKE @Patron
                            OR c.Email LIKE @Patron OR p.Provincia LIKE @Patron)))
            ORDER BY c.Renovado DESC, {columna}{(descendente ? " DESC" : "")}, c.IdClub;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClub>(new CommandDefinition(
            sql, new { Federacion = idFederacion, Patron = busqueda is null ? null : "%" + busqueda + "%" }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.ARecord())];
    }

    public async Task<IReadOnlyList<ClubFila>> ListadoLegacyAsync(int? idProvincia, string? localidad, CancellationToken ct)
    {
        var sql = $"""
            SELECT {ColumnasResumen}
            FROM SFEP_Clubes AS c
            LEFT JOIN SFEP_Provincias AS p ON p.IdProvincia = c.Provincia
            WHERE c.Baja = 'N' AND c.Independiente = 'N'
              AND (@Provincia IS NULL OR c.Provincia = @Provincia)
              AND (@Localidad IS NULL OR c.Localidad = @Localidad)
            ORDER BY c.Club, c.IdClub;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClub>(new CommandDefinition(
            sql, new { Provincia = idProvincia, Localidad = localidad }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.ARecord())];
    }

    public async Task<IReadOnlyList<ClubCercanoFila>> CercanosAsync(
        double latitud, double longitud, double radioKm, bool soloActivos, CancellationToken ct)
    {
        // Misma fórmula que Clubes_Cercanos (coseno esférico, radio 6371 km). Una coordenada mal escrita excluye el club
        // en vez de romper la consulta (sin TRY_CAST: la BD real está en compatibilidad 100, SQL 2008); el coseno se acota
        // a [-1, 1] para que ACOS no falle por redondeo.
        var sql = $"""
            SELECT x.*
            FROM (
                SELECT {ColumnasResumen},
                       6371 * ACOS(CASE WHEN k.Coseno > 1 THEN 1 WHEN k.Coseno < -1 THEN -1 ELSE k.Coseno END) AS Distancia
                FROM SFEP_Clubes AS c
                INNER JOIN SFEP_Provincias AS p ON c.Provincia = p.IdProvincia
                CROSS APPLY (SELECT REPLACE(LTRIM(RTRIM(CAST(c.Latitud AS nvarchar(40)))), ',', '.') AS TLat,
                                    REPLACE(LTRIM(RTRIM(CAST(c.Longitud AS nvarchar(40)))), ',', '.') AS TLon) AS t
                CROSS APPLY (SELECT CASE WHEN t.TLat LIKE '%[0-9]%' AND t.TLat NOT LIKE '%[^0-9.-]%' AND t.TLat NOT LIKE '%.%.%' AND t.TLat NOT LIKE '_%-%'
                                         THEN CAST(t.TLat AS float) END AS Lat,
                                    CASE WHEN t.TLon LIKE '%[0-9]%' AND t.TLon NOT LIKE '%[^0-9.-]%' AND t.TLon NOT LIKE '%.%.%' AND t.TLon NOT LIKE '_%-%'
                                         THEN CAST(t.TLon AS float) END AS Lon) AS g
                CROSS APPLY (SELECT COS(RADIANS(@Latitud)) * COS(RADIANS(g.Lat)) * COS(RADIANS(g.Lon) - RADIANS(@Longitud))
                                    + SIN(RADIANS(@Latitud)) * SIN(RADIANS(g.Lat)) AS Coseno) AS k
                WHERE g.Lat IS NOT NULL AND g.Lon IS NOT NULL
                  AND (@SoloActivos = 0 OR (c.Baja = 'N' AND (c.Club IS NULL OR c.Club NOT LIKE '%NO ELEGIR%')))
            ) AS x
            WHERE x.Distancia < @Radio
            ORDER BY x.Distancia, x.IdClub;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCercano>(new CommandDefinition(
            sql, new { Latitud = latitud, Longitud = longitud, Radio = radioKm, SoloActivos = soloActivos }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new ClubCercanoFila(
            f.IdClub ?? string.Empty, f.Club, f.IdProvincia, f.Provincia, f.Localidad, f.Direccion, f.CP, f.Telefono, f.Email, f.Web,
            f.Latitud, f.Longitud, f.Distancia))];
    }

    public async Task<IReadOnlyList<string>> LocalidadesAsync(int idProvincia, bool soloActivos, CancellationToken ct)
    {
        const string sql = """
            SELECT c.Localidad
            FROM SFEP_Clubes AS c
            WHERE c.Provincia = @Provincia AND c.Localidad <> ''
              AND (@SoloActivos = 0 OR c.Baja = 'N')
            GROUP BY c.Localidad
            ORDER BY c.Localidad;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return [.. await conexion.QueryAsync<string>(new CommandDefinition(
            sql, new { Provincia = idProvincia, SoloActivos = soloActivos }, cancellationToken: ct)).ConfigureAwait(false)];
    }

    public async Task<(ClubDetalleFila? Club, IReadOnlyList<string> Fotos)> DetalleAsync(string idClub, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(c.IdClub AS varchar(20)) AS IdClub, c.Club, c.Provincia AS IdProvincia, p.Provincia, c.Localidad,
                   c.Direccion, CAST(c.CP AS nvarchar(20)) AS CP, CAST(c.Telefono AS nvarchar(30)) AS Telefono,
                   CAST(c.Telefono2 AS nvarchar(30)) AS Telefono2, c.Email, c.EmailFiscal, c.Web,
                   CAST(c.Latitud AS nvarchar(40)) AS Latitud, CAST(c.Longitud AS nvarchar(40)) AS Longitud,
                   c.Clases, c.TPV, c.ReservaWeb, c.ReservaSMS, c.ReservaTelf, c.OrganizaPartidos,
                   c.PistasCubMuro, c.PistasDesMuro, c.PistasCubCristal, c.PistasDesCristal, c.PistasInd, c.Logo
            FROM SFEP_Clubes AS c
            INNER JOIN SFEP_Provincias AS p ON c.Provincia = p.IdProvincia
            WHERE c.IdClub = @Id AND c.Baja = 'N';

            SELECT f.Foto
            FROM SFEP_Clubes_Fotos AS f
            WHERE f.IdClub = @Id AND f.Borrado = 'N'
            ORDER BY f.Foto;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Id = new DbString { Value = idClub, IsAnsi = true, Length = 20 } }, cancellationToken: ct)).ConfigureAwait(false);
        var club = await lector.ReadFirstOrDefaultAsync<FilaDetalle>().ConfigureAwait(false);
        var fotos = (await lector.ReadAsync<string>().ConfigureAwait(false)).ToList();
        return club is null ? (null, []) : (club.ARecord(), fotos);
    }

    public async Task<IReadOnlyDictionary<string, string?>> RenovacionesAsync(IReadOnlyCollection<string> idsClub, int anio, CancellationToken ct)
    {
        var resultado = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (idsClub.Count == 0)
        {
            return resultado;
        }

        const string sql = """
            SELECT CAST(l.IdClub AS varchar(20)) AS IdClub, l.Renovado
            FROM SFEP_Clubes_Licencia AS l
            WHERE l.[Año] = @Anio AND l.IdClub IN @Ids;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        // SQL Server admite como mucho 2100 parámetros por consulta: se consulta por bloques.
        foreach (var bloque in idsClub.Select(i => i.TrimEnd(' ')).Distinct().Chunk(1000))
        {
            var filas = await conexion.QueryAsync<(string IdClub, string? Renovado)>(new CommandDefinition(
                sql, new { Anio = anio, Ids = bloque }, cancellationToken: ct)).ConfigureAwait(false);
            foreach (var (id, renovado) in filas)
            {
                resultado.TryAdd(id.TrimEnd(' '), renovado);   // como el ASP: la primera fila del año
            }
        }

        return resultado;
    }

    // ── Búsqueda nueva ──────────────────────────────────────────────────────────────────────────────────

    public async Task<(int Total, IReadOnlyList<ClubFila> Filas)> BuscarAsync(FiltroClubes filtro, int saltar, int limite, CancellationToken ct)
    {
        const string where = """
            FROM SFEP_Clubes AS c
            INNER JOIN SFEP_Provincias AS p ON c.Provincia = p.IdProvincia
            WHERE c.Baja = 'N' AND (c.Club IS NULL OR c.Club NOT LIKE '%NO ELEGIR%')
              AND (@Federacion IS NULL OR EXISTS (SELECT 1 FROM SFEP_Federaciones AS f
                                                  WHERE f.IdFederacion = @Federacion AND f.Comunidad = c.Comunidad))
              AND (@Provincia IS NULL OR c.Provincia = @Provincia)
              AND (@Localidad IS NULL OR c.Localidad COLLATE Latin1_General_CI_AI = @Localidad)
              AND (@Patron IS NULL OR c.Club COLLATE Latin1_General_CI_AI LIKE @Patron ESCAPE '\')
              AND (@RenovadosEnAnio IS NULL OR EXISTS (SELECT 1 FROM SFEP_Clubes_Licencia AS l
                                                       WHERE l.IdClub = c.IdClub AND l.[Año] = @RenovadosEnAnio AND l.Renovado = 'S'))
            """;
        var sql = $"""
            SELECT COUNT(*) {where};
            SELECT {ColumnasResumen} {where}
            ORDER BY c.Club, c.IdClub
            OFFSET @Saltar ROWS FETCH NEXT @Limite ROWS ONLY;
            """;

        var parametros = new
        {
            filtro.Federacion,
            filtro.Provincia,
            filtro.Localidad,
            Patron = filtro.Texto is null ? null : "%" + EscaparLike(filtro.Texto) + "%",
            filtro.RenovadosEnAnio,
            Saltar = saltar,
            Limite = limite,
        };

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, parametros, cancellationToken: ct)).ConfigureAwait(false);
        var total = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var filas = await lector.ReadAsync<FilaClub>().ConfigureAwait(false);
        return (total, [.. filas.Select(f => f.ARecord())]);
    }

    /// <summary>Escapa los comodines de LIKE para buscar el texto literal.</summary>
    private static string EscaparLike(string texto)
    {
        var sb = new StringBuilder(texto.Length);
        foreach (var ch in texto)
        {
            if (ch is '\\' or '%' or '_' or '[')
            {
                sb.Append('\\');
            }

            sb.Append(ch);
        }

        return sb.ToString();
    }

    // Filas de lectura (Dapper las rellena por propiedad, con conversión de tipos) que se pasan a los records.

    private class FilaClub
    {
        public string? IdClub { get; init; }
        public string? Club { get; init; }
        public int? IdProvincia { get; init; }
        public string? Provincia { get; init; }
        public string? Localidad { get; init; }
        public string? Direccion { get; init; }
        public string? CP { get; init; }
        public string? Telefono { get; init; }
        public string? Email { get; init; }
        public string? Web { get; init; }
        public string? Latitud { get; init; }
        public string? Longitud { get; init; }

        public ClubFila ARecord() => new(IdClub ?? string.Empty, Club, IdProvincia, Provincia, Localidad, Direccion, CP, Telefono, Email, Web, Latitud, Longitud);
    }

    private sealed class FilaCercano : FilaClub
    {
        public double Distancia { get; init; }
    }

    private sealed class FilaDetalle
    {
        public string? IdClub { get; init; }
        public string? Club { get; init; }
        public int? IdProvincia { get; init; }
        public string? Provincia { get; init; }
        public string? Localidad { get; init; }
        public string? Direccion { get; init; }
        public string? CP { get; init; }
        public string? Telefono { get; init; }
        public string? Telefono2 { get; init; }
        public string? Email { get; init; }
        public string? EmailFiscal { get; init; }
        public string? Web { get; init; }
        public string? Latitud { get; init; }
        public string? Longitud { get; init; }
        public string? Clases { get; init; }
        public string? TPV { get; init; }
        public string? ReservaWeb { get; init; }
        public string? ReservaSMS { get; init; }
        public string? ReservaTelf { get; init; }
        public string? OrganizaPartidos { get; init; }
        public int? PistasCubMuro { get; init; }
        public int? PistasDesMuro { get; init; }
        public int? PistasCubCristal { get; init; }
        public int? PistasDesCristal { get; init; }
        public int? PistasInd { get; init; }
        public string? Logo { get; init; }

        public ClubDetalleFila ARecord() => new(
            IdClub ?? string.Empty, Club, IdProvincia, Provincia, Localidad, Direccion, CP, Telefono, Telefono2, Email, EmailFiscal, Web,
            Latitud, Longitud, Clases, TPV, ReservaWeb, ReservaSMS, ReservaTelf, OrganizaPartidos,
            PistasCubMuro, PistasDesMuro, PistasCubCristal, PistasDesCristal, PistasInd, Logo);
    }
}
