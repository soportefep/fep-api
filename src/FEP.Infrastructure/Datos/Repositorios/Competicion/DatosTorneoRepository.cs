using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Datos_Torneo.asp de la API antigua (ver docs/api-antigua/competicion.md). Mismas tablas, filtros y orden con
/// parámetros. Lo que el ASP consultaba por cada cuadro (nombre, nombre del Final, inscripciones, categoría de liga,
/// parejas y tamaño) y por cada categoría (comunidades y provincias) va dentro de la misma consulta.
/// </summary>
internal sealed class DatosTorneoRepository(IDbConnectionFactory conexiones) : IDatosTorneoRepository
{
    public async Task<TorneoDatosFila?> TorneoAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.IdFederacion AS int) AS IdFederacion, CAST(t.[Año] AS int) AS Anio,
                   t.Torneo, t.FechaInicio, t.FechaFin, CAST(t.Provincia AS nvarchar(20)) AS Provincia, t.Ciudad, t.Visible,
                   t.TipoTorneo, t.ModalidadTorneo, t.InfoAdicional, t.FechaInscripcion, t.FechaPreInscripcion,
                   c.Club, c.Direccion, CAST(c.IdClub AS nvarchar(20)) AS IdClub,
                   CAST(c.Latitud AS nvarchar(40)) AS Latitud, CAST(c.Longitud AS nvarchar(40)) AS Longitud, c.Web,
                   t.Liga, t.FotoCartel, t.PagoTPV AS PagoTpv, t.Wildcard, t.InfoInscripcion, t.TextoInfoObservaciones,
                   t.TextoInfoImagen, t.TextoInfoSeguridad, CAST(t.NumCoach AS int) AS NumCoach
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.IdPrueba = @Id AND t.Borrado = 'N';
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QuerySingleOrDefaultAsync<FilaTorneo>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? null : new TorneoDatosFila(
            f.IdPrueba, f.IdFederacion, f.Anio, f.Torneo, f.FechaInicio, f.FechaFin, f.Provincia, f.Ciudad, f.Visible, f.TipoTorneo,
            f.ModalidadTorneo, f.InfoAdicional, f.FechaInscripcion, f.FechaPreInscripcion, f.Club, f.Direccion, f.IdClub, f.Latitud,
            f.Longitud, f.Web, f.Liga, f.FotoCartel, f.PagoTpv, f.Wildcard, f.InfoInscripcion, f.TextoInfoObservaciones,
            f.TextoInfoImagen, f.TextoInfoSeguridad, f.NumCoach);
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

    // Columnas de una categoría (desglose o liga «x») con los nombres de comunidad y provincia resueltos.
    private static string ColumnasCategoria(string x, string idCat, string categoria) => $"""
        {idCat} AS IdCat, {categoria} AS Categoria, {x}.Genero, {x}.Renovado, CAST({x}.Cuota AS decimal(18, 4)) AS Cuota,
        CAST({x}.AnoMin AS int) AS AnoMin, CAST({x}.AnoMax AS int) AS AnoMax,
        CAST({x}.RestriccionRankingIni AS int) AS RankingIni, CAST({x}.RestriccionRankingFin AS int) AS RankingFin,
        CAST({x}.SunpadMin AS decimal(18, 4)) AS SunpadMin, CAST({x}.SunpadMax AS decimal(18, 4)) AS SunpadMax,
        CAST({x}.ResidenciaAutonomia AS int) AS ResidenciaAutonomia,
        (SELECT TOP (1) co.Comunidad FROM SFEP_Comunidades AS co WHERE co.IdComunidad = {x}.ResidenciaAutonomia) AS ResidenciaAutonomiaNombre,
        CAST({x}.ClubAutonomia AS int) AS ClubAutonomia,
        (SELECT TOP (1) co.Comunidad FROM SFEP_Comunidades AS co WHERE co.IdComunidad = {x}.ClubAutonomia) AS ClubAutonomiaNombre,
        CAST({x}.ResidenciaProvincia AS int) AS ResidenciaProvincia,
        (SELECT TOP (1) p.Provincia FROM SFEP_Provincias AS p WHERE p.IdProvincia = {x}.ResidenciaProvincia) AS ResidenciaProvinciaNombre,
        CAST({x}.ClubProvincia AS int) AS ClubProvincia,
        (SELECT TOP (1) p.Provincia FROM SFEP_Provincias AS p WHERE p.IdProvincia = {x}.ClubProvincia) AS ClubProvinciaNombre,
        {x}.Comunitarios, {x}.Extranjeros, {x}.Residentes
        """;

    public Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasDesgloseAsync(int idPrueba, CancellationToken ct) =>
        CategoriasAsync($"""
            SELECT {ColumnasCategoria("d", "CAST(NULL AS int)", "d.Tipo")}
            FROM SFEP_Torneos_Desglose AS d
            INNER JOIN SFEP_Categorias AS ca ON d.Tipo = ca.TextoCategoria
            WHERE d.IdPrueba = @Id AND d.Visible = 'S' AND d.Borrado = 'N'
            ORDER BY ca.Categoria, d.Id;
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
        // El ASP no ordenaba: aquí, por el orden en que se asignaron.
        const string sql = """
            SELECT fi.NombreCompleto, fi.Movil, jt.Tipo
            FROM SFEP_Fichas AS fi
            INNER JOIN SFEP_Torneos_Jueces AS j ON fi.LicenciaArbitro = j.IdLicencia
            INNER JOIN SFEP_Torneos_JuecesTipos AS jt ON j.Tipo = jt.Tipo
            WHERE j.IdPrueba = @Id AND j.Borrado = 'N'
            ORDER BY j.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaJuez>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new JuezFila(f.NombreCompleto, f.Movil, f.Tipo))];
    }

    public async Task<IReadOnlyList<DocumentoTorneoFila>> DocumentosAsync(int idPrueba, CancellationToken ct)
    {
        // OJO: en SFEP_Torneos_Adjuntos la columna IdTorneo guarda el IdPrueba.
        const string sql = "SELECT a.Archivo, a.Link FROM SFEP_Torneos_Adjuntos AS a WHERE a.IdTorneo = @Id ORDER BY a.Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaDocumento>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new DocumentoTorneoFila(f.Archivo, f.Link))];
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
        const string sql = "SELECT * FROM SFEP_Torneos_Desglose WHERE IdPrueba = @Id ORDER BY Id;";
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
        public int? NumCoach { get; set; }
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
