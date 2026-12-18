namespace FEP.Contracts.Gestion;

/// <summary>
/// Noticia en los listados de la gestión. <c>Fecha</c>: «yyyy-MM-ddTHH:mm», hora de Madrid. <c>Orden</c>: posición en las
/// destacadas de la web actual (0 = no destacada). <c>Img</c>: URL de la foto de portada, si tiene.
/// </summary>
public sealed record NoticiaFilaGestionDto(
    int Id, string? Fecha, string? Titulo, string? Img, bool Visible, int Orden, string? Etiquetas, string? Resumen);

/// <summary>
/// Pantalla principal de noticias: las del año, las destacadas de la web actual y, solo en la FEP, las candidatas al
/// banner de la web nueva (<c>Recientes</c>), sus posiciones 2 a 4 (<c>Banner</c>) y la noticia fija (<c>Fija</c>).
/// </summary>
public sealed record ListadoNoticiasGestionDto(
    int Anio,
    IReadOnlyList<int> Anios,
    IReadOnlyList<NoticiaFilaGestionDto> Noticias,
    IReadOnlyList<NoticiaFilaGestionDto> Destacadas,
    IReadOnlyList<NoticiaFilaGestionDto> Recientes,
    IReadOnlyList<int?>? Banner,
    string Site,
    int? Fija,
    string UrlArchivos);

/// <summary>Documento adjunto de una noticia (<c>SFEP_Noticias_Archivos</c>): <c>Texto</c> es lo que se ve en la web.</summary>
public sealed record DocumentoNoticiaGestionDto(int Id, string? Archivo, string? Texto, string? Icono, string? Url);

/// <summary>
/// Noticia completa para editarla. <c>Tipo</c>: destino del enlace como el SFEP (0 sin enlace, 1 otra web, 2 la propia
/// noticia, 3 torneo, 4 apartado, 5 microsite). <c>Torneo</c>, <c>Apartado</c> y <c>Microsite</c>: 0 si no hay.
/// </summary>
public sealed record NoticiaGestionDto(
    int Id, string? Fecha, string? Titulo, string? Resumen, string? Foto, string? Img, string? Link, int Orden, bool Visible,
    int Tipo, string? Etiquetas, int Torneo, int Apartado, int Microsite, bool Myd, bool Adaptado, string? Cuerpo,
    string? TorneoTexto, string? Hashtag, IReadOnlyList<DocumentoNoticiaGestionDto> Docs);

/// <summary>Opción de un desplegable: valor, texto y, en los torneos, fecha y ciudad (<c>S</c>) y año (<c>G</c>).</summary>
public sealed record OpcionGestionDto(string V, string T, string? S = null, string? G = null);

/// <summary>Desplegables del editor: torneos de los dos últimos años, apartados, microsites (solo FEP), temáticas y hashtags.</summary>
public sealed record CatalogosNoticiasDto(
    IReadOnlyList<OpcionGestionDto> Torneos,
    IReadOnlyList<OpcionGestionDto> Apartados,
    IReadOnlyList<OpcionGestionDto> Microsites,
    IReadOnlyList<string> Etiquetas,
    IReadOnlyList<string> Hashtags);

/// <summary>Documento al guardar: <c>Id</c> 0 si es nuevo (ya subido con <c>/archivos</c>); si no, solo cambia el texto.</summary>
public sealed record DocumentoGuardarDto(int Id, string? Archivo, string? Texto);

/// <summary>
/// Alta o modificación de una noticia. <c>Enlace</c>: URL (tipo 1) o número de torneo, apartado o microsite (3, 4, 5).
/// <c>Foto</c>: el nombre devuelto por <c>/archivos</c> si hay portada nueva; vacío para dejar la que tenía.
/// <c>Orden</c>: posición en las destacadas de la web actual (0 = no destacada; sin publicar no cuenta).
/// La lista <c>Docs</c> es la buena: los documentos que no vengan se quitan de la noticia.
/// </summary>
public sealed record GuardarNoticiaDto(
    string? Titulo, string? Resumen, string? Fecha, int Tipo, string? Enlace, string? Cuerpo, string? Foto, bool Visible, int Orden,
    IReadOnlyList<string>? Etiquetas, string? Hashtag, bool Myd, bool Adaptado, IReadOnlyList<DocumentoGuardarDto>? Docs);

/// <summary>Noticia guardada: su número y si ha quedado publicada.</summary>
public sealed record NoticiaGuardadaDto(int Id, bool Visible);

/// <summary>Publicar u ocultar desde el listado.</summary>
public sealed record VisibleNoticiaDto(bool Visible);

/// <summary>Orden nuevo de todas las destacadas de la web actual.</summary>
public sealed record OrdenNoticiasDto(IReadOnlyList<int>? Ids);

/// <summary>Posiciones 2, 3 y 4 del banner de la web nueva (<c>null</c> = la saca sola la web, por fecha).</summary>
public sealed record BannerNoticiasDto(IReadOnlyList<int?>? Ids);

/// <summary>Banner guardado.</summary>
public sealed record BannerGuardadoDto(IReadOnlyList<int?> Banner);

/// <summary>Archivo subido: el nombre con el que se guarda y su URL pública.</summary>
public sealed record ArchivoSubidoDto(string Archivo, string Url);
