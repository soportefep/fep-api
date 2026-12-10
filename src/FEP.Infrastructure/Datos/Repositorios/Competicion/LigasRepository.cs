using Dapper;
using FEP.Application.Competicion;

namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>
/// Origen: Ligas_Listado, Ligas_Info, Ligas_Categorias, Ligas_Clasificacion, Ligas_DetalleEquipo, Ligas_Documentos y
/// Equipos_Listado de la API antigua (ver docs/api-antigua/ligas.md). Mismos filtros y orden con parámetros (el ASP
/// concatenaba el SQL, incluso un parámetro sin limpiar); desempate estable donde el ASP no ordenaba; los jugadores de
/// cada equipo, que el ASP consultaba uno a uno, en la misma ida a la BD.
/// </summary>
internal sealed class LigasRepository(IDbConnectionFactory conexiones) : ILigasRepository
{
    private const string ColumnasGrupo = """
        CAST(l.IdCat AS int) AS IdCat, l.Categoria, l.Genero, l.TipoCuadro, CAST(l.Fase AS int) AS Fase
        """;

    public async Task<(bool Existe, string? Torneo, int? Anio, string? InfoInscripcion)> LigaAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = "SELECT TOP (1) CAST(1 AS bit) AS Existe, Torneo, CAST([Año] AS int) AS Anio, InfoInscripcion FROM SFEP_Torneos WHERE IdPrueba = @Id;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var f = await conexion.QuerySingleOrDefaultAsync<FilaLiga>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return f is null ? (false, null, null, null) : (true, f.Torneo, f.Anio, f.InfoInscripcion);
    }

    public Task<IReadOnlyList<GrupoLigaFila>> GruposAsync(int idPrueba, CancellationToken ct) =>
        GruposAsync($"""
            SELECT {ColumnasGrupo}
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Ligas AS l ON t.IdPrueba = l.IdPrueba
            WHERE t.IdPrueba = @Id AND l.Borrado = 'N' AND l.Visible = 'S'
            ORDER BY l.Genero, l.Categoria, l.IdCat;
            """, idPrueba, ct);

    public Task<IReadOnlyList<GrupoLigaFila>> GruposConFaseAsync(int idPrueba, CancellationToken ct) =>
        GruposAsync($"""
            SELECT {ColumnasGrupo}
            FROM SFEP_Torneos AS t
            INNER JOIN SFEP_Torneos_Ligas AS l ON t.IdPrueba = l.IdPrueba
            INNER JOIN SFEP_Torneos_Ligas_Fases AS fa ON l.IdPrueba = fa.IdPrueba AND l.Fase = fa.Orden
            WHERE t.IdPrueba = @Id AND l.Borrado = 'N' AND l.Visible = 'S'
            ORDER BY fa.Orden, l.IdCat;
            """, idPrueba, ct);

    private async Task<IReadOnlyList<GrupoLigaFila>> GruposAsync(string sql, int idPrueba, CancellationToken ct)
    {
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaGrupo>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new GrupoLigaFila(f.IdCat, f.Categoria, f.Genero, f.TipoCuadro, f.Fase))];
    }

    public async Task<IReadOnlyList<EquipoGrupoFila>> EquiposGrupoAsync(int idPrueba, int idGrupo, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(e.IdEquipo AS int) AS IdEquipo, CAST(e.Equipo AS nvarchar(20)) AS Equipo, e.NombreEquipo, e.Aceptado
            FROM SFEP_Inscripciones_Equipos AS e
            WHERE e.IdPrueba = @Id AND e.Grupo = @Grupo AND e.Borrado = 'N'
            ORDER BY e.IdEquipo;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaEquipoGrupo>(new CommandDefinition(sql, new { Id = idPrueba, Grupo = idGrupo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new EquipoGrupoFila(f.IdEquipo, f.Equipo, f.NombreEquipo, f.Aceptado))];
    }

    public async Task<IReadOnlyList<ClasificacionLigaFila>> ClasificacionAsync(int idPrueba, string grupo, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(q.Posicion AS int) AS Posicion, CAST(q.NumPareja AS int) AS NumPareja, CAST(q.Pareja AS nvarchar(300)) AS Pareja,
                   CAST(q.Puntos AS decimal(18, 4)) AS Puntos, CAST(q.EG AS decimal(18, 4)) AS EG, CAST(q.EP AS decimal(18, 4)) AS EP,
                   CAST(q.PG AS decimal(18, 4)) AS PG, CAST(q.PP AS decimal(18, 4)) AS PP, CAST(q.SetG AS decimal(18, 4)) AS SetG,
                   CAST(q.SetP AS decimal(18, 4)) AS SetP, CAST(q.JG AS decimal(18, 4)) AS JG, CAST(q.JP AS decimal(18, 4)) AS JP
            FROM SFEP_Torneos_Liguilla AS q
            WHERE q.IdPrueba = @Id AND q.[Categoría] = @Grupo
            ORDER BY q.Posicion, q.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaClasificacion>(new CommandDefinition(sql, new { Id = idPrueba, Grupo = grupo }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new ClasificacionLigaFila(f.Posicion, f.NumPareja, f.Pareja, f.Puntos, f.EG, f.EP, f.PG, f.PP, f.SetG, f.SetP, f.JG, f.JP))];
    }

    public async Task<(EquipoLigaFila? Equipo, IReadOnlyList<JugadorEquipoFila> Jugadores)> EquipoAsync(int idEquipo, CancellationToken ct)
    {
        const string sql = """
            SELECT TOP (1) e.NombreEquipo, l.Categoria AS Grupo, e.Capitan
            FROM SFEP_Torneos_Ligas AS l
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON l.IdCat = e.Grupo
            INNER JOIN SFEP_Torneos AS t ON l.IdPrueba = t.IdPrueba
            WHERE e.IdEquipo = @Id;

            SELECT CAST(j.NumLicencia AS int) AS NumLicencia, j.Nombre, j.Apellido1, j.Apellido2, j.Categoria,
                   CAST(j.Puntos AS decimal(18, 4)) AS Puntos
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo = @Id
            ORDER BY j.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idEquipo }, cancellationToken: ct)).ConfigureAwait(false);
        var equipo = await lector.ReadSingleOrDefaultAsync<FilaEquipo>().ConfigureAwait(false);
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false))
            .Select(j => new JugadorEquipoFila(j.NumLicencia, j.Nombre, j.Apellido1, j.Apellido2, j.Categoria, j.Puntos)).ToList();
        return (equipo is null ? null : new EquipoLigaFila(equipo.NombreEquipo, equipo.Grupo, equipo.Capitan), jugadores);
    }

    public async Task<(EquipoPrivadoFila? Equipo, int? NumJugMin, int? NumJugMax, IReadOnlyList<JugadorEquipoFila> Jugadores)> DatosEquipoAsync(
        int idEquipo, CancellationToken ct)
    {
        // Como Ligas_DatosEquipo.asp: los límites del grupo del equipo (sin filtro de visible ni borrado) y la ficha
        // unida a su grupo y su torneo. Aleatorio es la clave del equipo (decisión: se mantiene en la fachada).
        const string sql = """
            SELECT TOP (1) CAST(l.NumJugMin AS int) AS NumJugMin, CAST(l.NumJugMax AS int) AS NumJugMax
            FROM SFEP_Inscripciones_Equipos AS e
            INNER JOIN SFEP_Torneos_Ligas AS l ON l.IdCat = e.Grupo
            WHERE e.IdEquipo = @Id;

            SELECT TOP (1) e.NombreEquipo, l.Categoria AS Grupo, e.Capitan, CAST(e.Telefono AS nvarchar(30)) AS Telefono, e.Email,
                   e.Aleatorio AS Clave, CAST(e.Observaciones AS nvarchar(max)) AS Observaciones
            FROM SFEP_Torneos_Ligas AS l
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON l.IdCat = e.Grupo
            INNER JOIN SFEP_Torneos AS t ON e.IdPrueba = t.IdPrueba
            WHERE e.IdEquipo = @Id;

            SELECT CAST(j.NumLicencia AS int) AS NumLicencia, j.Nombre, j.Apellido1, j.Apellido2, j.Categoria,
                   CAST(j.Puntos AS decimal(18, 4)) AS Puntos
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            WHERE j.IdEquipo = @Id
            ORDER BY j.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idEquipo }, cancellationToken: ct)).ConfigureAwait(false);
        var limites = await lector.ReadSingleOrDefaultAsync<FilaLimites>().ConfigureAwait(false);
        var e = await lector.ReadSingleOrDefaultAsync<FilaEquipoPrivado>().ConfigureAwait(false);
        var jugadores = (await lector.ReadAsync<FilaJugador>().ConfigureAwait(false))
            .Select(j => new JugadorEquipoFila(j.NumLicencia, j.Nombre, j.Apellido1, j.Apellido2, j.Categoria, j.Puntos)).ToList();
        return (e is null ? null : new EquipoPrivadoFila(e.NombreEquipo, e.Grupo, e.Capitan, e.Telefono, e.Email, e.Clave, e.Observaciones),
            limites?.NumJugMin, limites?.NumJugMax, jugadores);
    }

    private sealed class FilaLimites
    {
        public int? NumJugMin { get; set; }
        public int? NumJugMax { get; set; }
    }

    private sealed class FilaEquipoPrivado
    {
        public string? NombreEquipo { get; set; }
        public string? Grupo { get; set; }
        public string? Capitan { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public string? Clave { get; set; }
        public string? Observaciones { get; set; }
    }

    public async Task<IReadOnlyList<DocumentoLigaFila>> DocumentosAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = "SELECT a.Icono, a.Archivo, a.Link FROM SFEP_Torneos_Adjuntos AS a WHERE a.IdTorneo = @Id ORDER BY a.IdArchivo;";
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        var filas = await conexion.QueryAsync<FilaDocumento>(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new DocumentoLigaFila(f.Icono, f.Archivo, f.Link))];
    }

    public async Task<(IReadOnlyList<EquipoTorneoFila> Equipos, IReadOnlyList<JugadorEquipoContactoFila> Jugadores)> EquiposTorneoAsync(int idPrueba, CancellationToken ct)
    {
        const string sql = """
            SELECT CAST(e.IdEquipo AS int) AS IdEquipo, e.Genero, e.NombreEquipo, c.Club, e.Capitan, e.Telefono, e.Email,
                   CAST(e.Puntos AS decimal(18, 4)) AS Puntos
            FROM SFEP_Clubes AS c
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON c.IdClub = e.Equipo
            WHERE e.IdPrueba = @Id AND e.Borrado = 'N'
            ORDER BY e.Genero, e.IdEquipo;

            SELECT CAST(j.IdEquipo AS int) AS IdEquipo, CAST(j.NumLicencia AS int) AS NumLicencia, j.Nombre, j.Apellido1, j.Apellido2,
                   CAST(j.DNI AS nvarchar(30)) AS Dni, CAST(j.Telefono AS nvarchar(30)) AS Telefono, j.Email,
                   CAST(j.Puntos AS decimal(18, 4)) AS Puntos
            FROM SFEP_Inscripciones_Equipos_Jugadores AS j
            INNER JOIN SFEP_Inscripciones_Equipos AS e ON j.IdEquipo = e.IdEquipo
            WHERE e.IdPrueba = @Id AND e.Borrado = 'N' AND j.Borrado = 'N'
            ORDER BY j.IdEquipo, j.Apellido1, j.Apellido2, j.Id;
            """;
        await using var conexion = await conexiones.AbrirAsync(ct).ConfigureAwait(false);
        using var lector = await conexion.QueryMultipleAsync(new CommandDefinition(sql, new { Id = idPrueba }, cancellationToken: ct)).ConfigureAwait(false);
        var equipos = (await lector.ReadAsync<FilaEquipoTorneo>().ConfigureAwait(false))
            .Select(e => new EquipoTorneoFila(e.IdEquipo, e.Genero, e.NombreEquipo, e.Club, e.Capitan, e.Telefono, e.Email, e.Puntos)).ToList();
        var jugadores = (await lector.ReadAsync<FilaJugadorContacto>().ConfigureAwait(false))
            .Select(j => new JugadorEquipoContactoFila(j.IdEquipo, j.NumLicencia, j.Nombre, j.Apellido1, j.Apellido2, j.Dni, j.Telefono, j.Email, j.Puntos)).ToList();
        return (equipos, jugadores);
    }

    private sealed class FilaLiga
    {
        public string? Torneo { get; set; }
        public int? Anio { get; set; }
        public string? InfoInscripcion { get; set; }
    }

    private sealed class FilaGrupo
    {
        public int IdCat { get; set; }
        public string? Categoria { get; set; }
        public string? Genero { get; set; }
        public string? TipoCuadro { get; set; }
        public int? Fase { get; set; }
    }

    private sealed class FilaEquipoGrupo
    {
        public int IdEquipo { get; set; }
        public string? Equipo { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Aceptado { get; set; }
    }

    private sealed class FilaClasificacion
    {
        public int? Posicion { get; set; }
        public int? NumPareja { get; set; }
        public string? Pareja { get; set; }
        public decimal? Puntos { get; set; }
        public decimal? EG { get; set; }
        public decimal? EP { get; set; }
        public decimal? PG { get; set; }
        public decimal? PP { get; set; }
        public decimal? SetG { get; set; }
        public decimal? SetP { get; set; }
        public decimal? JG { get; set; }
        public decimal? JP { get; set; }
    }

    private sealed class FilaEquipo
    {
        public string? NombreEquipo { get; set; }
        public string? Grupo { get; set; }
        public string? Capitan { get; set; }
    }

    private sealed class FilaJugador
    {
        public int? NumLicencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Categoria { get; set; }
        public decimal? Puntos { get; set; }
    }

    private sealed class FilaDocumento
    {
        public string? Icono { get; set; }
        public string? Archivo { get; set; }
        public string? Link { get; set; }
    }

    private sealed class FilaEquipoTorneo
    {
        public int IdEquipo { get; set; }
        public string? Genero { get; set; }
        public string? NombreEquipo { get; set; }
        public string? Club { get; set; }
        public string? Capitan { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public decimal? Puntos { get; set; }
    }

    private sealed class FilaJugadorContacto
    {
        public int IdEquipo { get; set; }
        public int? NumLicencia { get; set; }
        public string? Nombre { get; set; }
        public string? Apellido1 { get; set; }
        public string? Apellido2 { get; set; }
        public string? Dni { get; set; }
        public string? Telefono { get; set; }
        public string? Email { get; set; }
        public decimal? Puntos { get; set; }
    }
}
