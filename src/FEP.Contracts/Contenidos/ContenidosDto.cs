namespace FEP.Contracts.Contenidos;

// Contenidos de la web (lote 1: portada). URLs absolutas y codificadas; fechas ISO 8601 en hora de Madrid; los campos
// «…Html» van saneados en el servidor (lista blanca) y el resto es texto plano.

/// <summary>Noticia destacada de la portada.</summary>
/// <param name="Id">Id de la noticia.</param>
/// <param name="Titulo">Titular (texto plano).</param>
/// <param name="Resumen">Entradilla (texto plano), si la tiene.</param>
/// <param name="Fecha">Fecha de la noticia.</param>
/// <param name="ImagenUrl">Miniatura.</param>
/// <param name="Enlace">Adónde lleva: la noticia, una web externa, un torneo…; <c>null</c> si es solo un titular.</param>
/// <param name="Ventana">Destino del enlace (<c>_blank</c>, <c>_parent</c>…).</param>
/// <param name="Orden">Posición en la portada.</param>
public sealed record NoticiaDestacadaDto(int Id, string Titulo, string? Resumen, DateTime? Fecha, string? ImagenUrl, string? Enlace, string? Ventana, int? Orden);

/// <summary>Banner de la web.</summary>
/// <param name="Tipo"><c>interes</c>, <c>destacado</c> o <c>evento</c>.</param>
/// <param name="Titulo">Título (texto plano).</param>
/// <param name="TextoHtml">Texto (HTML saneado), si lo tiene: en los eventos suele llevar fechas y sede.</param>
/// <param name="ImagenUrl">Imagen.</param>
/// <param name="Enlace">Enlace, si lo tiene.</param>
/// <param name="Ventana">Destino del enlace.</param>
/// <param name="Orden">Orden.</param>
public sealed record BannerDto(string Tipo, string Titulo, string? TextoHtml, string? ImagenUrl, string? Enlace, string? Ventana, int? Orden);

/// <summary>Aviso de la web.</summary>
/// <param name="Fecha">Fecha y hora del aviso.</param>
/// <param name="TextoHtml">Texto (HTML saneado).</param>
/// <param name="Enlace">Enlace, si lo tiene.</param>
/// <param name="Ventana">Destino del enlace.</param>
public sealed record AvisoDto(DateTime? Fecha, string? TextoHtml, string? Enlace, string? Ventana);

/// <summary>Patrocinador o colaborador de la FEP.</summary>
/// <param name="Nombre">Nombre (para el texto alternativo del logo).</param>
/// <param name="Tipo"><c>patrocinador</c> o <c>colaborador</c>.</param>
/// <param name="LogoUrl">Logo.</param>
/// <param name="Enlace">Su web.</param>
/// <param name="Orden">Orden.</param>
public sealed record PatrocinadorDto(string Nombre, string Tipo, string? LogoUrl, string? Enlace, int? Orden);

/// <summary>Foto de una galería.</summary>
/// <param name="IdGaleria">Galería a la que pertenece.</param>
/// <param name="Url">Imagen.</param>
/// <param name="Subtitulo">Pie de foto.</param>
/// <param name="FechaEvento">Fecha del evento de la galería.</param>
/// <param name="FechaModificacion">Fecha en que se subió o modificó la foto.</param>
public sealed record FotoDto(int IdGaleria, string? Url, string? Subtitulo, DateTime? FechaEvento, DateTime? FechaModificacion);

/// <summary>Opción del menú de la web (enlaces de la web antigua mientras no se migren sus páginas).</summary>
/// <param name="Id">Id de la opción.</param>
/// <param name="Texto">Texto.</param>
/// <param name="Enlace">Enlace absoluto, si lo tiene.</param>
/// <param name="Ventana">Destino del enlace.</param>
/// <param name="Icono">Icono, si lo tiene.</param>
/// <param name="Orden">Orden dentro de su nivel.</param>
/// <param name="Hijos">Opciones del segundo nivel.</param>
public sealed record OpcionMenuDto(int Id, string Texto, string? Enlace, string? Ventana, string? Icono, int? Orden, IReadOnlyList<OpcionMenuDto> Hijos);

/// <summary>Red social de la FEP.</summary>
/// <param name="Nombre">Nombre de la red.</param>
/// <param name="Url">Perfil de la FEP.</param>
/// <param name="Icono">Icono.</param>
/// <param name="Orden">Orden.</param>
public sealed record RedSocialDto(string Nombre, string? Url, string? Icono, int? Orden);

/// <summary>Todo lo que pinta la portada y el marco común de la web (cabecera, barra lateral y pie), en una llamada.</summary>
public sealed record PortadaDto(
    IReadOnlyList<NoticiaDestacadaDto> NoticiasDestacadas,
    IReadOnlyList<BannerDto> Eventos,
    IReadOnlyList<BannerDto> Destacados,
    IReadOnlyList<BannerDto> Interes,
    IReadOnlyList<AvisoDto> Avisos,
    IReadOnlyList<PatrocinadorDto> Patrocinadores,
    IReadOnlyList<FotoDto> FotosUltimas,
    IReadOnlyList<OpcionMenuDto> Menu,
    IReadOnlyList<RedSocialDto> RedesSociales);

/// <summary>Documento de una categoría de la web (estatutos, normativas, reglamentos…).</summary>
/// <param name="Titulo">Título (texto plano).</param>
/// <param name="Revision">Revisión o fecha tal como la escribe la FEP (texto).</param>
/// <param name="Url">Fichero.</param>
/// <param name="Tipo">Tipo de fichero indicado en la gestión (<c>pdf</c>…), si lo tiene.</param>
public sealed record DocumentoWebDto(string Titulo, string? Revision, string? Url, string? Tipo);

/// <summary>Documentos de una categoría.</summary>
/// <param name="Categoria">Categoría pedida.</param>
/// <param name="Elementos">Documentos, en el orden de la web.</param>
public sealed record DocumentosCategoriaDto(string Categoria, IReadOnlyList<DocumentoWebDto> Elementos);

/// <summary>Circular de la FEP.</summary>
/// <param name="Id">Id de la circular.</param>
/// <param name="Referencia">Referencia (p. ej. «CIRCULAR 18-2026-SG»).</param>
/// <param name="Asunto">Asunto (texto plano).</param>
/// <param name="Fecha">Fecha de la circular.</param>
/// <param name="Url">Su fichero (la web antigua enlazaba todas al mismo).</param>
public sealed record CircularDto(int Id, string Referencia, string? Asunto, DateTime? Fecha, string? Url);

/// <summary>Noticia en un listado.</summary>
/// <param name="Id">Id de la noticia.</param>
/// <param name="Titulo">Titular (texto plano).</param>
/// <param name="Resumen">Entradilla (texto plano).</param>
/// <param name="Fecha">Fecha de la noticia.</param>
/// <param name="ImagenUrl">Miniatura.</param>
/// <param name="Enlace">Adónde lleva (la noticia en la web antigua, una web externa…); <c>null</c> si es solo un titular.</param>
/// <param name="Externo">Si el enlace es a otra web (se abría en otra pestaña).</param>
/// <param name="Visitas">Visitas.</param>
/// <param name="Etiquetas">Temáticas.</param>
public sealed record NoticiaResumenDto(
    int Id, string Titulo, string? Resumen, DateTime? Fecha, string? ImagenUrl, string? Enlace, bool Externo, int Visitas, IReadOnlyList<string> Etiquetas);

/// <summary>Adjunto de una noticia.</summary>
/// <param name="Titulo">Texto del enlace.</param>
/// <param name="Url">Fichero o web.</param>
/// <param name="Tipo">Tipo indicado en la gestión (<c>pdf</c>, <c>web</c>, <c>you</c>…), si lo tiene.</param>
public sealed record AdjuntoNoticiaDto(string Titulo, string? Url, string? Tipo);

/// <summary>Noticia completa.</summary>
/// <param name="Id">Id de la noticia.</param>
/// <param name="Titulo">Titular (texto plano).</param>
/// <param name="Resumen">Entradilla (texto plano).</param>
/// <param name="CuerpoHtml">Cuerpo (HTML saneado).</param>
/// <param name="Fecha">Fecha de la noticia.</param>
/// <param name="FechaModificacion">Última modificación (la que enseñaba la web antigua).</param>
/// <param name="ImagenUrl">Miniatura (también para compartir en redes).</param>
/// <param name="ImagenCuerpoUrl">Imagen sobre el cuerpo, solo en la plantilla que la usa.</param>
/// <param name="Visitas">Visitas.</param>
/// <param name="Etiquetas">Temáticas.</param>
/// <param name="Adjuntos">Ficheros y enlaces adjuntos.</param>
/// <param name="Relacionadas">Hasta 6 noticias del mismo tema.</param>
public sealed record NoticiaDto(
    int Id, string Titulo, string? Resumen, string? CuerpoHtml, DateTime? Fecha, DateTime? FechaModificacion, string? ImagenUrl,
    string? ImagenCuerpoUrl, int Visitas, IReadOnlyList<string> Etiquetas, IReadOnlyList<AdjuntoNoticiaDto> Adjuntos,
    IReadOnlyList<NoticiaResumenDto> Relacionadas);
