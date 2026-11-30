namespace FEP.Application.Contenidos;

/// <summary>Documento subido por una federación (<c>SFEP_Federaciones_Archivos</c>).</summary>
public sealed record DocumentoFederacionFila(string? Archivo, string? Descripcion, string? Calendario);

/// <summary>Noticia destacada de la portada.</summary>
public sealed record NoticiaDestacadaFila(int IdNoticia, DateTime? Fecha, string? Titulo, string? Resumen, string? Foto, string? Link, string? Ventana, int? Orden);

/// <summary>Banner de la web (<c>SFEP_Banners</c>).</summary>
public sealed record BannerFila(int IdBanner, string? Titulo, string? Texto, string? Imagen, string? Link, string? Ventana, int? Orden);

/// <summary>Aviso de la web.</summary>
public sealed record AvisoFila(int IdAviso, DateTime? Fecha, string? Texto, string? Link, string? Ventana);

/// <summary>Patrocinador o colaborador de la FEP.</summary>
public sealed record PatrocinadorFila(int IdPatrocinador, string? Nombre, string? Logo, string? Link, int? Orden, string? Tipo);

/// <summary>Foto de una galería con la fecha de su evento.</summary>
public sealed record FotoGaleriaFila(int IdGaleria, string? Archivo, string? Subtitulo, DateTime? FechaEvento, DateTime? FechaModificacion);

/// <summary>Opción del menú de la web (<c>Origen</c> = opción padre en el nivel 2).</summary>
public sealed record OpcionMenuFila(int IdOpcion, string? Texto, int? Orden, string? Link, string? Ventana, string? Icono, int? Nivel, int? Origen);

/// <summary>Red social de la cabecera.</summary>
public sealed record RedSocialFila(string? Nombre, string? Url, string? Icono, int? Orden);

/// <summary>Tipo de banner de la web.</summary>
public enum TipoBanner
{
    /// <summary>«Enlaces de interés» del pie.</summary>
    Interes,

    /// <summary>Bloques de la barra lateral.</summary>
    Destacado,

    /// <summary>«Eventos destacados e inscripciones abiertas» de la portada.</summary>
    Evento,
}

/// <summary>
/// Lectura de contenidos de la web (lote 1: portada) y de los documentos de las federaciones de la API antigua.
/// Origen: index.asp, include\Menus.inc, BarraLateral.inc, PiePagina.inc y API\Produccion\Documentos.asp
/// (docs/web-antigua/contenidos.md). Solo contenidos de la web de la FEP (Site/Portal «FEP», federación 0).
/// </summary>
public interface IContenidosRepository
{
    /// <summary>Documentos de una federación, como la API antigua: por <c>QuienMod</c> descendente (desempate por id).</summary>
    Task<IReadOnlyList<DocumentoFederacionFila>> DocumentosFederacionAsync(int federacion, CancellationToken ct);

    /// <summary>Noticias destacadas visibles de la FEP con orden distinto de 0, por orden.</summary>
    Task<IReadOnlyList<NoticiaDestacadaFila>> NoticiasDestacadasAsync(int limite, CancellationToken ct);

    /// <summary>Banners visibles de la FEP de un tipo, por orden.</summary>
    Task<IReadOnlyList<BannerFila>> BannersAsync(TipoBanner tipo, CancellationToken ct);

    /// <summary>Avisos visibles de la FEP (o de las dos webs), del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<AvisoFila>> AvisosAsync(CancellationToken ct);

    /// <summary>Patrocinadores y colaboradores visibles de la FEP, por orden.</summary>
    Task<IReadOnlyList<PatrocinadorFila>> PatrocinadoresAsync(CancellationToken ct);

    /// <summary>Últimas fotos visibles de galerías visibles de la FEP, por fecha de modificación.</summary>
    Task<IReadOnlyList<FotoGaleriaFila>> UltimasFotosAsync(int limite, CancellationToken ct);

    /// <summary>Opciones del menú de la web de la FEP (los dos niveles), por nivel y orden.</summary>
    Task<IReadOnlyList<OpcionMenuFila>> MenuAsync(CancellationToken ct);

    /// <summary>Redes sociales, por orden.</summary>
    Task<IReadOnlyList<RedSocialFila>> RedesSocialesAsync(CancellationToken ct);
}

/// <summary>Documento de una categoría de la web (<c>SFEP_Web_Apartados_Archivos</c>).</summary>
public sealed record DocumentoCategoriaFila(string? Texto, string? Archivo, string? Icono, string? Revision);

/// <summary>Circular de la FEP (<c>SFEP_Circulares</c>).</summary>
public sealed record CircularFila(int IdCircular, string? Nombre, string? Contenido, DateTime? Fecha, string? Linka);

/// <summary>Filtros de las circulares (ya comprobados).</summary>
public sealed record FiltroCirculares(int? Anio, int? Mes, string? Texto, int Pagina, int Limite);

/// <summary>Lote 2: documentos por categoría y circulares (Documentos_*.asp y Documentos_Circulares.asp).</summary>
public interface IDocumentosWebRepository
{
    /// <summary>
    /// Documentos de la FEP de una categoría (<c>Pagina</c>), por revisión descendente o por texto, como cada página del
    /// ASP (desempate por archivo).
    /// </summary>
    Task<IReadOnlyList<DocumentoCategoriaFila>> DocumentosAsync(string pagina, bool porRevision, CancellationToken ct);

    /// <summary>Una página de circulares visibles y no borradas, de la más reciente a la más antigua, y el total.</summary>
    Task<(int Total, IReadOnlyList<CircularFila> Pagina)> CircularesAsync(FiltroCirculares filtro, CancellationToken ct);

    /// <summary>Años con circulares visibles, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<int>> AniosCircularesAsync(CancellationToken ct);
}
