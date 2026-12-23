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
/// <param name="Nivel">1 principal, 2 patrocinador, 3 producto homologado; <c>null</c> si no se ha indicado (o la columna
/// <c>Nivel</c> aún no existe).</param>
public sealed record PatrocinadorFila(int IdPatrocinador, string? Nombre, string? Logo, string? Link, int? Orden, string? Tipo, int? Nivel = null);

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

/// <summary>Noticia del listado (<c>SFEP_Noticias</c>).</summary>
public sealed record NoticiaFila(
    int IdNoticia, DateTime? Fecha, string? Titulo, string? Resumen, string? Foto, string? Link, int? TipoNoticia, int? Visitas, string? Etiquetas);

/// <summary>Noticia completa (detalle).</summary>
public sealed record NoticiaDetalleFila(
    int IdNoticia, DateTime? Fecha, DateTime? FechaMod, string? Titulo, string? Resumen, string? Cuerpo, string? Foto, string? Foto1,
    int? Plantilla, int? Visitas, string? Etiquetas, bool Circuito = false);

/// <summary>Adjunto de una noticia: <c>Archivo</c> es el fichero (o una URL) y <c>Link</c> el texto visible.</summary>
public sealed record AdjuntoNoticiaFila(string? Archivo, string? Texto, string? Icono);

/// <summary>Sección de noticias de la web.</summary>
public enum SeccionNoticias
{
    /// <summary>Listado general (News.asp): sin las de pádel adaptado.</summary>
    General,

    /// <summary>Pádel adaptado.</summary>
    Adaptado,

    /// <summary>Mujer y Pádel (MyP_Noticias.asp).</summary>
    MujerYPadel,

    /// <summary>Las de la web del circuito de menores (Noticias.asp de circuitomenores.padelfederacion.es).</summary>
    Menores,
}

/// <summary>Filtros del listado de noticias (ya comprobados).</summary>
/// <param name="Palabras">Palabras a buscar: todas tienen que estar en el titular, la entradilla, el cuerpo o las temáticas.</param>
public sealed record FiltroNoticias(SeccionNoticias Seccion, int? Anio, int? Mes, string? Etiqueta, int Pagina, int Limite, IReadOnlyList<string>? Palabras = null);

/// <summary>Lote 3: noticias de la web de la FEP (News.asp, Noticia.asp, MyP_Noticias.asp).</summary>
public interface INoticiasRepository
{
    /// <summary>Una página de noticias visibles de la FEP de una sección, de la más reciente a la más antigua, y el total.</summary>
    Task<(int Total, IReadOnlyList<NoticiaFila> Pagina)> NoticiasAsync(FiltroNoticias filtro, CancellationToken ct);

    /// <summary>Años con noticias visibles de una sección (por defecto, el listado general), del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<int>> AniosAsync(CancellationToken ct, SeccionNoticias seccion = SeccionNoticias.General);

    /// <summary>Temáticas (etiquetas) que ofrece la gestión, por orden alfabético.</summary>
    Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct);

    /// <summary>
    /// Una noticia visible de la FEP o del circuito de menores, con sus adjuntos y hasta <paramref name="relacionadas"/> noticias del mismo hashtag
    /// (o del hashtag «1» si no tiene), sin ella; <c>null</c> si no existe o no se publica.
    /// </summary>
    Task<(NoticiaDetalleFila? Noticia, IReadOnlyList<AdjuntoNoticiaFila> Adjuntos, IReadOnlyList<NoticiaFila> Relacionadas)> NoticiaAsync(
        int id, int relacionadas, CancellationToken ct);
}

/// <summary>Galería multimedia de la FEP (<c>SFEP_Galeria_Multimedia</c>).</summary>
public sealed record GaleriaFila(
    int IdGaleria, string? Evento, DateTime? FechaEvento, string? Tipo, string? Categoria, string? Imagen, int? NumArchivos, int? Visitas, string? Dir);

/// <summary>Foto o vídeo de una galería.</summary>
public sealed record ElementoGaleriaFila(string? Archivo, string? Subtitulo, int? Orden);

/// <summary>Filtros de las galerías (ya comprobados).</summary>
public sealed record FiltroGalerias(int? Anio, string? Tipo, string? Categoria, int Pagina, int Limite);

/// <summary>Micrositio y su opción de menú.</summary>
public sealed record MicrositioFila(int IdMicrosite, string? Titulo, DateTime? Actualizado);

/// <summary>Opción del menú de un micrositio.</summary>
public sealed record OpcionMicrositioFila(int IdMenu, string? Titulo, string? Tipo, int? Orden);

/// <summary>Publicación de una opción de micrositio.</summary>
public sealed record PostMicrositioFila(string? Subtitulo, string? Html);

/// <summary>Archivo de una publicación de micrositio: <c>Texto</c> visible y <c>Link</c> = fichero o URL (al revés que en noticias).</summary>
public sealed record ArchivoMicrositioFila(string? Texto, string? Link, string? Icono);

/// <summary>Lote 4: galerías multimedia (Documentos_Multimedia*.asp) y micrositios (Microsite.asp).</summary>
public interface IMultimediaRepository
{
    /// <summary>Una página de galerías visibles de la FEP, de la más reciente a la más antigua, y el total.</summary>
    Task<(int Total, IReadOnlyList<GaleriaFila> Pagina)> GaleriasAsync(FiltroGalerias filtro, CancellationToken ct);

    /// <summary>Años con galerías visibles de la FEP, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<int>> AniosGaleriasAsync(CancellationToken ct);

    /// <summary>Una galería visible de la FEP y sus elementos visibles, por orden; <c>null</c> si no existe o no se publica.</summary>
    Task<(GaleriaFila? Galeria, IReadOnlyList<ElementoGaleriaFila> Elementos)> GaleriaAsync(int id, CancellationToken ct);

    /// <summary>Un micrositio visible y no borrado con sus opciones visibles, por orden; <c>null</c> si no se publica.</summary>
    Task<(MicrositioFila? Micrositio, IReadOnlyList<OpcionMicrositioFila> Opciones)> MicrositioAsync(int id, CancellationToken ct);

    /// <summary>La primera publicación visible de una opción y los archivos de las publicaciones de esa opción del micrositio.</summary>
    Task<(PostMicrositioFila? Post, IReadOnlyList<ArchivoMicrositioFila> Archivos)> PublicacionAsync(int idMicrositio, int idOpcion, CancellationToken ct);
}
