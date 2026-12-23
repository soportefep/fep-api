namespace FEP.Application.Competicion;

/// <summary>Prueba del calendario de una federación (<c>SFEP_Calendario</c>).</summary>
public sealed record CalendarioFila(DateTime FechaIni, DateTime? FechaFin, string? Campeonato, string? Sede, string? Categoria);

/// <summary>Torneo en un listado (<c>SFEP_Torneos</c> con el nombre de su club).</summary>
/// <param name="FotoCartel">Fichero del cartel (en <c>Paginas/Torneos/&lt;año&gt;/</c>). Solo en <c>TorneosAsync</c>.</param>
/// <param name="CategoriaCalendario">Categoría (clave) de la prueba del calendario enlazada al torneo
/// (<c>SFEP_Calendario.IdPrueba</c>), si la hay. Solo en <c>TorneosAsync</c>.</param>
/// <param name="TextoCategoriaCalendario">Texto largo de esa categoría.</param>
/// <param name="CartelBanner">Imagen del banner de eventos de la portada que enlaza a este torneo (<c>SFEP_Banners</c>,
/// tipo Evento, <c>Link</c> con <c>IdTorneo=&lt;id&gt;</c>): ahí es donde comunicación sube los carteles. Solo en <c>TorneosAsync</c>.</param>
/// <param name="Circuito">Circuito del torneo (<c>SILLA</c> en los de silla de ruedas). Solo en <c>TorneosAsync</c>.</param>
/// <param name="FinPreinscripcion"><c>FechaPreInscripcion</c> de los de equipos con <c>Preinscripcion = S</c>. Solo en <c>TorneosAsync</c>.</param>
/// <param name="LinkCuadros">Dirección, sin «https://», de la página del torneo en otra web. Solo en <c>TorneosImpulsoAsync</c>.</param>
public sealed record TorneoFila(
    int IdPrueba, int IdFederacion, string? Torneo, string? Club, DateTime? FechaInicio, DateTime? FechaFin,
    DateTime? FechaInscripcion, string? TipoTorneo, string? ModalidadTorneo, string? Ciudad,
    string? FotoCartel = null, string? CategoriaCalendario = null, string? TextoCategoriaCalendario = null,
    string? CartelBanner = null, string? Circuito = null, DateTime? FinPreinscripcion = null, string? LinkCuadros = null);

/// <summary>Filtro del listado de torneos visibles y no borrados (como Listado_Torneos).</summary>
/// <param name="Liga">«S» solo ligas; «N» el resto.</param>
/// <param name="Modalidad">Modalidad exacta, o <c>null</c> para todas.</param>
/// <param name="Tipo">Tipo de torneo exacto (PAREJAS, EQUIPOS…), o <c>null</c> para todos.</param>
public sealed record FiltroTorneos(int IdFederacion, int Anio, string Liga, string? Modalidad, string? Tipo);

/// <summary>Año de nacimiento de una ficha: <c>Vacia</c> si la fecha es «»; <c>Anio</c> nulo si es NULL o no se entiende.</summary>
public sealed record NacimientoFila(bool Vacia, int? Anio);

/// <summary>Categoría de un torneo (<c>SFEP_Torneos_Desglose</c>) con el año inicial de su categoría de menores.</summary>
public sealed record CategoriaTorneoFila(string? Tipo, string? Descripcion, int? AnoInicial);

/// <summary>
/// Lectura de competición (calendario, torneos y categorías). Origen: Calendario, Listado_Torneos, Categorias_Torneo y
/// TorneosFinalizadosJugador de la API antigua (docs/api-antigua/competicion.md).
/// </summary>
public interface ICompeticionRepository
{
    /// <summary>Si existe la federación.</summary>
    Task<bool> FederacionExisteAsync(int idFederacion, CancellationToken ct);

    /// <summary>
    /// Calendario visible de una federación y un año (con fecha de inicio), por fecha de inicio. <paramref name="categoria"/>
    /// se compara tal cual con la intercalación de la BD (la fachada la pasa ya en mayúsculas, como el ASP).
    /// </summary>
    Task<IReadOnlyList<CalendarioFila>> CalendarioAsync(int idFederacion, int anio, string? categoria, CancellationToken ct);

    /// <summary>Torneos visibles y no borrados, por fecha de fin de inscripción descendente.</summary>
    Task<IReadOnlyList<TorneoFila>> TorneosAsync(FiltroTorneos filtro, CancellationToken ct);

    /// <summary>Torneos de empresas de la FEP, visibles y no borrados, de todos los años, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<TorneoFila>> TorneosEmpresasAsync(CancellationToken ct);

    /// <summary>Torneos del Programa Impulso de la FEP, visibles y no borrados, de todos los años, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<TorneoFila>> TorneosImpulsoAsync(CancellationToken ct);

    /// <summary>
    /// Torneos de parejas visibles y no borrados de una federación o de la FEP (0) terminados antes de
    /// <paramref name="antesDe"/>, por fecha de fin descendente, paginados. Devuelve también el total.
    /// </summary>
    Task<(int Total, IReadOnlyList<TorneoFila> Filas)> FinalizadosAsync(int idFederacion, DateTime antesDe, int saltar, int limite, CancellationToken ct);

    /// <summary>Si existe el torneo y no está borrado.</summary>
    Task<bool> TorneoExisteAsync(int idPrueba, CancellationToken ct);

    /// <summary>Año de nacimiento de la ficha de una licencia, o <c>null</c> si no hay ficha.</summary>
    Task<NacimientoFila?> NacimientoAsync(int licencia, CancellationToken ct);

    /// <summary>
    /// Categorías de un torneo cuyo rango de años de nacimiento (<c>AnoMin</c>–<c>AnoMax</c>) incluye TODOS los años
    /// dados, por año inicial descendente (las absolutas, sin año, al final). Sin filtro de visible, borrado ni género.
    /// </summary>
    Task<IReadOnlyList<CategoriaTorneoFila>> CategoriasPorEdadAsync(int idPrueba, IReadOnlyCollection<int> anios, CancellationToken ct);

    /// <summary>Federación de la licencia de jugador del año más reciente, o <c>null</c> si no tiene.</summary>
    Task<int?> FederacionDeJugadorAsync(int licencia, CancellationToken ct);
}

/// <summary>Cuadro de la categoría ABSOLUTO de un torneo (Cat_Visibles), con lo que decide su descripción y visibilidad.</summary>
/// <param name="ConsolaNivel">La columna <c>Consola…</c> del desglose que corresponde a su nivel (1 = consolación espejo, no se muestra).</param>
/// <param name="TieneNombre">Hay nombre personalizado en <c>SFEP_Torneos_Cuadros_Nombres</c> (que puede ser NULL).</param>
public sealed record CuadroVisibleFila(
    string Genero, string? Categoria, string? Cuadro, int? Nivel, int? Cat2, int? ConsolaNivel, bool TieneNombre, string? Nombre);

/// <summary>Licencia de jugador más reciente de una persona con la provincia de su club y su ficha.</summary>
public sealed record JugadorLicenciaFila(int Federacion, int? ProvinciaClub, int? AnioNacimiento, string? Genero);

/// <summary>Estados de un torneo en CampeonatosJugador, en el orden en que salen.</summary>
public enum EstadoCampeonato
{
    Inscrito,
    Compitiendo,
    Abierto,
    EnJuego,
}

/// <summary>Torneo de un jugador (CampeonatosJugador) con su estado y, si está inscrito o compitiendo, su código.</summary>
public sealed record CampeonatoJugadorFila(
    EstadoCampeonato Estado, int IdPrueba, string? Torneo, string? Club, DateTime? FechaInicio, DateTime? FechaFin,
    DateTime? FechaInscripcion, string? Aleatorio);

/// <summary>Lectura de cuadros visibles y torneos de un jugador (Cat_Visibles y CampeonatosJugador).</summary>
public interface ICuadrosJugadorRepository
{
    /// <summary><c>VerCuadros</c> del torneo (sin filtro de borrado ni visible), o <c>(false, null)</c> si no existe.</summary>
    Task<(bool Existe, string? VerCuadros)> VerCuadrosTorneoAsync(int idPrueba, CancellationToken ct);

    /// <summary><c>VerCuadros</c> de la primera fila del desglose de cada género (M, F, X) que tenga alguna.</summary>
    Task<IReadOnlyDictionary<string, string?>> VerCuadrosPorGeneroAsync(int idPrueba, CancellationToken ct);

    /// <summary>Cuadros de la categoría ABSOLUTO de los tres géneros, por género y por el orden de presentación.</summary>
    Task<IReadOnlyList<CuadroVisibleFila>> CuadrosAbsolutoAsync(int idPrueba, CancellationToken ct);

    /// <summary>Si hay ficha con esa licencia.</summary>
    Task<bool> FichaExisteAsync(int licencia, CancellationToken ct);

    /// <summary>Licencia de jugador más reciente (con club existente), o <c>null</c>.</summary>
    Task<JugadorLicenciaFila?> JugadorAsync(int licencia, CancellationToken ct);

    /// <summary>
    /// Torneos del jugador en el orden del ASP: inscrito, compitiendo, abiertos de su provincia, de otras provincias de
    /// su federación y nacionales (solo aquellos con alguna categoría de su edad y género), y en juego.
    /// </summary>
    Task<IReadOnlyList<CampeonatoJugadorFila>> CampeonatosAsync(int licencia, JugadorLicenciaFila jugador, DateTime ahora, CancellationToken ct);
}
