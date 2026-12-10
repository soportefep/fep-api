using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Cat_Visibles y TorneosJugador (CampeonatosJugador) de la API antigua (ver docs/api-antigua/competicion.md).
/// Mismos filtros, uniones y orden con parámetros; las consultas que el ASP repetía por fila (nombres de cuadro,
/// inscripción de cada torneo, categorías de cada torneo abierto) van dentro de la misma consulta.
/// </summary>
internal sealed class CuadrosJugadorRepository(IDbConnectionFactory conexiones) : ICuadrosJugadorRepository
{
    public async Task<(bool Existe, string? VerCuadros)> VerCuadrosTorneoAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = "SELECT TOP (1) CAST(1 AS bit) AS Existe, VerCuadros FROM SFEP_Torneos WHERE IdPrueba = @Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaVer>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? (false, null) : (true, fila.VerCuadros);
    }

    public async Task<IReadOnlyDictionary<string, string?>> VerCuadrosPorGeneroAsync(int idPrueba, CancellationToken ct)
    {
        // El ASP miraba la primera fila sin ORDER BY (orden no garantizado): aquí, la de menor Id.
        const string sql = """
            SELECT d.Genero, d.VerCuadros
            FROM (SELECT Genero, VerCuadros, ROW_NUMBER() OVER (PARTITION BY Genero ORDER BY Id) AS n
                  FROM SFEP_Torneos_Desglose WHERE IdPrueba = @Id AND Genero IN ('M', 'F', 'X')) AS d
            WHERE d.n = 1;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaVer>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return filas.ToDictionary(f => f.Genero!.ToUpperInvariant(), f => f.VerCuadros);
    }

    public async Task<IReadOnlyList<CuadroVisibleFila>> CuadrosAbsolutoAsync(int idPrueba, CancellationToken ct)
    {
        // Misma unión y agrupación que Cat_Visibles.asp (los tres géneros en una consulta); el nombre personalizado de
        // cada cuadro, que el ASP pedía uno a uno, con OUTER APPLY.
        const string sql = """
            SELECT g.Genero, g.Categoria, g.Cuadro, g.Nivel, g.Cat2,
                   CASE g.Nivel WHEN 1 THEN g.Consola1 WHEN 2 THEN g.Consola2 WHEN 3 THEN g.Consola3 WHEN 4 THEN g.Consola4
                                WHEN 5 THEN g.Consola5 WHEN 6 THEN g.Consola6 WHEN 7 THEN g.Consola7 WHEN 8 THEN g.Consola8
                                WHEN 9 THEN g.Consola9 WHEN 10 THEN g.Consola10 WHEN 21 THEN g.ConsolaPrevia
                                WHEN 31 THEN g.ConsolaPrePrevia WHEN 201 THEN g.ConsolaPrevia2 WHEN 301 THEN g.ConsolaPrevia3
                                WHEN 401 THEN g.ConsolaPrevia4 WHEN 501 THEN g.ConsolaPrevia5 END AS ConsolaNivel,
                   CAST(CASE WHEN n.Existe IS NULL THEN 0 ELSE 1 END AS bit) AS TieneNombre, n.Nombre
            FROM (
                SELECT t.IdPrueba, c.Categoria, c.Genero, c.Cuadro, CAST(c.Nivel AS int) AS Nivel, o.Id AS Orden,
                       CAST(d.Cat2 AS int) AS Cat2,
                       CAST(d.Consola1 AS int) AS Consola1, CAST(d.Consola2 AS int) AS Consola2, CAST(d.Consola3 AS int) AS Consola3,
                       CAST(d.Consola4 AS int) AS Consola4, CAST(d.Consola5 AS int) AS Consola5, CAST(d.Consola6 AS int) AS Consola6,
                       CAST(d.Consola7 AS int) AS Consola7, CAST(d.Consola8 AS int) AS Consola8, CAST(d.Consola9 AS int) AS Consola9,
                       CAST(d.Consola10 AS int) AS Consola10, CAST(d.ConsolaPrevia AS int) AS ConsolaPrevia,
                       CAST(d.ConsolaPrePrevia AS int) AS ConsolaPrePrevia, CAST(d.ConsolaPrevia2 AS int) AS ConsolaPrevia2,
                       CAST(d.ConsolaPrevia3 AS int) AS ConsolaPrevia3, CAST(d.ConsolaPrevia4 AS int) AS ConsolaPrevia4,
                       CAST(d.ConsolaPrevia5 AS int) AS ConsolaPrevia5
                FROM SFEP_Torneos_Desglose AS d
                INNER JOIN SFEP_Torneos AS t ON d.IdPrueba = t.IdPrueba
                INNER JOIN SFEP_Torneos_Cuadros AS c
                    ON c.IdFederacion = t.IdFederacion AND c.IdTorneo = t.IdTorneo AND d.Tipo = c.Categoria AND d.Genero = c.Genero
                INNER JOIN SFEP_Torneos_OrdenCuadros AS o ON c.Cuadro = o.Cuadro AND c.Nivel = o.Nivel
                WHERE t.IdPrueba = @Id AND c.Categoria = 'ABSOLUTO' AND c.Genero IN ('M', 'F', 'X')
                GROUP BY t.IdPrueba, c.Categoria, c.Genero, c.Cuadro, c.Nivel, o.Id, d.Cat2, d.Consola1, d.Consola2, d.Consola3,
                         d.Consola4, d.Consola5, d.Consola6, d.Consola7, d.Consola8, d.Consola9, d.Consola10, d.ConsolaPrevia,
                         d.ConsolaPrePrevia, d.ConsolaPrevia2, d.ConsolaPrevia3, d.ConsolaPrevia4, d.ConsolaPrevia5
            ) AS g
            OUTER APPLY (SELECT TOP (1) 1 AS Existe, cn.Nombre
                         FROM SFEP_Torneos_Cuadros_Nombres AS cn
                         WHERE cn.Nivel = g.Nivel AND cn.IdPrueba = g.IdPrueba AND cn.Categoria = g.Categoria
                           AND cn.Genero = g.Genero AND cn.Cuadro = g.Cuadro
                         ORDER BY cn.Nombre) AS n
            ORDER BY g.Genero, g.Orden, g.Nivel, g.Cuadro;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCuadro>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CuadroVisibleFila(
            f.Genero!.ToUpperInvariant(), f.Categoria, f.Cuadro, f.Nivel, f.Cat2, f.ConsolaNivel, f.TieneNombre, f.Nombre))];
    }

    public async Task<bool> FichaExisteAsync(int licencia, CancellationToken ct)
    {
        const string sql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM SFEP_Fichas WHERE LicenciaJugador = @Licencia) THEN 1 ELSE 0 END;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<JugadorLicenciaFila?> JugadorAsync(int licencia, CancellationToken ct)
    {
        // Licencia J más reciente unida a su club (INNER: sin club no hay fila) y a la ficha, como TorneosJugador.asp.
        const string sql = """
            SELECT TOP (1) CAST(l.Federacion AS int) AS Federacion, CAST(c.Provincia AS int) AS ProvinciaClub,
                   YEAR((CASE WHEN ISDATE(CAST(fi.FechaNac AS nvarchar(60))) = 1 THEN CONVERT(date, fi.FechaNac, 103) END)) AS AnioNacimiento, fi.Genero
            FROM SFEP_Licencia AS l
            INNER JOIN SFEP_Clubes AS c ON l.ClubLicencia = c.IdClub
            INNER JOIN SFEP_Fichas AS fi ON l.IdLicencia = fi.LicenciaJugador
            WHERE l.IdLicencia = @Licencia AND l.Tipo = 'J'
            ORDER BY l.[Año] DESC, l.Id DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaJugador>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : new JugadorLicenciaFila(fila.Federacion, fila.ProvinciaClub, fila.AnioNacimiento, fila.Genero);
    }

    public async Task<IReadOnlyList<CampeonatoJugadorFila>> CampeonatosAsync(
        int licencia, JugadorLicenciaFila jugador, DateTime ahora, CancellationToken ct)
    {
        // Seis bloques en el orden del ASP, cada uno por fecha de fin de inscripción (desempate por torneo).
        // «Puede apuntarse»: alguna categoría visible y no borrada de su género (o X) cuyo rango de años de nacimiento
        // incluye el suyo, en SFEP_Torneos_Ligas si el torneo es de liga o en el desglose si no. Sin año de nacimiento
        // (el ASP fallaba), en ninguno.
        const string columnas = """
            CAST(t.IdPrueba AS int) AS IdPrueba, t.Torneo, c.Club, t.FechaInicio, t.FechaFin, t.FechaInscripcion
            """;
        const string puedeApuntarse = """
            @Anio IS NOT NULL AND (
                (t.Liga = 'S' AND EXISTS (SELECT 1 FROM SFEP_Torneos_Ligas AS tl
                    WHERE tl.IdPrueba = t.IdPrueba AND tl.Borrado = 'N' AND tl.Visible = 'S'
                      AND tl.AnoMin <= @Anio AND tl.AnoMax >= @Anio AND (tl.Genero = 'X' OR tl.Genero = @Genero)))
             OR ((t.Liga IS NULL OR t.Liga <> 'S') AND EXISTS (SELECT 1 FROM SFEP_Torneos_Desglose AS d
                    WHERE d.IdPrueba = t.IdPrueba AND (d.Genero = @Genero OR d.Genero = 'X')
                      AND d.AnoMin <= @Anio AND d.AnoMax >= @Anio AND d.Borrado = 'N' AND d.Visible = 'S')))
            """;
        // Los abiertos de su federación exigen que su comunidad tenga provincias (el ASP los unía con INNER JOIN).
        const string federacionConProvincias = """
            EXISTS (SELECT 1 FROM SFEP_Federaciones AS f
                    INNER JOIN SFEP_Comunidades AS co ON f.Comunidad = co.IdComunidad
                    INNER JOIN SFEP_Provincias AS p ON co.IdComunidad = p.IdComunidad
                    WHERE f.IdFederacion = t.IdFederacion)
            """;

        var sql = $"""
            SELECT {columnas}, i.Aleatorio
            FROM SFEP_Inscripciones AS i
            INNER JOIN SFEP_Torneos AS t ON i.IdPrueba = t.IdPrueba
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE (i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia) AND i.Borrado = 'N'
              AND t.FechaInscripcion > @Ahora AND t.Borrado = 'N' AND t.Visible = 'S'
            ORDER BY t.FechaInscripcion, t.IdPrueba;

            SELECT {columnas}, ins.Aleatorio
            FROM SFEP_Torneos_Jugadores AS tj
            INNER JOIN SFEP_Torneos AS t ON t.IdFederacion = tj.IdFederacion AND tj.Torneo = t.IdTorneo
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            OUTER APPLY (SELECT TOP (1) i.Aleatorio FROM SFEP_Inscripciones AS i
                         WHERE i.IdPrueba = t.IdPrueba AND (i.Jug1_Licencia = @Licencia OR i.Jug2_Licencia = @Licencia)
                           AND i.Borrado = 'N'
                         ORDER BY i.IdInsc) AS ins
            WHERE t.FechaFin >= @Hoy AND t.Borrado = 'N' AND t.Visible = 'S' AND tj.IdFicha = @Licencia
            ORDER BY t.FechaInscripcion, t.IdPrueba;

            SELECT {columnas}
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.TipoTorneo = 'PAREJAS' AND t.FechaInscripcion > @Ahora AND t.Provincia = @Provincia
              AND t.Borrado = 'N' AND t.Visible = 'S' AND t.IdFederacion = @Federacion
              AND {federacionConProvincias} AND {puedeApuntarse}
            ORDER BY t.FechaInscripcion, t.IdPrueba;

            SELECT {columnas}
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.TipoTorneo = 'PAREJAS' AND t.FechaInscripcion > @Ahora AND t.Provincia <> @Provincia
              AND t.Borrado = 'N' AND t.Visible = 'S' AND t.IdFederacion = @Federacion
              AND {federacionConProvincias} AND {puedeApuntarse}
            ORDER BY t.FechaInscripcion, t.IdPrueba;

            SELECT {columnas}
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.FechaInscripcion > @Ahora AND t.Borrado = 'N' AND t.Visible = 'S' AND t.IdFederacion = 0
              AND t.TipoTorneo = 'PAREJAS' AND {puedeApuntarse}
            ORDER BY t.FechaInscripcion, t.IdPrueba;

            SELECT {columnas}
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.FechaFin > @AyerAhora AND t.FechaInscripcion < @Ahora AND t.Borrado = 'N' AND t.Visible = 'S'
              AND t.TipoTorneo = 'PAREJAS' AND (t.IdFederacion = @Federacion OR t.IdFederacion = 0)
            ORDER BY t.FechaInscripcion, t.IdPrueba;
            """;

        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            Licencia = licencia,
            Ahora = ahora,
            Hoy = ahora.Date,
            AyerAhora = ahora.AddDays(-1),
            Provincia = jugador.ProvinciaClub,
            jugador.Federacion,
            Anio = jugador.AnioNacimiento,
            jugador.Genero,
        }, cancellationToken: ct)).ConfigureAwait(false);

        var resultado = new List<CampeonatoJugadorFila>();
        foreach (var estado in new[] { EstadoCampeonato.Inscrito, EstadoCampeonato.Compitiendo, EstadoCampeonato.Abierto,
                                        EstadoCampeonato.Abierto, EstadoCampeonato.Abierto, EstadoCampeonato.EnJuego })
        {
            var filas = await lector.ReadAsync<FilaCampeonato>().ConfigureAwait(false);
            resultado.AddRange(filas.Select(f => new CampeonatoJugadorFila(
                estado, f.IdPrueba, f.Torneo, f.Club, f.FechaInicio, f.FechaFin, f.FechaInscripcion, f.Aleatorio)));
        }

        return resultado;
    }

    private sealed class FilaVer
    {
        public bool Existe { get; set; }
        public string? Genero { get; set; }
        public string? VerCuadros { get; set; }
    }

    private sealed class FilaCuadro
    {
        public string? Genero { get; set; }
        public string? Categoria { get; set; }
        public string? Cuadro { get; set; }
        public int? Nivel { get; set; }
        public int? Cat2 { get; set; }
        public int? ConsolaNivel { get; set; }
        public bool TieneNombre { get; set; }
        public string? Nombre { get; set; }
    }

    private sealed class FilaJugador
    {
        public int Federacion { get; set; }
        public int? ProvinciaClub { get; set; }
        public int? AnioNacimiento { get; set; }
        public string? Genero { get; set; }
    }

    private sealed class FilaCampeonato
    {
        public int IdPrueba { get; set; }
        public string? Torneo { get; set; }
        public string? Club { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public string? Aleatorio { get; set; }
    }
}
