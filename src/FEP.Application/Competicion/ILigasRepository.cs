namespace FEP.Application.Competicion;

/// <summary>Grupo (categoría) de una liga por equipos (<c>SFEP_Torneos_Ligas</c>), con el nombre de su fase si se pide.</summary>
public sealed record GrupoLigaFila(int IdCat, string? Categoria, string? Genero, string? TipoCuadro, int? Fase);

/// <summary>Equipo inscrito en un grupo de una liga.</summary>
public sealed record EquipoGrupoFila(int IdEquipo, string? Equipo, string? NombreEquipo, string? Aceptado);

/// <summary>Fila de la clasificación de un grupo de liga (<c>SFEP_Torneos_Liguilla</c>).</summary>
public sealed record ClasificacionLigaFila(
    int? Posicion, int? NumPareja, string? Pareja, decimal? Puntos, decimal? EG, decimal? EP, decimal? PG, decimal? PP,
    decimal? SetG, decimal? SetP, decimal? JG, decimal? JP);

/// <summary>Equipo de una liga con su grupo y su capitán (sin contacto ni clave).</summary>
public sealed record EquipoLigaFila(string? NombreEquipo, string? Grupo, string? Capitan);

/// <summary>Jugador de un equipo de liga (sin datos personales: los de Equipos_Listado van en <see cref="JugadorEquipoContactoFila"/>).</summary>
public sealed record JugadorEquipoFila(int? NumLicencia, string? Nombre, string? Apellido1, string? Apellido2, string? Categoria, decimal? Puntos);

/// <summary>
/// Ficha completa de un equipo (Ligas_DatosEquipo) CON el teléfono y el email del capitán y la CLAVE del equipo (la
/// contraseña con la que se gestiona), como hoy: decisión tomada (30/11/2026) de mantenerla en la fachada Legacy. La
/// cara nueva nunca la devuelve.
/// </summary>
public sealed record EquipoPrivadoFila(
    string? NombreEquipo, string? Grupo, string? Capitan, string? Telefono, string? Email, string? Clave, string? Observaciones);

/// <summary>Documento adjunto de una liga.</summary>
public sealed record DocumentoLigaFila(string? Icono, string? Archivo, string? Link);

/// <summary>
/// Equipo de un torneo con el contacto de su capitán (Equipos_Listado). Datos personales: solo la fachada Legacy, como
/// hoy (decisión pendiente).
/// </summary>
public sealed record EquipoTorneoFila(
    int IdEquipo, string? Genero, string? NombreEquipo, string? Club, string? Capitan, string? Telefono, string? Email, decimal? Puntos);

/// <summary>Jugador de un equipo con DNI, teléfono y email (Equipos_Listado; solo la fachada Legacy).</summary>
public sealed record JugadorEquipoContactoFila(
    int IdEquipo, int? NumLicencia, string? Nombre, string? Apellido1, string? Apellido2, string? Dni, string? Telefono, string? Email, decimal? Puntos);

/// <summary>
/// Lectura de ligas por equipos. Origen: Ligas_Listado, Ligas_Info, Ligas_Categorias, Ligas_Clasificacion,
/// Ligas_DetalleEquipo, Ligas_Documentos y Equipos_Listado de la API antigua (docs/api-antigua/ligas.md).
/// </summary>
public interface ILigasRepository
{
    /// <summary>La liga (un torneo, sin filtro de visible ni borrado): nombre, año e información de inscripción.</summary>
    Task<(bool Existe, string? Torneo, int? Anio, string? InfoInscripcion)> LigaAsync(int idPrueba, CancellationToken ct);

    /// <summary>Grupos visibles y no borrados de la liga, por género y nombre.</summary>
    Task<IReadOnlyList<GrupoLigaFila>> GruposAsync(int idPrueba, CancellationToken ct);

    /// <summary>
    /// Grupos visibles y no borrados que tienen fase en <c>SFEP_Torneos_Ligas_Fases</c>, por orden de fase. <c>Fase</c> es
    /// el NÚMERO de fase (el ASP lee la columna <c>Fase</c> del grupo, no el nombre de la fase: SUPUESTO).
    /// </summary>
    Task<IReadOnlyList<GrupoLigaFila>> GruposConFaseAsync(int idPrueba, CancellationToken ct);

    /// <summary>Equipos no borrados de un grupo (aceptados o no), por id.</summary>
    Task<IReadOnlyList<EquipoGrupoFila>> EquiposGrupoAsync(int idPrueba, int idGrupo, CancellationToken ct);

    /// <summary>Clasificación de un grupo (por el texto del grupo, como el ASP), por posición.</summary>
    Task<IReadOnlyList<ClasificacionLigaFila>> ClasificacionAsync(int idPrueba, string grupo, CancellationToken ct);

    /// <summary>Un equipo (de cualquier liga, como el ASP) con su grupo y sus jugadores (también los borrados, como hoy).</summary>
    Task<(EquipoLigaFila? Equipo, IReadOnlyList<JugadorEquipoFila> Jugadores)> EquipoAsync(int idEquipo, CancellationToken ct);

    /// <summary>
    /// Ficha completa de un equipo (de cualquier liga, como el ASP), los límites de jugadores de su grupo y sus jugadores
    /// (también los borrados, como hoy).
    /// </summary>
    Task<(EquipoPrivadoFila? Equipo, int? NumJugMin, int? NumJugMax, IReadOnlyList<JugadorEquipoFila> Jugadores)> DatosEquipoAsync(int idEquipo, CancellationToken ct);

    /// <summary>Documentos adjuntos de la liga.</summary>
    Task<IReadOnlyList<DocumentoLigaFila>> DocumentosAsync(int idPrueba, CancellationToken ct);

    /// <summary>Equipos no borrados de un torneo cuyo club existe, por género e id, y sus jugadores no borrados.</summary>
    Task<(IReadOnlyList<EquipoTorneoFila> Equipos, IReadOnlyList<JugadorEquipoContactoFila> Jugadores)> EquiposTorneoAsync(int idPrueba, CancellationToken ct);
}
