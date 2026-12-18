namespace FEP.Application.Gestion;

/// <summary>Noticia de <c>SFEP_Noticias</c> para los listados de la gestión.</summary>
public sealed record NoticiaGestionFila(
    int IdNoticia, DateTime? Fecha, string? Titulo, string? Foto, string? Visible, string? Destacada, int? Orden, string? Etiquetas, string? Resumen);

/// <summary>Noticia completa para editarla, con el nombre del torneo (si va a uno) y su primer hashtag.</summary>
public sealed record NoticiaEdicionFila(
    int IdNoticia, DateTime? Fecha, string? Titulo, string? Resumen, string? Foto, string? Link, string? Destacada, int? Orden,
    string? Visible, int? TipoNoticia, string? Etiquetas, int? Torneo, int? Apartado, int? Microsite, string? MujerYPadel,
    string? Adaptado, string? Cuerpo, string? TorneoTexto, string? Hashtag);

/// <summary>Documento de <c>SFEP_Noticias_Archivos</c> (<c>Link</c> es el texto que se ve).</summary>
public sealed record DocumentoNoticiaFila(int IdArchivo, string? Archivo, string? Link, string? Icono);

/// <summary>Torneo para el desplegable.</summary>
public sealed record TorneoCatalogoFila(int IdPrueba, string? Torneo, DateTime? FechaInicio, DateTime? FechaFin, string? Ciudad);

/// <summary>Opción de <c>SFEP_Web</c> o <c>SFEP_Microsites</c>.</summary>
public sealed record OpcionCatalogoFila(int Id, string? Texto);

/// <summary>Documento ya validado que se guarda con la noticia (<c>Id</c> 0 = nuevo).</summary>
public sealed record DocumentoAGuardar(int Id, string Archivo, string Texto, string Icono);

/// <summary>
/// Noticia ya validada, con los valores que pone el SFEP según el destino (<c>Link</c>, <c>TextoLink</c>, <c>Ventana</c>,
/// <c>Plantilla</c>). <c>Id</c> 0 = alta. En el tipo 2 el <c>Link</c> lo completa el repositorio con el número
/// (<see cref="LinkPropio"/>). <c>FotoNueva</c> vacía = conservar la que tenía. <c>Orden</c>: posición en las destacadas
/// (0 = quitarla).
/// </summary>
public sealed record NoticiaAGuardar(
    int Id, string Site, int Usuario, DateTime Fecha, string Titulo, string Resumen, string Cuerpo, string FotoNueva,
    string Link, string TextoLink, string Ventana, int Plantilla, bool Visible, int Tipo, string Etiquetas, int Torneo,
    int Apartado, int Microsite, bool Myd, bool Adaptado, int Orden, string Hashtag, IReadOnlyList<DocumentoAGuardar> Docs,
    DateTime Ahora, string? LinkPropio);

/// <summary>Qué ha pasado al cambiar una noticia.</summary>
public enum EstadoEscrituraNoticia
{
    Correcto,
    NoExiste,
    Incompleta,
    DocumentoAjeno,
    Conflicto,
}

/// <summary>
/// Noticias de la gestión sobre <c>SFEP_Noticias</c>, <c>SFEP_Noticias_Archivos</c>, <c>SFEP_Noticias_Hastag</c> y los
/// desplegables (<c>SFEP_Torneos</c>, <c>SFEP_Web</c>, <c>SFEP_Microsites</c>, <c>SFEP_Noticias_Etiquetas</c>). Todo con
/// parámetros y siempre filtrado por la web (<c>Site</c>) del usuario. Cada escritura es una transacción.
/// </summary>
public interface INoticiasGestionRepository
{
    Task<IReadOnlyList<int>> AniosAsync(string site, CancellationToken ct);

    Task<IReadOnlyList<NoticiaGestionFila>> DelAnioAsync(string site, int anio, CancellationToken ct);

    /// <summary>Destacadas de la web actual, por orden.</summary>
    Task<IReadOnlyList<NoticiaGestionFila>> DestacadasAsync(string site, CancellationToken ct);

    /// <summary>Las 40 más recientes de la FEP publicadas y con foto, más la fija.</summary>
    Task<IReadOnlyList<NoticiaGestionFila>> CandidatasBannerAsync(int fija, CancellationToken ct);

    Task<NoticiaEdicionFila?> NoticiaAsync(int id, string site, CancellationToken ct);

    Task<IReadOnlyList<DocumentoNoticiaFila>> DocumentosAsync(int id, CancellationToken ct);

    /// <summary>Torneos de la federación que terminan desde esa fecha.</summary>
    Task<IReadOnlyList<TorneoCatalogoFila>> TorneosAsync(int federacion, DateTime desde, CancellationToken ct);

    Task<IReadOnlyList<OpcionCatalogoFila>> ApartadosAsync(string site, CancellationToken ct);

    Task<IReadOnlyList<OpcionCatalogoFila>> MicrositesAsync(CancellationToken ct);

    Task<IReadOnlyList<string>> EtiquetasAsync(CancellationToken ct);

    /// <summary>Los 80 hashtags usados más recientemente.</summary>
    Task<IReadOnlyList<string>> HashtagsAsync(string site, CancellationToken ct);

    Task<bool> TorneoDeFederacionAsync(int idPrueba, int federacion, CancellationToken ct);

    /// <summary>El <c>Link</c> del apartado de esa web, o <c>null</c> si no existe.</summary>
    Task<string?> LinkApartadoAsync(int idApartado, string site, CancellationToken ct);

    Task<bool> MicrositeExisteAsync(int idMicrosite, CancellationToken ct);

    /// <summary>Alta o modificación con sus destacadas, hashtag y documentos. Devuelve el número de la noticia.</summary>
    Task<(EstadoEscrituraNoticia Estado, int Id)> GuardarAsync(NoticiaAGuardar noticia, CancellationToken ct);

    /// <summary>Publica u oculta. Al ocultarla la quita de las destacadas. <c>Incompleta</c>: sin título o sin foto.</summary>
    Task<EstadoEscrituraNoticia> CambiarVisibleAsync(int id, string site, bool visible, int usuario, DateTime ahora, CancellationToken ct);

    /// <summary>Borrado lógico, como el SFEP.</summary>
    Task<EstadoEscrituraNoticia> EliminarAsync(int id, string site, int usuario, DateTime ahora, CancellationToken ct);

    /// <summary>Numera las destacadas en ese orden. <c>Conflicto</c> si no son exactamente las que hay.</summary>
    Task<EstadoEscrituraNoticia> OrdenarAsync(string site, IReadOnlyList<int> ids, CancellationToken ct);

    /// <summary>Si es una noticia de la FEP publicada, no borrada y con foto (las únicas que pueden ir al banner).</summary>
    Task<bool> PublicadaConFotoAsync(int id, CancellationToken ct);
}

/// <summary>Banner de la web nueva: posiciones 2, 3 y 4 (la 1 es la fija). Se guarda fuera de la BD.</summary>
public interface IBannerNoticias
{
    Task<IReadOnlyList<int?>?> LeerAsync(CancellationToken ct);

    /// <summary><c>false</c> si no se ha podido escribir.</summary>
    Task<bool> GuardarAsync(IReadOnlyList<int?> posiciones, int fija, int usuario, DateTimeOffset cuando, CancellationToken ct);
}

/// <summary>Carpeta de fotos y documentos de las noticias (<c>refs/Noticias/</c> de la web).</summary>
public interface IArchivosNoticias
{
    /// <summary>Hay carpeta configurada.</summary>
    bool Configurado { get; }

    /// <summary>Guarda el archivo con ese nombre (nuevo, nunca pisa uno que exista). <c>false</c> si no se ha podido.</summary>
    Task<bool> GuardarAsync(string nombre, byte[] contenido, CancellationToken ct);
}

/// <summary>
/// Configuración de la gestión de noticias (sección <c>GestionNoticias</c>). Las rutas del servidor no van en el repositorio:
/// en desarrollo, user-secrets o una carpeta de pruebas; en el servidor, su <c>appsettings.Production.json</c>.
/// </summary>
public sealed record OpcionesGestionNoticias
{
    public const string Seccion = "GestionNoticias";

    /// <summary>Carpeta física donde se guardan fotos y documentos (la de <c>refs\Noticias\</c> de la web). Vacía = no se sube nada.</summary>
    public string? CarpetaArchivos { get; init; }

    /// <summary>Archivo JSON del banner de la web nueva. Vacío = no se guarda el banner.</summary>
    public string? ArchivoBanner { get; init; }

    /// <summary>Noticia fija en la posición 1 del banner (la de Qatar).</summary>
    public int Fija { get; init; } = 2976;

    /// <summary>Tamaño máximo de un archivo subido.</summary>
    public int MaximoBytes { get; init; } = 20 * 1024 * 1024;
}
