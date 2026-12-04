using Dapper;
using FEP.Application.Federacion;

namespace FEP.Infrastructure.Datos.Repositorios.Federacion;

/// <summary>
/// Origen: Datos_Federacion.asp de la web antigua (docs/web-antigua/federacion.md, sección 3). Mismas tablas, uniones y
/// filtros que el ASP (también sus rarezas: técnicos y árbitros del total por la comunidad de la ficha, por federación
/// por la de la licencia; el total de jugadores solo cuenta licencias con federación, el género y la edad del total
/// todas), con parámetros en vez de SQL concatenado. La ficha nunca lee claves, cuentas ni pasarelas.
/// </summary>
internal sealed class DatosFederacionRepository(IDbConnectionFactory conexiones) : IDatosFederacionRepository
{
    private const string Jugadores = """
        FROM SFEP_Licencia AS l
        INNER JOIN SFEP_Fichas AS f ON l.IdLicencia = f.LicenciaJugador
        WHERE l.[Año] = @Anio AND l.Tipo = 'J' AND l.Tramitado = 'S'
        """;

    public async Task<FichaFederacionFila?> FichaAsync(int id, CancellationToken ct)
    {
        const string sql = """
            SELECT f.IdFederacion AS Id, f.Federacion AS Nombre, f.Abreviatura, CAST(f.Comunidad AS int) AS IdComunidad,
                   f.Presidente, f.Direccion, CAST(f.CP AS nvarchar(20)) AS CP, f.Localidad,
                   CAST(f.Telefono1 AS nvarchar(50)) AS Telefono1, CAST(f.Telefono2 AS nvarchar(50)) AS Telefono2, f.Email, f.Web
            FROM SFEP_Federaciones AS f
            WHERE f.IdFederacion = @Id AND f.IdFederacion BETWEEN 0 AND 99;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<FichaFederacionFila>(
            new CommandDefinition(sql, new { Id = id }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<EstadisticasFederacionFila> EstadisticasAsync(int id, int anio, CancellationToken ct)
    {
        var total = id == 0;
        var deLaFederacion = total ? string.Empty : " AND l.Federacion = @Id";

        // Técnicos y árbitros: el total une la ficha con la federación por comunidad; una federación, por la licencia.
        var unionFederacion = total
            ? "INNER JOIN SFEP_Federaciones AS fe ON f.Comunidad = fe.Comunidad"
            : "INNER JOIN SFEP_Federaciones AS fe ON l.Federacion = fe.IdFederacion";
        string Licencias(char tipo, string extra) => $"""
            SELECT COUNT(*)
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Fichas AS f ON l.IdFicha = f.IdFicha
            {unionFederacion}
            WHERE l.[Año] = @Anio AND l.Tipo = '{tipo}' AND l.Tramitado = 'S'{deLaFederacion}{extra};
            """;

        var sql = $"""
            SELECT COUNT(l.Federacion) {Jugadores}{deLaFederacion};

            SELECT CAST(l.Federacion AS int) AS Federacion, COUNT(*) AS Licencias
            {Jugadores} AND l.Federacion IS NOT NULL
            GROUP BY l.Federacion;

            {Licencias('T', string.Empty)}

            {Licencias('A', " AND f.ArbitroHabilitadoFEP = 'S'")}

            SELECT COUNT(*)
            FROM SFEP_Federaciones AS fe
            INNER JOIN SFEP_Clubes AS c ON fe.Comunidad = c.Comunidad
            INNER JOIN SFEP_Clubes_Licencia AS cl ON c.IdClub = cl.IdClub
            WHERE cl.[Año] = @Anio AND cl.Renovado = 'S'{(total ? string.Empty : " AND fe.IdFederacion = @Id")};

            SELECT ISNULL(SUM(CASE WHEN f.Genero = 'M' THEN 1 ELSE 0 END), 0) AS Masculino,
                   ISNULL(SUM(CASE WHEN f.Genero = 'F' THEN 1 ELSE 0 END), 0) AS Femenino
            {Jugadores}{deLaFederacion};

            SELECT ISNULL(SUM(CASE WHEN e.Edad <= 18 THEN 1 ELSE 0 END), 0) AS Menores,
                   ISNULL(SUM(CASE WHEN e.Edad > 18 AND e.Edad <= 23 THEN 1 ELSE 0 END), 0) AS Sub23,
                   ISNULL(SUM(CASE WHEN e.Edad > 23 AND e.Edad <= 39 THEN 1 ELSE 0 END), 0) AS Senior,
                   ISNULL(SUM(CASE WHEN e.Edad > 39 THEN 1 ELSE 0 END), 0) AS Veteranos
            FROM (
                SELECT @Anio - YEAR((CASE WHEN ISDATE(CAST(f.FechaNac AS nvarchar(60))) = 1 THEN CONVERT(datetime, f.FechaNac, 103) END)) AS Edad
                {Jugadores}{deLaFederacion}
            ) AS e;

            SELECT CAST(h.[Año] AS int) AS Anio, CAST(h.Licencia AS int) AS Licencias
            FROM SFEP_Web_Historial AS h
            WHERE h.Federacion = @Id AND h.Licencia IS NOT NULL;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(
            new CommandDefinition(sql, new { Id = id, Anio = anio }, cancellationToken: ct)).ConfigureAwait(false);

        var jugadores = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var porFederacion = (await lector.ReadAsync<LicenciasFederacionFila>().ConfigureAwait(false)).ToList();
        var tecnicos = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var arbitros = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var clubes = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var genero = await lector.ReadSingleAsync<FilaGenero>().ConfigureAwait(false);
        var edades = await lector.ReadSingleAsync<FilaEdades>().ConfigureAwait(false);
        var historial = (await lector.ReadAsync<HistorialLicenciasFila>().ConfigureAwait(false)).ToList();

        return new EstadisticasFederacionFila(
            jugadores, tecnicos, arbitros, clubes, genero.Masculino, genero.Femenino,
            edades.Menores, edades.Sub23, edades.Senior, edades.Veteranos, porFederacion, historial);
    }

    private sealed record FilaGenero(int Masculino, int Femenino);

    private sealed record FilaEdades(int Menores, int Sub23, int Senior, int Veteranos);
}
