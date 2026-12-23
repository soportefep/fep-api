namespace FEP.Application.Competicion;

/// <summary>Datos de un torneo no borrado con su club (Datos_Torneo).</summary>
public sealed record TorneoDatosFila(
    int IdPrueba, int IdFederacion, int? Anio, string? Torneo, DateTime? FechaInicio, DateTime? FechaFin, string? Provincia,
    string? Ciudad, string? Visible, string? TipoTorneo, string? ModalidadTorneo, string? InfoAdicional, DateTime? FechaInscripcion,
    DateTime? FechaPreInscripcion, string? Club, string? Direccion, string? IdClub, string? Latitud, string? Longitud, string? Web,
    string? Liga, string? FotoCartel, string? PagoTpv, string? Wildcard, string? InfoInscripcion, string? TextoInfoObservaciones,
    string? TextoInfoImagen, string? TextoInfoSeguridad, int? NumCoach, string? Notificaciones = null, string? Circuito = null,
    string? Empresas = null, string? Preinscripcion = null, string? ClaseEquipos = null);

/// <summary>
/// Categoría de inscripción (del desglose o de las categorías de liga) con los nombres de sus comunidades y provincias
/// (NULL si el id es NULL, 0 o no existe).
/// </summary>
public sealed record CategoriaInscripcionFila(
    int? IdCat, string? Categoria, string? Genero, string? Renovado, decimal? Cuota, int? AnoMin, int? AnoMax,
    int? RankingIni, int? RankingFin, decimal? SunpadMin, decimal? SunpadMax,
    int? ResidenciaAutonomia, string? ResidenciaAutonomiaNombre, int? ClubAutonomia, string? ClubAutonomiaNombre,
    int? ResidenciaProvincia, string? ResidenciaProvinciaNombre, int? ClubProvincia, string? ClubProvinciaNombre,
    string? Comunitarios, string? Extranjeros, string? Residentes);

/// <summary>Juez de un torneo. El móvil solo lo usa la fachada Legacy (decisión pendiente); la cara nueva nunca.</summary>
public sealed record JuezFila(string? NombreCompleto, string? Movil, string? Tipo, int? IdJuez = null, bool Firmado = false);

/// <summary>Documento adjunto de un torneo.</summary>
public sealed record DocumentoTorneoFila(string? Archivo, string? Link);

/// <summary>Grupo (género, categoría) con cuadros, en el orden de <c>SFEP_Categorias</c>.</summary>
public sealed record GrupoCuadrosFila(string? Genero, string? Cat);

/// <summary>
/// Cuadro de un torneo con lo que necesita Datos_Torneo: nombre personalizado, si el «Final» de su nivel tiene nombre,
/// parejas, tamaño y la categoría de inscripción asociada.
/// </summary>
/// <param name="CatLigaInscripcion">CatLiga de la primera inscripción de su categoría y género (la de CatLiga mayor).</param>
/// <param name="CategoriaInscripcion">Categoría de esa misma inscripción.</param>
/// <param name="CategoriaLiga">Categoría de liga con el nivel asociado al del cuadro, si hay inscripciones en ella.</param>
public sealed record CuadroTorneoFila(
    string? Genero, string? Cat, int? Nivel, string? Cuadro, bool TieneNombre, string? Nombre, bool FinalTieneNombre,
    int NumParejas, int? Tamano, bool HayInscripciones, int? CatLigaInscripcion, string? CategoriaInscripcion, string? CategoriaLiga);

/// <summary>Partido con arbitraje activo: <c>Aleatorio</c> es la clave pública del marcador (ArbitrajeCtoFep.asp?Id=…).</summary>
/// <param name="IdPartido">Partido del cuadro (el <c>IdPartido</c> de los horarios), si se encuentra.</param>
/// <param name="Visible">El marcador está publicado.</param>
/// <param name="Video">Texto con el enlace de YouTube de la retransmisión del partido, si lo tiene.</param>
/// <param name="Horario">Día y hora del partido que guardó la gestión al crear el marcador.</param>
public sealed record MarcadorFila(int? IdPartido, string? Aleatorio, bool Visible = true, string? Video = null, DateTime? Horario = null);

/// <summary>Marcadores activos de un torneo y su vídeo (texto libre de la gestión: un enlace o el código de un iframe).</summary>
public sealed record DirectoTorneoFila(IReadOnlyList<MarcadorFila> Marcadores, string? VisibleVideo, string? Youtube);

/// <summary>Clasificatorio de menores de una federación que cuelga de otro torneo.</summary>
public sealed record ClasificatorioFila(
    int IdPrueba, int IdFederacion, string? Federacion, string? Torneo, DateTime? FechaInicio, DateTime? FechaFin, string? Ciudad);

/// <summary>Lectura de la ficha completa de un torneo (Datos_Torneo).</summary>
public interface IDatosTorneoRepository
{
    /// <summary>El torneo si no está borrado (visible o no, como el ASP).</summary>
    Task<TorneoDatosFila?> TorneoAsync(int idPrueba, CancellationToken ct);

    /// <summary>Si hay inscripciones no borradas del torneo en alguna categoría de liga.</summary>
    Task<bool> HayInscripcionesDeLigaAsync(int idPrueba, CancellationToken ct);

    /// <summary>Categorías visibles del desglose, en el orden de <c>SFEP_Categorias</c>.</summary>
    Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasDesgloseAsync(int idPrueba, CancellationToken ct);

    /// <summary>Categorías de liga con alguna inscripción no borrada del torneo (sin filtro de visible), por nombre.</summary>
    Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaInscritasAsync(int idPrueba, CancellationToken ct);

    /// <summary>Categorías de liga visibles y no borradas del torneo, por nombre.</summary>
    Task<IReadOnlyList<CategoriaInscripcionFila>> CategoriasLigaAsync(int idPrueba, CancellationToken ct);

    /// <summary>Jueces no borrados del torneo.</summary>
    Task<IReadOnlyList<JuezFila>> JuecesAsync(int idPrueba, CancellationToken ct);

    /// <summary>Documentos adjuntos del torneo.</summary>
    Task<IReadOnlyList<DocumentoTorneoFila>> DocumentosAsync(int idPrueba, CancellationToken ct);

    /// <summary>Grupos (género, categoría) con cuadros, y los cuadros de todos ellos en el orden de presentación.</summary>
    Task<(IReadOnlyList<GrupoCuadrosFila> Grupos, IReadOnlyList<CuadroTorneoFila> Cuadros)> CuadrosAsync(int idPrueba, CancellationToken ct);

    /// <summary>
    /// Primera fila del desglose de cada (género, tipo) del torneo con TODAS sus columnas (los flags <c>Ver…</c> que
    /// deciden qué cuadros se muestran), con los nombres de columna sin distinguir mayúsculas.
    /// </summary>
    Task<IReadOnlyDictionary<(string Genero, string Tipo), IReadOnlyDictionary<string, object?>>> DesglosesAsync(int idPrueba, CancellationToken ct);

    /// <summary>
    /// Marcadores on-line activos del torneo (<c>SFEP_Torneos_Arbitraje</c> visibles y no borrados, por partido, como la
    /// sección «Marcadores on-line» de Camp_Parejas/Camp_Equipos/Camp_Silla) y el vídeo que se guarda en la gestión
    /// (Torneos_Video.asp: <c>Youtube</c> y <c>VisibleVideo</c>).
    /// </summary>
    Task<DirectoTorneoFila> DirectoAsync(int idPrueba, CancellationToken ct) => Task.FromResult(new DirectoTorneoFila([], null, null));

    /// <summary>
    /// Clasificatorios visibles de las federaciones que cuelgan del torneo (<c>TorneoPadre</c>, el selector de
    /// Camp_Clasificatorio.asp) y sus torneos ligados (<c>TorneoLigado</c>, que esa página enseñaba debajo), por federación.
    /// </summary>
    Task<IReadOnlyList<ClasificatorioFila>> ClasificatoriosAsync(int idPrueba, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<ClasificatorioFila>>([]);
}
