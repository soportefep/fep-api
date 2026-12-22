using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Gestion;

namespace FEP.Application.Gestion;

/// <summary>Cómo ha ido una operación de la gestión de noticias (el controlador lo pasa a 200, 400, 403, 404, 409 o 503).</summary>
public enum EstadoGestion
{
    Correcto,
    NoValido,
    Prohibido,
    NoExiste,
    Conflicto,
    NoDisponible,
}

/// <summary>Resultado de una operación de la gestión de noticias, con el mensaje que se enseña si no ha ido bien.</summary>
public sealed record RespuestaGestion<T>(EstadoGestion Estado, T? Valor = default, string? Mensaje = null)
{
    public static RespuestaGestion<T> Bien(T valor) => new(EstadoGestion.Correcto, valor);

    public static RespuestaGestion<T> Mal(EstadoGestion estado, string mensaje) => new(estado, default, mensaje);
}

/// <summary>
/// Gestión de las noticias de la web (antes gestion/Noticias*.asp y el módulo noticias/api.asp del SFEP). Escribe en las
/// mismas tablas y con los mismos valores que el SFEP, para que la web actual siga pintando igual las noticias. La web
/// (<c>Site</c>) sale de la federación del usuario: 0 FEP, 13 CAN, 8 GAL.
/// </summary>
public sealed partial class NoticiasGestion(
    INoticiasGestionRepository repositorio,
    IBannerNoticias banner,
    IArchivosNoticias archivos,
    IUsuarioActual usuario,
    IReloj reloj,
    OpcionesGestionNoticias opciones,
    OpcionesContenidos contenidos)
{
    /// <summary>Formato de las fechas de noticia (hora de Madrid, como el SFEP).</summary>
    public const string FormatoFecha = "yyyy-MM-ddTHH:mm";

    private const string NoExisteNoticia = "Esa noticia no existe, está borrada o es de otra web.";

    /// <summary>URL pública de la carpeta de noticias.</summary>
    public string UrlArchivos => contenidos.UrlBase.TrimEnd('/') + "/" + contenidos.CarpetaNoticias.Trim('/') + "/";

    private sealed record Contexto(int Usuario, int Federacion, string Site)
    {
        public bool EsFep => Federacion == 0;
    }

    private Contexto? Quien()
    {
        var sub = usuario.Id ?? "";
        if (!sub.StartsWith("usuario:", StringComparison.Ordinal)
            || !int.TryParse(sub.AsSpan(8), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
            || usuario.IdFederacion is not { } federacion
            || WebsNoticias.DeFederacion(federacion) is not { } site)
        {
            return null;
        }
        return new Contexto(id, federacion, site);
    }

    private static RespuestaGestion<T> SinWeb<T>() =>
        RespuestaGestion<T>.Mal(EstadoGestion.Prohibido, "Tu federación no tiene web de noticias.");

    // ---------- Lectura ----------

    /// <summary>Noticias del año (o del último con noticias), destacadas y, en la FEP, el banner de la web nueva.</summary>
    public async Task<RespuestaGestion<ListadoNoticiasGestionDto>> ListadoAsync(int? anio, CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<ListadoNoticiasGestionDto>();
        }

        var anios = await repositorio.AniosAsync(q.Site, ct).ConfigureAwait(false);
        var elegido = anio is >= 2000 and <= 2100 ? anio.Value : anios.Count > 0 ? anios[0] : reloj.HoyMadrid.Year;
        var noticias = await repositorio.DelAnioAsync(q.Site, elegido, ct).ConfigureAwait(false);
        var destacadas = await repositorio.DestacadasAsync(q.Site, ct).ConfigureAwait(false);
        IReadOnlyList<NoticiaGestionFila> recientes = [];
        IReadOnlyList<int?>? posiciones = null;
        if (q.EsFep)
        {
            recientes = await repositorio.CandidatasBannerAsync(opciones.Fija, ct).ConfigureAwait(false);
            posiciones = await banner.LeerAsync(ct).ConfigureAwait(false) ?? [null, null, null];
        }

        return RespuestaGestion<ListadoNoticiasGestionDto>.Bien(new(
            elegido, anios, [.. noticias.Select(Fila)], [.. destacadas.Select(Fila)], [.. recientes.Select(Fila)], posiciones,
            q.Site, q.EsFep ? opciones.Fija : null, UrlArchivos));
    }

    /// <summary>Una noticia de su web para editarla.</summary>
    public async Task<RespuestaGestion<NoticiaGestionDto>> NoticiaAsync(int id, CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<NoticiaGestionDto>();
        }
        if (await repositorio.NoticiaAsync(id, q.Site, ct).ConfigureAwait(false) is not { } n)
        {
            return RespuestaGestion<NoticiaGestionDto>.Mal(EstadoGestion.NoExiste, NoExisteNoticia);
        }

        var docs = await repositorio.DocumentosAsync(id, ct).ConfigureAwait(false);
        var tipo = n.TipoNoticia ?? 0;
        return RespuestaGestion<NoticiaGestionDto>.Bien(new(
            n.IdNoticia, Fecha(n.Fecha), n.Titulo, n.Resumen, n.Foto?.Trim(), Url(n.Foto), n.Link, OrdenDe(n.Destacada, n.Orden),
            SiNo(n.Visible), tipo, n.Etiquetas, n.Torneo ?? 0, n.Apartado ?? 0, n.Microsite ?? 0, SiNo(n.MujerYPadel), SiNo(n.Adaptado),
            n.Cuerpo ?? "", tipo == 3 ? n.TorneoTexto?.Trim() : null, n.Hashtag?.Trim(),
            [.. docs.Select(d => new DocumentoNoticiaGestionDto(d.IdArchivo, d.Archivo, d.Link, d.Icono?.Trim(), UrlDocumento(d.Archivo)))]));
    }

    /// <summary>Desplegables del editor.</summary>
    public async Task<RespuestaGestion<CatalogosNoticiasDto>> CatalogosAsync(CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<CatalogosNoticiasDto>();
        }

        var desde = new DateTime(reloj.HoyMadrid.Year - 2, 1, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var torneos = await repositorio.TorneosAsync(q.Federacion, desde, ct).ConfigureAwait(false);
        var apartados = await repositorio.ApartadosAsync(q.Site, ct).ConfigureAwait(false);
        var microsites = q.EsFep ? await repositorio.MicrositesAsync(ct).ConfigureAwait(false) : [];
        var etiquetas = await repositorio.EtiquetasAsync(ct).ConfigureAwait(false);
        var hashtags = await repositorio.HashtagsAsync(q.Site, ct).ConfigureAwait(false);

        return RespuestaGestion<CatalogosNoticiasDto>.Bien(new(
            [.. torneos.Select(t => new OpcionGestionDto(
                t.IdPrueba.ToString(CultureInfo.InvariantCulture),
                t.Torneo?.Trim() ?? "",
                string.Join(", ", new[] { t.FechaInicio?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture), t.Ciudad?.Trim() }.Where(s => !string.IsNullOrEmpty(s))),
                t.FechaFin?.Year.ToString(CultureInfo.InvariantCulture)))],
            [.. apartados.Select(a => new OpcionGestionDto(a.Id.ToString(CultureInfo.InvariantCulture), a.Texto?.Trim() ?? ""))],
            [.. microsites.Select(m => new OpcionGestionDto(m.Id.ToString(CultureInfo.InvariantCulture), m.Texto?.Trim() ?? ""))],
            [.. etiquetas.Select(e => e.Trim()).Where(e => e.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)],
            [.. hashtags.Select(h => h.Trim()).Where(h => h.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)]));
    }

    // ---------- Escritura ----------

    /// <summary>Alta (<paramref name="id"/> 0) o modificación de una noticia.</summary>
    public async Task<RespuestaGestion<NoticiaGuardadaDto>> GuardarAsync(int id, GuardarNoticiaDto d, CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<NoticiaGuardadaDto>();
        }
        RespuestaGestion<NoticiaGuardadaDto> Mal(string m) => RespuestaGestion<NoticiaGuardadaDto>.Mal(EstadoGestion.NoValido, m);

        var titulo = d.Titulo?.Trim() ?? "";
        if (titulo.Length == 0)
        {
            return Mal("Falta el título.");
        }
        if (titulo.Length > 250)
        {
            return Mal("El título es demasiado largo (máximo 250 caracteres).");
        }
        var resumen = d.Resumen?.Trim() ?? "";
        if (resumen.Length > 1000)
        {
            return Mal("La entradilla es demasiado larga (máximo 1000 caracteres).");
        }
        if (!DateTime.TryParseExact(d.Fecha?.Trim(), [FormatoFecha, "yyyy-MM-ddTHH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
            || fecha.Year is < 2000 or > 2100)
        {
            return Mal("La fecha no es válida.");
        }
        if (d.Tipo is < 0 or > 5 || (d.Tipo == 5 && !q.EsFep))
        {
            return Mal("El destino del enlace no es válido.");
        }
        var cuerpo = d.Cuerpo ?? "";
        if (cuerpo.Length > 1_000_000)
        {
            return Mal("El texto es demasiado largo.");
        }
        if (!CuerpoAceptable(cuerpo))
        {
            return Mal("El texto lleva código que no se puede guardar. Quítalo desde «Ver el código HTML».");
        }
        var foto = d.Foto?.Trim() ?? "";
        if (foto.Length > 0 && !NombreFoto().IsMatch(foto))
        {
            return Mal("La foto de portada no es válida.");
        }

        var etiquetas = string.Join(",", (d.Etiquetas ?? []).Select(e => (e ?? "").Replace(",", " ", StringComparison.Ordinal).Trim())
            .Where(e => e.Length is > 0 and <= 50).Distinct(StringComparer.OrdinalIgnoreCase));
        if (etiquetas.Length > 500)
        {
            return Mal("Hay demasiadas temáticas.");
        }
        var hashtag = d.Hashtag?.Trim() ?? "";
        if (hashtag.Length > 50)
        {
            return Mal("El hashtag es demasiado largo (máximo 50 caracteres).");
        }

        // Destino: mismos valores que el SFEP (Link, Ventana, TextoLink y Plantilla según el tipo).
        int torneo = 0, apartado = 0, micro = 0, plantilla = 5;
        string link = "", ventana = "_parent", textoLink = "";
        var enlace = d.Enlace?.Trim() ?? "";
        switch (d.Tipo)
        {
            case 0:
                link = "#";
                plantilla = 0;
                break;
            case 1:
                // SFEP_Noticias.Link es nvarchar(255).
                if (enlace.Length > 255 || !UrlExterna().IsMatch(enlace))
                {
                    return Mal("La dirección de la otra web no es válida.");
                }
                (link, ventana, textoLink, plantilla) = (enlace, "_blank", "Ver la noticia", 4);
                break;
            case 2:
                (textoLink, plantilla) = ("Ver la noticia", 0);
                break;
            case 3:
                if (!int.TryParse(enlace, NumberStyles.None, CultureInfo.InvariantCulture, out torneo)
                    || !await repositorio.TorneoDeFederacionAsync(torneo, q.Federacion, ct).ConfigureAwait(false))
                {
                    return Mal("Elige el torneo.");
                }
                link = (q.EsFep ? "Prueba_UltimaHora.asp?IdTorneo=" : "Torneo_previo?Id=") + torneo.ToString(CultureInfo.InvariantCulture);
                textoLink = "Ver el torneo";
                break;
            case 4:
                if (!int.TryParse(enlace, NumberStyles.None, CultureInfo.InvariantCulture, out apartado)
                    || await repositorio.LinkApartadoAsync(apartado, q.Site, ct).ConfigureAwait(false) is not { } linkApartado)
                {
                    return Mal("Elige el apartado.");
                }
                (link, textoLink) = (linkApartado.Trim(), "Ver más");
                break;
            case 5:
                if (!int.TryParse(enlace, NumberStyles.None, CultureInfo.InvariantCulture, out micro)
                    || !await repositorio.MicrositeExisteAsync(micro, ct).ConfigureAwait(false))
                {
                    return Mal("Elige el microsite.");
                }
                (link, textoLink) = ("microsite.asp?id=" + micro.ToString(CultureInfo.InvariantCulture), "Ver el microsite");
                break;
        }

        var docs = new List<DocumentoAGuardar>();
        foreach (var doc in d.Docs ?? [])
        {
            var texto = (doc.Texto ?? "").Trim();
            if (texto.Length > 250)
            {
                texto = texto[..250];
            }
            if (doc.Id > 0)
            {
                docs.Add(new DocumentoAGuardar(doc.Id, "", texto, ""));
                continue;
            }
            var archivo = doc.Archivo?.Trim() ?? "";
            if (!NombreDocumento().IsMatch(archivo))
            {
                return Mal("Un documento no se ha subido bien. Quítalo y vuelve a añadirlo.");
            }
            docs.Add(new DocumentoAGuardar(0, archivo, texto.Length > 0 ? texto : archivo, IconoDe(archivo)));
        }

        var publicar = d.Visible;
        var (estado, nuevoId) = await repositorio.GuardarAsync(new NoticiaAGuardar(
            id, q.Site, q.Usuario, fecha,
            titulo.Replace("\"", "``", StringComparison.Ordinal), // como el SFEP: la web actual lo vuelve a cambiar por comillas
            resumen.Replace("\"", "``", StringComparison.Ordinal),
            cuerpo, foto, link, textoLink, ventana, plantilla, publicar, d.Tipo, etiquetas, torneo, apartado, micro, d.Myd, d.Adaptado,
            publicar ? Math.Max(0, d.Orden) : 0, hashtag, docs, reloj.AhoraMadrid.DateTime,
            d.Tipo == 2 ? (q.EsFep ? "noticia.asp?Idnoticia=" : "noticia?Idnoticia=") : null), ct).ConfigureAwait(false);

        return estado switch
        {
            EstadoEscrituraNoticia.Correcto => RespuestaGestion<NoticiaGuardadaDto>.Bien(new(nuevoId, publicar)),
            EstadoEscrituraNoticia.DocumentoAjeno => Mal("Un documento ya no está en la noticia. Recarga la página."),
            _ => RespuestaGestion<NoticiaGuardadaDto>.Mal(EstadoGestion.NoExiste, NoExisteNoticia),
        };
    }

    /// <summary>Publica u oculta desde el listado.</summary>
    public async Task<RespuestaGestion<NoticiaGuardadaDto>> CambiarVisibleAsync(int id, bool visible, CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<NoticiaGuardadaDto>();
        }
        return await repositorio.CambiarVisibleAsync(id, q.Site, visible, q.Usuario, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false) switch
        {
            EstadoEscrituraNoticia.Correcto => RespuestaGestion<NoticiaGuardadaDto>.Bien(new(id, visible)),
            EstadoEscrituraNoticia.Incompleta => RespuestaGestion<NoticiaGuardadaDto>.Mal(EstadoGestion.NoValido, "Complétala antes de publicarla: le falta el título o la foto."),
            _ => RespuestaGestion<NoticiaGuardadaDto>.Mal(EstadoGestion.NoExiste, NoExisteNoticia),
        };
    }

    /// <summary>Borrado lógico.</summary>
    public async Task<RespuestaGestion<bool>> EliminarAsync(int id, CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<bool>();
        }
        return await repositorio.EliminarAsync(id, q.Site, q.Usuario, reloj.AhoraMadrid.DateTime, ct).ConfigureAwait(false) == EstadoEscrituraNoticia.Correcto
            ? RespuestaGestion<bool>.Bien(true)
            : RespuestaGestion<bool>.Mal(EstadoGestion.NoExiste, "Esa noticia no existe, ya está borrada o es de otra web.");
    }

    /// <summary>Orden nuevo de todas las destacadas de la web actual.</summary>
    public async Task<RespuestaGestion<bool>> OrdenarAsync(OrdenNoticiasDto d, CancellationToken ct)
    {
        if (Quien() is not { } q)
        {
            return SinWeb<bool>();
        }
        var ids = d.Ids ?? [];
        // Cantabria (CAN) tiene más de 500 destacadas (comprobado en la BD real, 18/12/2026): el SFEP nunca las quita.
        if (ids.Count > 5000 || ids.Any(i => i <= 0) || ids.Distinct().Count() != ids.Count)
        {
            return RespuestaGestion<bool>.Mal(EstadoGestion.NoValido, "Orden no válido.");
        }
        return await repositorio.OrdenarAsync(q.Site, ids, ct).ConfigureAwait(false) == EstadoEscrituraNoticia.Correcto
            ? RespuestaGestion<bool>.Bien(true)
            : RespuestaGestion<bool>.Mal(EstadoGestion.Conflicto, "Las destacadas han cambiado mientras ordenabas. Recarga la página.");
    }

    /// <summary>Posiciones 2 a 4 del banner de la web nueva (solo FEP).</summary>
    public async Task<RespuestaGestion<BannerGuardadoDto>> GuardarBannerAsync(BannerNoticiasDto d, CancellationToken ct)
    {
        if (Quien() is not { EsFep: true } q)
        {
            return RespuestaGestion<BannerGuardadoDto>.Mal(EstadoGestion.Prohibido, "El banner principal solo existe en la web de la FEP.");
        }
        var pedidas = d.Ids ?? [];
        if (pedidas.Count > 3)
        {
            return RespuestaGestion<BannerGuardadoDto>.Mal(EstadoGestion.NoValido, "El banner tiene tres posiciones elegibles.");
        }
        var posiciones = new int?[3];
        for (var i = 0; i < pedidas.Count; i++)
        {
            if (pedidas[i] is not { } id)
            {
                continue;
            }
            if (id == opciones.Fija || !await repositorio.PublicadaConFotoAsync(id, ct).ConfigureAwait(false))
            {
                return RespuestaGestion<BannerGuardadoDto>.Mal(EstadoGestion.NoValido, "Esa noticia no puede ir en el banner: tiene que estar publicada y con foto.");
            }
            if (posiciones.Contains(id))
            {
                return RespuestaGestion<BannerGuardadoDto>.Mal(EstadoGestion.NoValido, "Una noticia no puede ir dos veces en el banner.");
            }
            posiciones[i] = id;
        }
        if (!await banner.GuardarAsync(posiciones, opciones.Fija, q.Usuario, reloj.AhoraUtc, ct).ConfigureAwait(false))
        {
            return RespuestaGestion<BannerGuardadoDto>.Mal(EstadoGestion.NoDisponible, "No se ha podido guardar el banner. Avisa a informática.");
        }
        return RespuestaGestion<BannerGuardadoDto>.Bien(new(posiciones));
    }

    /// <summary>
    /// Sube una foto (JPG o PNG) o un documento (PDF, Word, Excel o PowerPoint). Se comprueba por su contenido, no por el
    /// nombre, y se guarda siempre con un nombre nuevo que no pisa nada.
    /// </summary>
    public async Task<RespuestaGestion<ArchivoSubidoDto>> SubirAsync(string? tipo, string? nombreOriginal, byte[] contenido, CancellationToken ct)
    {
        if (Quien() is null)
        {
            return SinWeb<ArchivoSubidoDto>();
        }
        RespuestaGestion<ArchivoSubidoDto> Mal(string m) => RespuestaGestion<ArchivoSubidoDto>.Mal(EstadoGestion.NoValido, m);
        if (!archivos.Configurado)
        {
            return RespuestaGestion<ArchivoSubidoDto>.Mal(EstadoGestion.NoDisponible, "Ahora mismo no se pueden subir archivos. Avisa a informática.");
        }
        if (contenido.Length == 0)
        {
            return Mal("No ha llegado ningún archivo.");
        }
        if (contenido.Length > opciones.MaximoBytes)
        {
            return Mal($"El archivo es demasiado grande (máximo {opciones.MaximoBytes / 1024 / 1024} MB).");
        }

        string nombre;
        if (tipo == "imagen")
        {
            var ext = Empieza(contenido, 0xFF, 0xD8, 0xFF) ? ".jpg" : Empieza(contenido, 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A) ? ".png" : null;
            if (ext is null)
            {
                return Mal("Solo se admiten fotos JPG o PNG.");
            }
            nombre = reloj.HoyMadrid.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + "-" + Aleatorio(12) + ext;
        }
        else if (tipo == "documento")
        {
            var ext = Path.GetExtension(nombreOriginal ?? "").ToLowerInvariant();
            var bien = ext switch
            {
                ".pdf" => Empieza(contenido, 0x25, 0x50, 0x44, 0x46),
                ".docx" or ".xlsx" or ".pptx" => Empieza(contenido, 0x50, 0x4B, 0x03, 0x04),
                ".doc" or ".xls" or ".ppt" => Empieza(contenido, 0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1),
                _ => false,
            };
            if (!bien)
            {
                return Mal("Solo se admiten documentos PDF, Word, Excel o PowerPoint.");
            }
            var baseNombre = NoNombre().Replace(Path.GetFileNameWithoutExtension(nombreOriginal ?? ""), "-").Trim('-');
            if (baseNombre.Length == 0)
            {
                baseNombre = "documento";
            }
            nombre = (baseNombre.Length > 60 ? baseNombre[..60] : baseNombre) + "-" + Aleatorio(8) + ext;
        }
        else
        {
            return Mal("Tipo de archivo desconocido.");
        }

        return await archivos.GuardarAsync(nombre, contenido, ct).ConfigureAwait(false)
            ? RespuestaGestion<ArchivoSubidoDto>.Bien(new(nombre, UrlArchivos + nombre))
            : RespuestaGestion<ArchivoSubidoDto>.Mal(EstadoGestion.NoDisponible, "No se ha podido guardar el archivo en el servidor. Avisa a informática.");
    }

    // ---------- Reglas ----------

    /// <summary>
    /// El editor ya limpia el texto; aquí se rechaza lo que no debería llegar nunca: código, eventos, «javascript:»,
    /// imágenes sin subir (data: o blob:) e iframes que no sean vídeos de YouTube sin cookies. Las entidades se resuelven
    /// antes, para que «javascript&amp;#58;» no pase.
    /// </summary>
    public static bool CuerpoAceptable(string cuerpo)
    {
        var h = WebUtility.HtmlDecode(cuerpo);
        return !(EtiquetaProhibida().IsMatch(h) || Evento().IsMatch(h) || Esquema().IsMatch(h) || EstiloPeligroso().IsMatch(h)
            || OrigenLocal().IsMatch(h) || IframeAjeno().IsMatch(h) || Srcdoc().IsMatch(h));
    }

    /// <summary>Icono que usa la web actual según la extensión del documento.</summary>
    public static string IconoDe(string archivo) => Path.GetExtension(archivo).ToLowerInvariant() switch
    {
        ".pdf" => "pdf",
        ".doc" or ".docx" => "doc",
        ".xls" or ".xlsx" => "xls",
        ".ppt" or ".pptx" => "ppt",
        _ => "web",
    };

    /// <summary>
    /// Pone <paramref name="id"/> en la posición <paramref name="pos"/> (1…) de las destacadas <paramref name="otras"/> (sin
    /// ella, en su orden). Con 0 la deja fuera. Una posición mayor que la lista la pone al final.
    /// </summary>
    public static IReadOnlyList<int> Colocar(IReadOnlyList<int> otras, int id, int pos)
    {
        var l = otras.Where(o => o != id).ToList();
        if (pos > 0)
        {
            l.Insert(Math.Min(pos, l.Count + 1) - 1, id);
        }
        return l;
    }

    private NoticiaFilaGestionDto Fila(NoticiaGestionFila n) => new(
        n.IdNoticia, Fecha(n.Fecha), n.Titulo, Url(n.Foto) is { Length: > 0 } u ? u : null, SiNo(n.Visible), OrdenDe(n.Destacada, n.Orden), n.Etiquetas, n.Resumen);

    private string? Url(string? foto) => string.IsNullOrWhiteSpace(foto) ? null : UrlArchivos + foto.Trim();

    private string? UrlDocumento(string? archivo) =>
        string.IsNullOrWhiteSpace(archivo) ? null
        : archivo.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || archivo.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? archivo.Trim()
        : UrlArchivos + archivo.Trim();

    private static string? Fecha(DateTime? f) => f?.ToString(FormatoFecha, CultureInfo.InvariantCulture);

    private static bool SiNo(string? v) => string.Equals(v?.Trim(), "S", StringComparison.OrdinalIgnoreCase);

    private static int OrdenDe(string? destacada, int? orden) => SiNo(destacada) && orden is { } o ? o : 0;

    private static bool Empieza(byte[] b, params byte[] cabecera) => b.Length >= cabecera.Length && b.AsSpan(0, cabecera.Length).SequenceEqual(cabecera);

    private static string Aleatorio(int largo)
    {
        const string letras = "abcdefghijklmnopqrstuvwxyz0123456789";
        return string.Create(largo, 0, (s, _) =>
        {
            for (var i = 0; i < s.Length; i++)
            {
                s[i] = letras[RandomNumberGenerator.GetInt32(letras.Length)];
            }
        });
    }

    [GeneratedRegex(@"^[\w-]{1,80}\.(jpg|png)$", RegexOptions.CultureInvariant)]
    private static partial Regex NombreFoto();

    [GeneratedRegex(@"^[\w-]{1,120}\.(pdf|docx?|xlsx?|pptx?)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex NombreDocumento();

    [GeneratedRegex(@"[^A-Za-z0-9_-]+", RegexOptions.CultureInvariant)]
    private static partial Regex NoNombre();

    [GeneratedRegex(@"^https?://[^\s""'<>]+\.[^\s""'<>]+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex UrlExterna();

    [GeneratedRegex(@"<\s*/?\s*(script|style|object|embed|applet|form|input|button|textarea|select|option|base|meta|link|svg|math|frame|frameset|template|noscript)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EtiquetaProhibida();

    [GeneratedRegex(@"<[^>]*[\s/""']on[a-z]+\s*=", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Evento();

    [GeneratedRegex(@"(java|vb)script\s*:", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Esquema();

    [GeneratedRegex(@"<[^>]*style\s*=\s*[""'][^""']*(expression|url\s*\()", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EstiloPeligroso();

    [GeneratedRegex(@"\ssrc\s*=\s*[""']?\s*(data|blob):", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OrigenLocal();

    [GeneratedRegex(@"<iframe(?![^>]*\ssrc=""https://www\.youtube-nocookie\.com/embed/[\w-]{11}"")", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IframeAjeno();

    [GeneratedRegex(@"<iframe[^>]*\ssrcdoc", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Srcdoc();
}
