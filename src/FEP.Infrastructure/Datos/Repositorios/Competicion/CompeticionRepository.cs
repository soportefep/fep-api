using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Calendario, Torneos (Listado_Torneos), Categorias_Torneo y TorneosFinalizadosJugador de la API antigua (ver
/// docs/api-antigua/competicion.md). Reproducen sus filtros y su orden con parámetros (el ASP concatenaba el SQL), con un
/// desempate estable donde el ASP dejaba el orden al azar.
/// </summary>
internal sealed class CompeticionRepository(IDbConnectionFactory conexiones) : ICompeticionRepository
{
    private const string ColumnasTorneo = """
        CAST(t.IdPrueba AS int) AS IdPrueba, CAST(t.IdFederacion AS int) AS IdFederacion, t.Torneo, c.Club, CAST(t.Club2 AS nvarchar(300)) AS Club2,
        t.FechaInicio, t.FechaFin, t.FechaInscripcion, t.TipoTorneo, t.ModalidadTorneo, t.Ciudad
        """;

    public async Task<bool> FederacionExisteAsync(int idFederacion, CancellationToken ct)
    {
        const string sql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM SFEP_Federaciones WHERE IdFederacion = @Id) THEN 1 ELSE 0 END;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { Id = idFederacion }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<CalendarioFila>> CalendarioAsync(int idFederacion, int anio, string? categoria, CancellationToken ct)
    {
        const string sql = """
            SELECT ca.FechaIni, ca.FechaFin, ca.Campeonato, ca.Sede, cc.Categoria
            FROM SFEP_Calendario AS ca
            INNER JOIN SFEP_Calendario_Categorias AS cc ON ca.Categoria = cc.Idcategoria
            WHERE ca.[Año] = @Anio AND ca.Federacion = @Federacion AND ca.Visible = 'S' AND ca.FechaIni IS NOT NULL
              AND (@Categoria IS NULL OR cc.Categoria = @Categoria)
            ORDER BY ca.FechaIni, ca.Campeonato;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCalendario>(new CommandDefinition(
            sql, new { Federacion = idFederacion, Anio = anio, Categoria = categoria }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CalendarioFila(f.FechaIni, f.FechaFin, f.Campeonato, f.Sede, f.Categoria))];
    }

    public async Task<IReadOnlyList<TorneoFila>> TorneosAsync(FiltroTorneos filtro, CancellationToken ct)
    {
        // Para la agenda de eventos:
        // - cal: categoría de la prueba del calendario que enlaza al torneo (en la BD real casi ninguna lo enlaza).
        // - ban: cartel. En la BD real los torneos casi nunca tienen FotoCartel; comunicación sube el cartel como banner de
        //   eventos de la portada (SFEP_Banners, Tipo Evento) con un enlace que acaba en IdTorneo=<id> (Camp_Equipos.asp,
        //   Camp_Silla.asp, circuitomenores…). Se toma el más reciente, esté visible o no (los pasados se ocultan).
        //   El id tiene que acabar ahí o ir seguido de algo que no sea un dígito (que 2867 no coja 28677).
        var sql = $"""
            SELECT {ColumnasTorneo}, t.Circuito, t.FotoCartel, cal.Categoria AS CategoriaCalendario, cal.TextoCategoria AS TextoCategoriaCalendario,
                   ban.Imagen AS CartelBanner,
                   CASE WHEN t.TipoTorneo = 'EQUIPOS' AND LTRIM(RTRIM(CAST(t.Preinscripcion AS nvarchar(10)))) = 'S'
                        THEN {SqlTolerante.Fecha("t.FechaPreInscripcion")} END AS FinPreinscripcion
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            OUTER APPLY (
                SELECT TOP (1) cc.Categoria, cc.TextoCategoria
                FROM SFEP_Calendario AS ca
                INNER JOIN SFEP_Calendario_Categorias AS cc ON ca.Categoria = cc.Idcategoria
                WHERE ca.IdPrueba = t.IdPrueba
                ORDER BY ca.IdCalendario) AS cal
            OUTER APPLY (
                SELECT TOP (1) b.Imagen
                FROM SFEP_Banners AS b
                WHERE b.Borrado = 'N' AND RTRIM(b.Tipo) = 'Evento' AND b.Portal = 'FEP' AND NULLIF(LTRIM(RTRIM(b.Imagen)), '') IS NOT NULL
                  AND (b.Link LIKE '%IdTorneo=' + CAST(t.IdPrueba AS varchar(12))
                       OR b.Link LIKE '%IdTorneo=' + CAST(t.IdPrueba AS varchar(12)) + '[^0-9]%')
                ORDER BY b.IdBanner DESC) AS ban
            WHERE t.Borrado = 'N' AND t.Visible = 'S' AND t.IdFederacion = @Federacion AND t.[Año] = @Anio AND t.Liga = @Liga
              -- Como Campeonatos.asp: fuera los torneos de empresas, del programa Impulso y los ligados al FIP (19721).
              AND ISNULL(t.Empresas, 'N') = 'N' AND ISNULL(t.ProgramaImpulso, 'N') = 'N' AND ISNULL(t.TorneoLigadoFEP, 0) <> 19721
              AND (@Modalidad IS NULL OR t.ModalidadTorneo = @Modalidad)
              AND (@Tipo IS NULL OR t.TipoTorneo = @Tipo)
            ORDER BY t.FechaInscripcion DESC, t.IdPrueba DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTorneo>(new CommandDefinition(sql, new
        {
            Federacion = filtro.IdFederacion, Anio = filtro.Anio, filtro.Liga, filtro.Modalidad, filtro.Tipo,
        }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.ARecord())];
    }

    public async Task<IReadOnlyList<TorneoFila>> TorneosEmpresasAsync(CancellationToken ct)
    {
        // Como Empresas.asp, con todos los años juntos: los de la FEP con Empresas = S, visibles y no borrados.
        const string sql = $"""
            SELECT {ColumnasTorneo}, t.Circuito, t.FotoCartel
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.Borrado = 'N' AND t.Visible = 'S' AND t.IdFederacion = 0 AND t.Empresas = 'S'
            ORDER BY t.FechaInicio DESC, t.IdPrueba DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTorneo>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.ARecord())];
    }

    public async Task<IReadOnlyList<TorneoFila>> TorneosImpulsoAsync(CancellationToken ct)
    {
        // Como Impulso.asp, con todos los años juntos.
        const string sql = $"""
            SELECT {ColumnasTorneo}, t.Circuito, t.FotoCartel, CAST(t.LinkCuadros AS nvarchar(400)) AS LinkCuadros
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE t.Borrado = 'N' AND t.Visible = 'S' AND t.IdFederacion = 0 AND t.ProgramaImpulso = 'S'
            ORDER BY t.FechaInicio DESC, t.IdPrueba DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaTorneo>(new CommandDefinition(sql, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => f.ARecord())];
    }

    public async Task<(int Total, IReadOnlyList<TorneoFila> Filas)> FinalizadosAsync(
        int idFederacion, DateTime antesDe, int saltar, int limite, CancellationToken ct)
    {
        var sql = $"""
            SELECT COUNT(*)
            FROM SFEP_Torneos AS t
            WHERE (t.IdFederacion = @Federacion OR t.IdFederacion = 0) AND t.FechaFin < @Antes
              AND t.TipoTorneo = 'PAREJAS' AND t.Visible = 'S' AND t.Borrado = 'N';

            SELECT {ColumnasTorneo}
            FROM SFEP_Torneos AS t
            LEFT JOIN SFEP_Clubes AS c ON t.Club = c.IdClub
            WHERE (t.IdFederacion = @Federacion OR t.IdFederacion = 0) AND t.FechaFin < @Antes
              AND t.TipoTorneo = 'PAREJAS' AND t.Visible = 'S' AND t.Borrado = 'N'
            ORDER BY t.FechaFin DESC, t.IdPrueba DESC
            OFFSET @Saltar ROWS FETCH NEXT @Limite ROWS ONLY;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(
            sql, new { Federacion = idFederacion, Antes = antesDe, Saltar = saltar, Limite = limite }, cancellationToken: ct)).ConfigureAwait(false);
        var total = await lector.ReadSingleAsync<int>().ConfigureAwait(false);
        var filas = (await lector.ReadAsync<FilaTorneo>().ConfigureAwait(false)).Select(f => f.ARecord()).ToList();
        return (total, filas);
    }

    public async Task<bool> TorneoExisteAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = "SELECT CASE WHEN EXISTS (SELECT 1 FROM SFEP_Torneos WHERE IdPrueba = @Id AND Borrado = 'N') THEN 1 ELSE 0 END;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.ExecuteScalarAsync<bool>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
    }

    public async Task<NacimientoFila?> NacimientoAsync(int licencia, CancellationToken ct)
    {
        // La fecha se lee como texto (en la BD real puede ser fecha o texto dd/mm/aaaa: SUPUESTO) y se convierte con
        // conversión tolerante; si no se entiende, el año queda NULL (en el ASP, error).
        const string sql = """
            SELECT TOP (1)
                   CAST(CASE WHEN CAST(fi.FechaNac AS nvarchar(30)) = '' THEN 1 ELSE 0 END AS bit) AS Vacia,
                   YEAR((CASE WHEN ISDATE(CAST(fi.FechaNac AS nvarchar(60))) = 1 THEN CONVERT(date, fi.FechaNac, 103) END)) AS Anio
            FROM SFEP_Fichas AS fi
            WHERE fi.LicenciaJugador = @Licencia
            ORDER BY fi.IdFicha;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var fila = await conexion.QuerySingleOrDefaultAsync<FilaNacimiento>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : new NacimientoFila(fila.Vacia, fila.Anio);
    }

    public async Task<IReadOnlyList<CategoriaTorneoFila>> CategoriasPorEdadAsync(int idPrueba, IReadOnlyCollection<int> anios, CancellationToken ct)
    {
        // AnoMin <= cada año y AnoMax >= cada año (con uno o dos jugadores, como las dos ramas del ASP).
        const string sql = """
            SELECT d.Tipo, d.Descripcion, CAST(cm.AnoInicial AS int) AS AnoInicial
            FROM SFEP_Torneos_Desglose AS d
            LEFT JOIN SFEP_CategoriasMenores AS cm ON d.Tipo = cm.Texto
            WHERE d.IdPrueba = @Prueba AND d.AnoMin <= @Menor AND d.AnoMax >= @Mayor
            GROUP BY d.IdPrueba, d.Tipo, d.Descripcion, cm.AnoInicial
            ORDER BY cm.AnoInicial DESC, d.Tipo, d.Descripcion;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaCategoria>(new CommandDefinition(
            sql, new { Prueba = idPrueba, Menor = anios.Min(), Mayor = anios.Max() }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CategoriaTorneoFila(f.Tipo, f.Descripcion, f.AnoInicial))];
    }

    public async Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) CAST(l.Federacion AS int)
            FROM SFEP_Licencia AS l
            WHERE l.IdLicencia = @Licencia AND l.Tipo = 'J'
            ORDER BY l.[Año] DESC, l.Id DESC;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        return await conexion.QuerySingleOrDefaultAsync<int?>(new CommandDefinition(sql, new { Licencia = licencia }, cancellationToken: ct)).ConfigureAwait(false);
    }

    // Filas de Dapper (propiedades con set) → records de la capa de aplicación.

    private sealed class FilaCalendario
    {
        public DateTime FechaIni { get; set; }
        public DateTime? FechaFin { get; set; }
        public string? Campeonato { get; set; }
        public string? Sede { get; set; }
        public string? Categoria { get; set; }
    }

    private sealed class FilaTorneo
    {
        public int IdPrueba { get; set; }
        public int IdFederacion { get; set; }
        public string? Torneo { get; set; }
        public string? Club { get; set; }
        public string? Club2 { get; set; }
        public DateTime? FechaInicio { get; set; }
        public DateTime? FechaFin { get; set; }
        public DateTime? FechaInscripcion { get; set; }
        public string? TipoTorneo { get; set; }
        public string? ModalidadTorneo { get; set; }
        public string? Ciudad { get; set; }
        public string? FotoCartel { get; set; }
        public string? CategoriaCalendario { get; set; }
        public string? TextoCategoriaCalendario { get; set; }
        public string? CartelBanner { get; set; }
        public string? Circuito { get; set; }
        public DateTime? FinPreinscripcion { get; set; }
        public string? LinkCuadros { get; set; }

        public TorneoFila ARecord() =>
            new(IdPrueba, IdFederacion, Torneo, Sede.Nombre(Club, Club2), FechaInicio, FechaFin, FechaInscripcion, TipoTorneo, ModalidadTorneo, Ciudad,
                FotoCartel, CategoriaCalendario, TextoCategoriaCalendario, CartelBanner, Circuito, FinPreinscripcion, LinkCuadros);
    }

    private sealed class FilaNacimiento
    {
        public bool Vacia { get; set; }
        public int? Anio { get; set; }
    }

    private sealed class FilaCategoria
    {
        public string? Tipo { get; set; }
        public string? Descripcion { get; set; }
        public int? AnoInicial { get; set; }
    }
}
