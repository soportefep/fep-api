using System.Data.Common;
using System.Globalization;
using Dapper;
using Microsoft.Extensions.Logging;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Datos_Torneo.asp de la API antigua (ver docs/api-antigua/competicion.md). Mismas tablas, filtros y orden con
/// parámetros. Lo que el ASP consultaba por cada cuadro (nombre, nombre del Final, inscripciones, categoría de liga,
/// parejas y tamaño) y por cada categoría (comunidades y provincias) va dentro de la misma consulta.
/// </summary>
internal sealed class DatosTorneoRepository(IDbConnectionFactory conexiones, ILogger<DatosTorneoRepository>? log = null) : IDatosTorneoRepository
{
    public async Task<TorneoDatosFila?> TorneoAsync(int idPrueba, CancellationToken ct)
    {
        // Lectura TOLERANTE (los tipos reales no están confirmados): números con conversión tolerante, textos y flags como nvarchar
        // (un bit o un char se leen igual), la fecha de preinscripción con conversión tolerante, el club con TOP (1) (un IdClub
        // repetido no debe duplicar la fila) y TOP (1) del torneo por si IdPrueba se repite.
        const string sql = """
            SELECT TOP (1) (CASE WHEN LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(t.IdPrueba AS nvarchar(60))))) END) AS IdPrueba, ISNULL((CASE WHEN LTRIM(RTRIM(CAST(t.IdFederacion AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.IdFederacion AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(t.IdFederacion AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(t.IdFederacion AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(t.IdFederacion AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(t.IdFederacion AS nvarchar(60))))) END), 0) AS IdFederacion,
                   (CASE WHEN LTRIM(RTRIM(CAST(t.[Año] AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.[Año] AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(t.[Año] AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(t.[Año] AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(t.[Año] AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(t.[Año] AS nvarchar(60))))) END) AS Anio,
                   CAST(t.Torneo AS nvarchar(max)) AS Torneo, (CASE WHEN ISDATE(CAST(t.FechaInicio AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInicio, 103) END) AS FechaInicio,
                   (CASE WHEN ISDATE(CAST(t.FechaFin AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaFin, 103) END) AS FechaFin, CAST(t.Provincia AS nvarchar(20)) AS Provincia,
                   CAST(t.Ciudad AS nvarchar(max)) AS Ciudad, CAST(t.Visible AS nvarchar(10)) AS Visible,
                   CAST(t.TipoTorneo AS nvarchar(100)) AS TipoTorneo, CAST(t.ModalidadTorneo AS nvarchar(100)) AS ModalidadTorneo,
                   CAST(t.InfoAdicional AS nvarchar(max)) AS InfoAdicional, (CASE WHEN ISDATE(CAST(t.FechaInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaInscripcion, 103) END) AS FechaInscripcion,
                   (CASE WHEN ISDATE(CAST(t.FechaPreInscripcion AS nvarchar(60))) = 1 THEN CONVERT(datetime, t.FechaPreInscripcion, 103) END) AS FechaPreInscripcion,
                   c.Club, CAST(t.Club2 AS nvarchar(300)) AS Club2, c.Direccion, c.IdClub, c.Latitud, c.Longitud, c.Web,
                   CAST(t.Liga AS nvarchar(10)) AS Liga, CAST(t.FotoCartel AS nvarchar(400)) AS FotoCartel,
                   CAST(t.PagoTPV AS nvarchar(10)) AS PagoTpv, CAST(t.Wildcard AS nvarchar(10)) AS Wildcard,
                   CAST(t.InfoInscripcion AS nvarchar(max)) AS InfoInscripcion,
                   CAST(t.TextoInfoObservaciones AS nvarchar(max)) AS TextoInfoObservaciones,
                   CAST(t.TextoInfoImagen AS nvarchar(max)) AS TextoInfoImagen,
                   CAST(t.TextoInfoSeguridad AS nvarchar(max)) AS TextoInfoSeguridad, CAST(t.Notificaciones AS nvarchar(max)) AS Notificaciones, LTRIM(RTRIM(CAST(t.Circuito AS nvarchar(50)))) AS Circuito, LTRIM(RTRIM(CAST(t.Empresas AS nvarchar(10)))) AS Empresas,
                   CAST(t.Preinscripcion AS nvarchar(10)) AS Preinscripcion, CAST(t.ClaseEquipos AS nvarchar(100)) AS ClaseEquipos, (CASE WHEN LTRIM(RTRIM(CAST(t.NumCoach AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(t.NumCoach AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST(t.NumCoach AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST(t.NumCoach AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST(t.NumCoach AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST(t.NumCoach AS nvarchar(60))))) END) AS NumCoach
            FROM SFEP_Torneos AS t
            OUTER APPLY (SELECT TOP (1) CAST(cl.Club AS nvarchar(400)) AS Club, CAST(cl.Direccion AS nvarchar(400)) AS Direccion,
                                CAST(cl.IdClub AS nvarchar(20)) AS IdClub, CAST(cl.Latitud AS nvarchar(40)) AS Latitud,
                                CAST(cl.Longitud AS nvarchar(40)) AS Longitud, CAST(cl.Web AS nvarchar(400)) AS Web
                         FROM SFEP_Clubes AS cl
                         WHERE cl.IdClub = t.Club) AS c
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QueryFirstOrDefaultAsync<FilaTorneo>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new TorneoDatosFila(
            f.IdPrueba, f.IdFederacion, f.Anio, f.Torneo, f.FechaInicio, f.FechaFin, f.Provincia, f.Ciudad, f.Visible, f.TipoTorneo,
            f.ModalidadTorneo, f.InfoAdicional, f.FechaInscripcion, f.FechaPreInscripcion, Sede.Nombre(f.Club, f.Club2), f.Direccion, f.IdClub, f.Latitud,
            f.Longitud, f.Web, f.Liga, f.FotoCartel, f.PagoTpv, f.Wildcard, f.InfoInscripcion, f.TextoInfoObservaciones,
            f.TextoInfoImagen, f.TextoInfoSeguridad, f.NumCoach, f.Notificaciones, f.Circuito, f.Empresas,
            f.Preinscripcion, f.ClaseEquipos);
    }

    public async Task<bool> HayInscripcionesDeLigaAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS (SELECT 1 FROM SFEP_Inscripciones AS i
                                     INNER JOIN SFEP_Torneos_Ligas AS l ON i.CatLiga = l.IdCat
                                     WHERE i.IdPrueba = @Id AND i.Borrado = 'N') THEN 1 ELSE 0 END;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
    }

    // Número decimal leído con tolerancia: si la columna es texto con coma decimal («15,50») también se entiende; si no se
    // entiende, NULL (antes, CAST → error de conversión y 500 de toda la ficha).
    private static string Decimal(string columna) =>
        $"(CASE WHEN REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') LIKE '%[0-9]%' AND REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') NOT LIKE '%[^0-9.-]%' AND REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') NOT LIKE '%.%.%' AND REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.') NOT LIKE '_%-%' AND LEN(REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.')) <= 18 THEN CONVERT(decimal(18, 4), REPLACE(LTRIM(RTRIM(CAST(REPLACE(CAST({columna} AS nvarchar(40)), ',', '.') AS nvarchar(60)))), ',', '.')) END)";

    // Columnas de una categoría (desglose o liga «x») con los nombres de comunidad y provincia resueltos. Lectura
    // TOLERANTE: números con conversión tolerante y textos/flags como nvarchar (los tipos reales no están confirmados).
    private static string ColumnasCategoria(string x, string idCat, string categoria) => $"""
        {idCat} AS IdCat, CAST({categoria} AS nvarchar(200)) AS Categoria, CAST({x}.Genero AS nvarchar(10)) AS Genero,
        CAST({x}.Renovado AS nvarchar(10)) AS Renovado, {Decimal(x + ".Cuota")} AS Cuota,
        (CASE WHEN LTRIM(RTRIM(CAST({x}.AnoMin AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.AnoMin AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.AnoMin AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.AnoMin AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.AnoMin AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.AnoMin AS nvarchar(60))))) END) AS AnoMin, (CASE WHEN LTRIM(RTRIM(CAST({x}.AnoMax AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.AnoMax AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.AnoMax AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.AnoMax AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.AnoMax AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.AnoMax AS nvarchar(60))))) END) AS AnoMax,
        (CASE WHEN LTRIM(RTRIM(CAST({x}.RestriccionRankingIni AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.RestriccionRankingIni AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.RestriccionRankingIni AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.RestriccionRankingIni AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.RestriccionRankingIni AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.RestriccionRankingIni AS nvarchar(60))))) END) AS RankingIni, (CASE WHEN LTRIM(RTRIM(CAST({x}.RestriccionRankingFin AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.RestriccionRankingFin AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.RestriccionRankingFin AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.RestriccionRankingFin AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.RestriccionRankingFin AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.RestriccionRankingFin AS nvarchar(60))))) END) AS RankingFin,
        {Decimal(x + ".SunpadMin")} AS SunpadMin, {Decimal(x + ".SunpadMax")} AS SunpadMax,
        (CASE WHEN LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60))))) END) AS ResidenciaAutonomia,
        (SELECT TOP (1) CAST(co.Comunidad AS nvarchar(200)) FROM SFEP_Comunidades AS co
         WHERE co.IdComunidad = (CASE WHEN LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ResidenciaAutonomia AS nvarchar(60))))) END)) AS ResidenciaAutonomiaNombre,
        (CASE WHEN LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60))))) END) AS ClubAutonomia,
        (SELECT TOP (1) CAST(co.Comunidad AS nvarchar(200)) FROM SFEP_Comunidades AS co
         WHERE co.IdComunidad = (CASE WHEN LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ClubAutonomia AS nvarchar(60))))) END)) AS ClubAutonomiaNombre,
        (CASE WHEN LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60))))) END) AS ResidenciaProvincia,
        (SELECT TOP (1) CAST(p.Provincia AS nvarchar(200)) FROM SFEP_Provincias AS p
         WHERE p.IdProvincia = (CASE WHEN LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ResidenciaProvincia AS nvarchar(60))))) END)) AS ResidenciaProvinciaNombre,
        (CASE WHEN LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60))))) END) AS ClubProvincia,
        (SELECT TOP (1) CAST(p.Provincia AS nvarchar(200)) FROM SFEP_Provincias AS p
         WHERE p.IdProvincia = (CASE WHEN LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60))))) <= 9 AND (LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))) NOT LIKE '%[^0-9]%' OR (LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))) LIKE '-_%' AND SUBSTRING(LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60)))), 2, 60) NOT LIKE '%[^0-9]%')) THEN CONVERT(int, LTRIM(RTRIM(CAST({x}.ClubProvincia AS nvarchar(60))))) END)) AS ClubProvinciaNombre,
        CAST({x}.Comunitarios AS nvarchar(10)) AS Comunitarios, CAST({x}.Extranjeros AS nvarchar(10)) AS Extranjeros,
        CAST({x}.Residentes AS nvarchar(10)) AS Residentes
        """;

    public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasDesgloseAsync(int idPrueba, CancellationToken ct) =>
        CategoriasAsync($"""
            SELECT {ColumnasCategoria("d", "CAST(NULL AS int)", "d.Tipo")}
            FROM SFEP_Torneos_Desglose AS d
            INNER JOIN SFEP_Categorias AS ca ON d.Tipo = ca.TextoCategoria
            WHERE d.IdPrueba = @Id AND d.Visible = 'S' AND d.Borrado = 'N'
            -- Sin desempate por «Id»: SFEP_Torneos_Desglose no tiene esa columna en la BD real (500 en producción).
            ORDER BY ca.Categoria, CASE d.Genero WHEN 'M' THEN 1 WHEN 'F' THEN 2 WHEN 'X' THEN 3 ELSE 4 END, d.Tipo;
            """, idPrueba, ct);

    public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaInscritasAsync(int idPrueba, CancellationToken ct) =>
        // Una fila por categoría de liga con alguna inscripción no borrada (el ASP lo hacía con GROUP BY).
        CategoriasAsync($"""
            SELECT {ColumnasCategoria("l", "CAST(l.IdCat AS int)", "l.Categoria")}
            FROM SFEP_Torneos_Ligas AS l
            WHERE EXISTS (SELECT 1 FROM SFEP_Inscripciones AS i WHERE i.CatLiga = l.IdCat AND i.IdPrueba = @Id AND i.Borrado = 'N')
            ORDER BY l.Categoria, l.IdCat;
            """, idPrueba, ct);

    public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaAsync(int idPrueba, CancellationToken ct) =>
        CategoriasAsync($"""
            SELECT {ColumnasCategoria("l", "CAST(l.IdCat AS int)", "l.Categoria")}
            FROM SFEP_Torneos_Ligas AS l
            WHERE l.IdPrueba = @Id AND l.Visible = 'S' AND l.Borrado = 'N'
            ORDER BY l.Categoria, l.IdCat;
            """, idPrueba, ct);

    private async Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasAsync(string sql, int idPrueba, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCategoria>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CategoriaInscripcionFila(
            f.IdCat, f.Categoria, f.Genero, f.Renovado, f.Cuota, f.AnoMin, f.AnoMax, f.RankingIni, f.RankingFin, f.SunpadMin, f.SunpadMax,
            f.ResidenciaAutonomia, f.ResidenciaAutonomiaNombre, f.ClubAutonomia, f.ClubAutonomiaNombre,
            f.ResidenciaProvincia, f.ResidenciaProvinciaNombre, f.ClubProvincia, f.ClubProvinciaNombre,
            f.Comunitarios, f.Extranjeros, f.Residentes))];
    }

    public async Task<IReadOnlyList<JuezFila>> JuecesAsync(int idPrueba, CancellationToken ct)
    {
        // El ASP no ordenaba: aquí, por el orden en que se asignaron (IdJuez; la tabla real no tiene «Id»).
        const string sql = """
            SELECT CAST(fi.NombreCompleto AS nvarchar(400)) AS NombreCompleto, CAST(fi.Movil AS nvarchar(40)) AS Movil,
                   CAST(jt.Tipo AS nvarchar(100)) AS Tipo, j.IdJuez,
                   CAST(CASE WHEN j.FechaAceptacion IS NULL OR LTRIM(RTRIM(CAST(j.FechaAceptacion AS nvarchar(60)))) = N'' THEN 0 ELSE 1 END AS bit) AS Firmado
            FROM SFEP_Fichas AS fi
            INNER JOIN SFEP_Torneos_Jueces AS j ON fi.LicenciaArbitro = j.IdLicencia
            INNER JOIN SFEP_Torneos_JuecesTipos AS jt ON j.Tipo = jt.Tipo
            WHERE j.IdPrueba = @Id AND j.Borrado = 'N'
            ORDER BY j.IdJuez;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaJuez>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new JuezFila(f.NombreCompleto, f.Movil, f.Tipo, f.IdJuez, f.Firmado))];
    }

    public async Task<IReadOnlyList<DocumentoTorneoFila>> DocumentosAsync(int idPrueba, CancellationToken ct)
    {
        // OJO: en SFEP_Torneos_Adjuntos la columna IdTorneo guarda el IdPrueba; la clave es IdArchivo (no hay «Id»).
        const string sql = "SELECT CAST(a.Archivo AS nvarchar(400)) AS Archivo, CAST(a.Link AS nvarchar(400)) AS Link FROM SFEP_Torneos_Adjuntos AS a WHERE a.IdTorneo = @Id ORDER BY a.IdArchivo;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaDocumento>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new DocumentoTorneoFila(f.Archivo, f.Link))];
    }

    public async Task<IReadOnlyList<ClasificatorioFila>> ClasificatoriosAsync(int idPrueba, CancellationToken ct)
    {
        // El torneo que agrupa se tiene a sí mismo de padre (Torneos_Nuevo.asp): no sale porque es de la FEP (0). El ligado
        // tiene que ser de la misma federación: en las fases previas de 2021 TorneoLigado guardaba federaciones, no torneos.
        const string sql = """
            SELECT t.IdPrueba, t.IdFederacion, CAST(f.Abreviatura AS nvarchar(100)) AS Federacion, CAST(t.Torneo AS nvarchar(400)) AS Torneo,
                   t.FechaInicio, t.FechaFin, CAST(t.Ciudad AS nvarchar(200)) AS Ciudad
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Federaciones AS f ON t.IdFederacion = f.IdFederacion
            WHERE t.IdFederacion <> 0 AND t.Borrado = 'N' AND t.Visible = 'S'
              AND (t.TorneoPadre = @Id
                   OR EXISTS (SELECT 1 FROM SFEP_Torneos AS h
                              WHERE h.TorneoPadre = @Id AND h.Borrado = 'N' AND h.IdFederacion = t.IdFederacion AND h.TorneoLigado = t.IdPrueba))
            ORDER BY f.Abreviatura, t.FechaInicio, t.IdPrueba;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClasificatorio>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new ClasificatorioFila(f.IdPrueba, f.IdFederacion, f.Federacion, f.Torneo, f.FechaInicio, f.FechaFin, f.Ciudad))];
    }

    public async Task<(IReadOnlyList<GrupoCuadrosFila> Grupos, IReadOnlyList<CuadroTorneoFila> Cuadros)> CuadrosAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = """
            -- Grupos (género, categoría) con cuadros, por el orden de la categoría.
            SELECT c.Genero, c.Categoria AS Cat
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdTorneo = c.IdTorneo AND t.IdFederacion = c.IdFederacion
            INNER JOIN SFEP_Categorias AS ca ON c.Categoria = ca.TextoCategoria
            WHERE t.IdPrueba = @Id
            GROUP BY c.Genero, c.Categoria, ca.Categoria
            ORDER BY ca.Categoria, c.Genero;

            -- Cuadros con orden de presentación y todo lo que el ASP consultaba uno a uno.
            WITH cuadros AS (
                SELECT t.IdTorneo, t.IdFederacion, c.Genero, c.Categoria AS Cat, CAST(c.Nivel AS int) AS Nivel, c.Cuadro,
                       o.Id AS Orden, ca.Categoria AS OrdenCategoria
                FROM SFEP_Torneos AS t
                INNER JOIN SFEP_Torneos_Cuadros AS c ON t.IdFederacion = c.IdFederacion AND t.IdTorneo = c.IdTorneo
                INNER JOIN SFEP_Categorias AS ca ON c.Categoria = ca.TextoCategoria
                INNER JOIN SFEP_Torneos_OrdenCuadros AS o ON c.Cuadro = o.Cuadro AND c.Nivel = o.Nivel
                WHERE t.IdPrueba = @Id
                GROUP BY t.IdTorneo, t.IdFederacion, c.Genero, c.Categoria, c.Nivel, c.Cuadro, o.Id, ca.Categoria
            )
            SELECT q.Genero, q.Cat, q.Nivel, q.Cuadro,
                   CAST(CASE WHEN nom.Existe IS NULL THEN 0 ELSE 1 END AS bit) AS TieneNombre, nom.Nombre,
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos_Cuadros_Nombres AS nf
                                          WHERE nf.IdPrueba = @Id AND nf.Nivel = q.Nivel AND nf.Categoria = q.Cat
                                            AND nf.Genero = q.Genero AND nf.Cuadro = 'Final') THEN 1 ELSE 0 END AS bit) AS FinalTieneNombre,
                   ISNULL((SELECT MAX(CAST(j.NumPareja AS int))
                           FROM SFEP_Torneos_Jugadores AS j
                           INNER JOIN SFEP_Torneos_Cuadros AS c2
                               ON c2.Pareja = j.NumPareja AND j.Categoria = c2.Categoria AND j.Genero = c2.Genero
                              AND j.Torneo = c2.IdTorneo AND j.IdFederacion = c2.IdFederacion
                           WHERE j.Torneo = q.IdTorneo AND j.IdFederacion = q.IdFederacion AND j.Genero = q.Genero
                             AND j.Categoria = q.Cat AND c2.Nivel = q.Nivel AND c2.Cuadro = q.Cuadro), 0) AS NumParejas,
                   tam.Tamano,
                   CAST(CASE WHEN ins.Existe IS NULL THEN 0 ELSE 1 END AS bit) AS HayInscripciones,
                   CAST(ins.CatLiga AS int) AS CatLigaInscripcion, ins.Categoria AS CategoriaInscripcion, lc.Categoria AS CategoriaLiga
            FROM cuadros AS q
            OUTER APPLY (SELECT TOP (1) 1 AS Existe, n.Nombre FROM SFEP_Torneos_Cuadros_Nombres AS n
                         WHERE n.IdPrueba = @Id AND n.Nivel = q.Nivel AND n.Categoria = q.Cat AND n.Genero = q.Genero AND n.Cuadro = q.Cuadro
                         ORDER BY n.Id) AS nom
            OUTER APPLY (SELECT CASE WHEN COUNT(*) = 0 THEN 0 ELSE MAX(CAST(c3.Posicion AS int)) END AS Tamano
                         FROM SFEP_Torneos_Cuadros AS c3
                         WHERE c3.IdTorneo = q.IdTorneo AND c3.IdFederacion = q.IdFederacion AND c3.Genero = q.Genero
                           AND c3.Categoria = q.Cat AND c3.Cuadro = q.Cuadro AND c3.Nivel = q.Nivel
                           AND c3.Avance = (SELECT MAX(c4.Avance) FROM SFEP_Torneos_Cuadros AS c4
                                            WHERE c4.IdTorneo = q.IdTorneo AND c4.IdFederacion = q.IdFederacion AND c4.Genero = q.Genero
                                              AND c4.Categoria = q.Cat AND c4.Cuadro = q.Cuadro AND c4.Nivel = q.Nivel)) AS tam
            OUTER APPLY (SELECT TOP (1) 1 AS Existe, i.Categoria, i.CatLiga FROM SFEP_Inscripciones AS i
                         WHERE i.IdPrueba = @Id AND i.Genero = q.Genero AND i.Borrado = 'N' AND i.Categoria = q.Cat
                         ORDER BY i.CatLiga DESC, i.IdInsc) AS ins
            OUTER APPLY (SELECT TOP (1) l.Categoria FROM SFEP_Inscripciones AS i
                         INNER JOIN SFEP_Torneos_Ligas AS l ON i.CatLiga = l.IdCat
                         WHERE i.Categoria = q.Cat AND i.IdPrueba = @Id AND i.Genero = q.Genero AND i.Borrado = 'N'
                           AND l.NivelAsociado = CASE WHEN q.Nivel IN (21, 31) THEN 1 WHEN q.Nivel = 201 THEN 2 WHEN q.Nivel = 301 THEN 3
                                                      WHEN q.Nivel = 401 THEN 4 WHEN q.Nivel = 501 THEN 5 ELSE q.Nivel END
                         ORDER BY i.CatLiga DESC, i.IdInsc) AS lc
            ORDER BY q.OrdenCategoria, q.Genero, q.Orden, q.Nivel, q.Cuadro;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        var grupos = (await lector.ReadAsync<FilaGrupo>().ConfigureAwait(false)).Select(g => new GrupoCuadrosFila(g.Genero, g.Cat)).ToList();
        var cuadros = (await lector.ReadAsync<FilaCuadro>().ConfigureAwait(false)).Select(c => new CuadroTorneoFila(
            c.Genero, c.Cat, c.Nivel, c.Cuadro, c.TieneNombre, c.Nombre, c.FinalTieneNombre, c.NumParejas, c.Tamano,
            c.HayInscripciones, c.CatLigaInscripcion, c.CategoriaInscripcion, c.CategoriaLiga)).ToList();
        return (grupos, cuadros);
    }

    public async Task<IReadOnlyDictionary<(string Genero, string Tipo), IReadOnlyDictionary<string, object?>>> DesglosesAsync(int idPrueba, CancellationToken ct)
    {
        // SELECT * como el ASP: los flags Ver… son muchas columnas y el de los grupos se elige por nombre («Ver» + cuadro).
        // Sin «ORDER BY Id»: SFEP_Torneos_Desglose no tiene esa columna en la BD real (500 en producción).
        const string sql = "SELECT * FROM SFEP_Torneos_Desglose WHERE IdPrueba = @Id ORDER BY Genero, Tipo;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);

        var resultado = new Dictionary<(string, string), IReadOnlyDictionary<string, object?>>();
        foreach (var fila in filas.Cast<IDictionary<string, object>>())
        {
            var columnas = fila.ToDictionary(c => c.Key, c => (object?)c.Value, StringComparer.OrdinalIgnoreCase);
            var clave = (ReglasDatosTorneo.Clave(columnas.GetValueOrDefault("Genero") as string), ReglasDatosTorneo.Clave(columnas.GetValueOrDefault("Tipo") as string));
            resultado.TryAdd(clave, columnas);   // la primera fila de cada (género, tipo), como el ASP
        }

        return resultado;
    }

    /// <summary>Clave de la fila de arbitraje (su IdPartido), tolerante: si no es un número, NULL.</summary>
    private const string IdArbitraje = """
        (CASE WHEN LTRIM(RTRIM(CAST(a.IdPartido AS nvarchar(60)))) <> '' AND LEN(LTRIM(RTRIM(CAST(a.IdPartido AS nvarchar(60))))) <= 9
                   AND LTRIM(RTRIM(CAST(a.IdPartido AS nvarchar(60)))) NOT LIKE '%[^0-9]%'
              THEN CONVERT(int, LTRIM(RTRIM(CAST(a.IdPartido AS nvarchar(60))))) END)
        """;

    public async Task<DirectoTorneoFila> DirectoAsync(int idPrueba, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var video = await conexion.QuerySingleOrDefaultAsync<FilaVideo>(new CommandDefinition("""
            SELECT TOP (1) CAST(t.VisibleVideo AS nvarchar(10)) AS VisibleVideo, CAST(t.Youtube AS nvarchar(max)) AS Youtube
            FROM SFEP_Torneos AS t
            WHERE t.IdPrueba = @Id;
            """, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);

        // El arbitraje activo es un extra: si su lectura falla (la tabla de producción no es como se espera), la ficha
        // sale igual, sin marcadores ni vídeos por partido.
        IReadOnlyList<MarcadorFila> marcadores;
        try
        {
            marcadores = await MarcadoresAsync(conexion, idPrueba, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log?.LogWarning(ex, "No se pudo leer el arbitraje activo del torneo {IdPrueba}", idPrueba);
            marcadores = [];
        }

        return new DirectoTorneoFila(marcadores, video?.VisibleVideo, video?.Youtube);
    }

    /// <summary>
    /// Arbitraje activo (gestion/Torneos_ArbitrajeActivo*.asp): una fila por partido arbitrado on-line (no borradas). Se lee
    /// por pasos, cada uno a prueba de fallos, para que lo que se pueda leer salga aunque otra parte falle:
    /// 1. las filas, con la misma consulta que la web antigua (Camp_Parejas.asp): clave, marcador y si está publicado;
    /// 2. su partido: la gestión guarda género, categoría, nivel, avance y posición, y con eso se busca el partido en los
    ///    horarios (el IdPartido de la fila es su propia clave, no la del partido); y el día del partido;
    /// 3. el enlace de YouTube de cada partido, en una columna de texto añadida después: se miran todas las columnas de texto
    ///    de la tabla y se toma el primer valor con un enlace de YouTube.
    /// </summary>
    private async Task<IReadOnlyList<MarcadorFila>> MarcadoresAsync(DbConnection conexion, int idPrueba, CancellationToken ct)
    {
        var filas = (await conexion.QueryAsync<FilaArbitraje>(new CommandDefinition($"""
            SELECT {IdArbitraje} AS IdArbitraje,
                   LTRIM(RTRIM(CAST(a.Aleatorio AS nvarchar(100)))) AS Aleatorio, LTRIM(RTRIM(CAST(a.Visible AS nvarchar(10)))) AS Visible
            FROM SFEP_Torneos_Arbitraje AS a
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N'
            ORDER BY a.IdPartido;
            """, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false)).ToList();
        if (filas.Count == 0)
        {
            return [];
        }

        // Primero por las parejas; si esa lectura falla en la BD de producción, como antes (género, categoría, nivel, avance y posición).
        var partidos = await PasoAsync<IReadOnlyDictionary<int, (int? IdPartido, DateTime? Dia)>?>("partidos por parejas", idPrueba, async () => await PartidosArbitrajeAsync(conexion, idPrueba, true, ct).ConfigureAwait(false), null).ConfigureAwait(false)
            ?? await PasoAsync("partidos", idPrueba, () => PartidosArbitrajeAsync(conexion, idPrueba, false, ct), new Dictionary<int, (int? IdPartido, DateTime? Dia)>()).ConfigureAwait(false);
        var videos = await PasoAsync("vídeos", idPrueba, () => VideosArbitrajeAsync(conexion, idPrueba, ct), new Dictionary<int, string>()).ConfigureAwait(false);
        return [.. filas.Select(f =>
        {
            var p = f.IdArbitraje is { } k ? partidos.GetValueOrDefault(k) : default;
            return new MarcadorFila(p.IdPartido is > 0 ? p.IdPartido : null, f.Aleatorio, string.Equals(f.Visible, "S", StringComparison.OrdinalIgnoreCase),
                f.IdArbitraje is { } c ? videos.GetValueOrDefault(c) : null, p.Dia);
        })];
    }

    private async Task<T> PasoAsync<T>(string paso, int idPrueba, Func<Task<T>> leer, T siFalla)
    {
        try
        {
            return await leer().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log?.LogWarning(ex, "Arbitraje activo del torneo {IdPrueba}: no se pudieron leer los {Paso}", idPrueba, paso);
            return siFalla;
        }
    }

    /// <summary>Partido del cuadro y día de cada fila de arbitraje (por su clave).</summary>
    private static async Task<IReadOnlyDictionary<int, (int? IdPartido, DateTime? Dia)>> PartidosArbitrajeAsync(DbConnection conexion, int idPrueba, bool conParejas, CancellationToken ct)
    {
        // Sin parejas: exactamente la lectura que ya funcionaba en producción (sin Pareja1/Pareja2/Visible ni orden).
        var parejasArbitraje = conParejas
            ? ", LTRIM(RTRIM(CAST(a.Pareja1 AS nvarchar(30)))) AS Pareja1, LTRIM(RTRIM(CAST(a.Pareja2 AS nvarchar(30)))) AS Pareja2" : "";
        var parejasHorario = conParejas
            ? ", LTRIM(RTRIM(CAST(h.Pareja1 AS nvarchar(30)))) AS Pareja1, LTRIM(RTRIM(CAST(h.Pareja2 AS nvarchar(30)))) AS Pareja2, LTRIM(RTRIM(CAST(h.Visible AS nvarchar(10)))) AS Visible"
            : "";
        var claves = (await conexion.QueryAsync<FilaClaveArbitraje>(new CommandDefinition($"""
            SELECT {IdArbitraje} AS IdArbitraje,
                   LTRIM(RTRIM(CAST(a.Genero AS nvarchar(20)))) AS Genero, LTRIM(RTRIM(CAST(a.Categoria AS nvarchar(100)))) AS Categoria,
                   LTRIM(RTRIM(CAST(a.Nivel AS nvarchar(20)))) AS Nivel, LTRIM(RTRIM(CAST(a.Avance AS nvarchar(20)))) AS Avance,
                   LTRIM(RTRIM(CAST(a.Posicion AS nvarchar(20)))) AS Posicion, LTRIM(RTRIM(CONVERT(nvarchar(60), a.Horario, 120))) AS Horario
                   {parejasArbitraje}
            FROM SFEP_Torneos_Arbitraje AS a
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N';
            """, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false)).ToList();

        // IdPartido de los horarios, tolerante (si no es un número, no se usa).
        var horarios = (await conexion.QueryAsync<FilaHorarioArbitraje>(new CommandDefinition($"""
            SELECT LTRIM(RTRIM(CAST(h.IdPartido AS nvarchar(60)))) AS IdPartido,
                   LTRIM(RTRIM(CAST(h.Genero AS nvarchar(20)))) AS Genero, LTRIM(RTRIM(CAST(h.Categoria AS nvarchar(100)))) AS Categoria,
                   LTRIM(RTRIM(CAST(h.Nivel AS nvarchar(20)))) AS Nivel, LTRIM(RTRIM(CAST(h.Avance AS nvarchar(20)))) AS Avance,
                   LTRIM(RTRIM(CAST(h.Posicion AS nvarchar(20)))) AS Posicion, h.Dia AS Dia
                   {parejasHorario}
            FROM SFEP_Torneos_Horarios AS h
            WHERE h.IdPrueba = @Id;
            """, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false))
            .Where(h => int.TryParse(h.IdPartido, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n > 0)
            .ToList();

        var resultado = new Dictionary<int, (int? IdPartido, DateTime? Dia)>();
        foreach (var c in claves.Where(c => c.IdArbitraje is not null))
        {
            var h = HorarioDe(c, horarios);
            resultado.TryAdd(c.IdArbitraje!.Value, (
                h is not null ? int.Parse(h.IdPartido!, CultureInfo.InvariantCulture) : null,
                Fecha(c.Horario) ?? h?.Dia));
        }

        return resultado;
    }

    /// <summary>
    /// Horario (partido) de una fila de arbitraje. Primero por las dos parejas (las inscripciones que la gestión copia del
    /// horario al crear el marcador), que no se repiten; si dos parejas se cruzan más de una vez, el de su misma ronda.
    /// Si no, por género, categoría, nivel, avance y posición. Entre varios, el horario visible (el que sale en los cuadros).
    /// </summary>
    internal static FilaHorarioArbitraje? HorarioDe(FilaClaveArbitraje c, IReadOnlyList<FilaHorarioArbitraje> horarios)
    {
        static bool Pareja(string? p) => !string.IsNullOrWhiteSpace(p) && p.Trim() != "0";
        static bool Visible(FilaHorarioArbitraje h) => string.Equals(h.Visible, "S", StringComparison.OrdinalIgnoreCase);

        var clave = ClavePartido(c.Genero, c.Categoria, c.Nivel, c.Avance, c.Posicion);
        if (Pareja(c.Pareja1) && Pareja(c.Pareja2))
        {
            var mismas = horarios.Where(h => (h.Pareja1 == c.Pareja1 && h.Pareja2 == c.Pareja2) || (h.Pareja1 == c.Pareja2 && h.Pareja2 == c.Pareja1)).ToList();
            if (mismas.Count > 0)
            {
                return mismas.OrderByDescending(h => h.Avance == c.Avance).ThenByDescending(h => ClavePartido(h.Genero, h.Categoria, h.Nivel, h.Avance, h.Posicion) == clave)
                    .ThenByDescending(Visible).First();
            }
        }

        return horarios.Where(h => ClavePartido(h.Genero, h.Categoria, h.Nivel, h.Avance, h.Posicion) == clave).OrderByDescending(Visible).FirstOrDefault();
    }

    /// <summary>Enlace de YouTube de cada fila de arbitraje (por su clave), buscado en todas sus columnas de texto.</summary>
    private static async Task<IReadOnlyDictionary<int, string>> VideosArbitrajeAsync(DbConnection conexion, int idPrueba, CancellationToken ct)
    {
        var columnas = (await conexion.QueryAsync<string>(new CommandDefinition("""
            SELECT c.name FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID('dbo.SFEP_Torneos_Arbitraje')
              AND TYPE_NAME(c.system_type_id) IN ('varchar', 'nvarchar', 'char', 'nchar', 'text', 'ntext')
            ORDER BY c.column_id;
            """, cancellationToken: ct)).ConfigureAwait(false)).ToList();
        if (columnas.Count == 0)
        {
            return new Dictionary<int, string>();
        }

        // Los nombres salen del catálogo de la propia BD y van entre corchetes (escapados): no entra nada de fuera.
        var valores = columnas.Select(c => $"CAST(a.[{c.Replace("]", "]]", StringComparison.Ordinal)}] AS nvarchar(max))").ToList();
        var sql = $"""
            SELECT {IdArbitraje} AS IdArbitraje, {string.Join(", ", valores.Select((v, i) => $"{v} AS C{i}"))}
            FROM SFEP_Torneos_Arbitraje AS a
            WHERE a.IdPrueba = @Id AND a.Borrado = 'N' AND ({string.Join(" OR ", valores.Select(v => $"{v} LIKE '%youtu%'"))});
            """;
        var resultado = new Dictionary<int, string>();
        foreach (IDictionary<string, object?> fila in await conexion.QueryAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false))
        {
            if (fila["IdArbitraje"] is int k
                && fila.Where(c => c.Key != "IdArbitraje").Select(c => c.Value as string)
                    .FirstOrDefault(v => v is not null && v.Contains("youtu", StringComparison.OrdinalIgnoreCase)) is { } enlace)
            {
                resultado.TryAdd(k, enlace.Trim());
            }
        }

        return resultado;
    }

    private static string ClavePartido(string? genero, string? categoria, string? nivel, string? avance, string? posicion) =>
        string.Join("|", new[] { genero, categoria, nivel, avance, posicion }.Select(x => (x ?? string.Empty).Trim().ToUpperInvariant()));

    /// <summary>Fecha de una columna de tipo desconocido (datetime o el texto que guardaba el ASP, «dd/mm/aaaa hh:mm:ss»).</summary>
    internal static DateTime? Fecha(object? valor) => valor switch
    {
        DateTime d => d,
        DateTimeOffset o => o.DateTime,
        string s when DateTime.TryParse(s.Trim(), CultureInfo.GetCultureInfo("es-ES"), DateTimeStyles.None, out var d) => d,
        _ => null,
    };

    private sealed class FilaArbitraje
    {
        public int? IdArbitraje { get; set; }
        public string? Aleatorio { get; set; }
        public string? Visible { get; set; }
    }

    internal sealed class FilaClaveArbitraje
    {
        public int? IdArbitraje { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Nivel { get; set; }
        public string? Avance { get; set; }
        public string? Posicion { get; set; }
        public string? Horario { get; set; }
        public string? Pareja1 { get; set; }
        public string? Pareja2 { get; set; }
    }

    internal sealed class FilaHorarioArbitraje
    {
        public string? IdPartido { get; set; }
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Nivel { get; set; }
        public string? Avance { get; set; }
        public string? Posicion { get; set; }
        public DateTime? Dia { get; set; }
        public string? Pareja1 { get; set; }
        public string? Pareja2 { get; set; }
        public string? Visible { get; set; }
    }

    private sealed class FilaVideo
    {
        public string? VisibleVideo { get; set; }
        public string? Youtube { get; set; }
    }

    private sealed class FilaTorneo
    {
        public int IdPrueba { get; set; }
        public int IdFederacion { get; set; }
        public int? Anio { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Provincia { get; set; }
        public string? Ciudad { get; set; }
        public string? Visible { get; set; }
        public string? TipoTorneo { get; set; }
        public string? ModalidadTorneo { get; set; }
        public string? InfoAdicional { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public DateTime? FechaPreInscripcion { get; set; }
        public string? Club { get; set; }
        public string? Club2 { get; set; }
        public string? Direccion { get; set; }
        public string? IdClub { get; set; }
        public string? Latitud { get; set; }
        public string? Longitud { get; set; }
        public string? Web { get; set; }
        public string? Liga { get; set; }
        public string? FotoCartel { get; set; }
        public string? PagoTpv { get; set; }
        public string? Wildcard { get; set; }
        public string? InfoInscripcion { get; set; }
        public string? TextoInfoObservaciones { get; set; }
        public string? TextoInfoImagen { get; set; }
        public string? TextoInfoSeguridad { get; set; }
        public string? Empresas { get; set; }
        public string? Preinscripcion { get; set; }
        public string? ClaseEquipos { get; set; }
        public int? NumCoach { get; set; }
        public string? Notificaciones { get; set; }

        public string? Circuito { get; set; }
    }

    private sealed class FilaCategoria
    {
        public int? IdCat { get; set; }
        public string? Categoria { get; set; }
        public string? Genero { get; set; }
        public string? Renovado { get; set; }
        public decimal? Cuota { get; set; }
        public int? AnoMin { get; set; }
        public int? AnoMax { get; set; }
        public int? RankingIni { get; set; }
        public int? RankingFin { get; set; }
        public decimal? SunpadMin { get; set; }
        public decimal? SunpadMax { get; set; }
        public int? ResidenciaAutonomia { get; set; }
        public string? ResidenciaAutonomiaNombre { get; set; }
        public int? ClubAutonomia { get; set; }
        public string? ClubAutonomiaNombre { get; set; }
        public int? ResidenciaProvincia { get; set; }
        public string? ResidenciaProvinciaNombre { get; set; }
        public int? ClubProvincia { get; set; }
        public string? ClubProvinciaNombre { get; set; }
        public string? Comunitarios { get; set; }
        public string? Extranjeros { get; set; }
        public string? Residentes { get; set; }
    }

    private sealed class FilaJuez
    {
        public string? NombreCompleto { get; set; }
        public string? Movil { get; set; }
        public string? Tipo { get; set; }
        public int? IdJuez { get; set; }
        public bool Firmado { get; set; }
    }

    private sealed class FilaClasificatorio
    {
        public int IdPrueba { get; set; }
        public int IdFederacion { get; set; }
        public string? Federacion { get; set; }
        public string? Torneo { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Ciudad { get; set; }
    }

    private sealed class FilaDocumento
    {
        public string? Archivo { get; set; }
        public string? Link { get; set; }
    }

    private sealed class FilaGrupo
    {
        public string? Genero { get; set; }
        public string? Cat { get; set; }
    }

    private sealed class FilaCuadro
    {
        public string? Genero { get; set; }
        public string? Cat { get; set; }
        public int? Nivel { get; set; }
        public string? Cuadro { get; set; }
        public bool TieneNombre { get; set; }
        public string? Nombre { get; set; }
        public bool FinalTieneNombre { get; set; }
        public int NumParejas { get; set; }
        public int? Tamano { get; set; }
        public bool HayInscripciones { get; set; }
        public int? CatLigaInscripcion { get; set; }
        public string? CategoriaInscripcion { get; set; }
        public string? CategoriaLiga { get; set; }
    }
}
