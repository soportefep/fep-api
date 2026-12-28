using System.Globalization;
using System.Text.RegularExpressions;
using FEP.Application.Contenidos;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>
/// Ficha de un torneo para la cara nueva. Origen: Datos_Torneo de la API antigua, pero solo de torneos visibles, con los
/// textos sin alterar, coordenadas y cuotas numéricas, fechas ISO y los jueces SIN datos de contacto.
/// </summary>
public sealed partial class ConsultarFichaTorneo(IDatosTorneoRepository repositorio, IHtmlSeguro html, TimeProvider? reloj = null, OpcionesPagoInscripcion? pago = null,
    ICopaParejasRepository? copa = null)
{
    private const string UrlArchivos = "https://www.padelfederacion.es/Paginas/Torneos/";

    private static string? TextoONulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    /// <summary>URL del cartel de un torneo de ese año (<c>Paginas/Torneos/&lt;año&gt;/&lt;fichero&gt;</c>), o <c>null</c> si no tiene.</summary>
    internal static string? CartelUrl(int anio, string? fotoCartel) =>
        string.IsNullOrWhiteSpace(fotoCartel) ? null : UrlArchivos + anio + "/" + Uri.EscapeDataString(fotoCartel.Trim());

    /// <summary>Marcador en directo de la web actual (el mismo iframe de la sección «Marcadores on-line»).</summary>
    private const string UrlMarcador = "https://www.padelfederacion.es/ArbitrajeCtoFep.asp?Id=";

    /// <summary>
    /// Vídeo de YouTube a partir del texto de la gestión (un enlace watch, youtu.be, live, shorts o el código de un iframe
    /// embed): <c>https://www.youtube.com/watch?v=&lt;id&gt;</c>; <c>null</c> si no hay un vídeo de YouTube.
    /// </summary>
    internal static string? VideoYoutube(string? texto) =>
        string.IsNullOrWhiteSpace(texto) || VideoId().Match(texto) is not { Success: true } m ? null : "https://www.youtube.com/watch?v=" + m.Groups[1].Value;

    [GeneratedRegex(@"(?:youtube(?:-nocookie)?\.com/(?:embed/|watch\?(?:[^""'\s]*&)?v=|live/|shorts/|v/)|youtu\.be/)([A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])", RegexOptions.IgnoreCase)]
    private static partial Regex VideoId();

    private static DateOnly? Dia(DateTime? fecha) => fecha is { } f ? DateOnly.FromDateTime(f) : null;

    private static DateOnly HoyMadrid(TimeProvider reloj)
    {
        var zona = TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Madrid", out var z) ? z
            : TimeZoneInfo.TryFindSystemTimeZoneById("Romance Standard Time", out var w) ? w : TimeZoneInfo.Utc;
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), zona).DateTime);
    }

    private static decimal? Coordenada(string? texto) =>
        decimal.TryParse(TextoONulo(texto), NumberStyles.Float, CultureInfo.InvariantCulture, out var valor) && valor != 0 ? valor : null;

    /// <summary>La ficha, o <c>null</c> si el torneo no existe, está borrado o no es visible.</summary>
    public async Task<TorneoDetalleDto?> FichaAsync(int idTorneo, CancellationToken ct)
    {
        if (idTorneo < 1 || await repositorio.TorneoAsync(idTorneo, ct).ConfigureAwait(false) is not { } t || TextoONulo(t.Visible) != "S")
        {
            return null;
        }

        // Misma fuente de categorías que el ASP (desglose, categorías de liga con inscripciones o categorías de liga).
        var esLiga = TextoONulo(t.Liga) != "N";
        var liga = esLiga || await repositorio.HayInscripcionesDeLigaAsync(idTorneo, ct).ConfigureAwait(false);
        var categorias = esLiga ? await repositorio.CategoriasLigaAsync(idTorneo, ct).ConfigureAwait(false)
            : liga ? await repositorio.CategoriasLigaInscritasAsync(idTorneo, ct).ConfigureAwait(false)
            : await repositorio.CategoriasDesgloseAsync(idTorneo, ct).ConfigureAwait(false);
        var jueces = await repositorio.JuecesAsync(idTorneo, ct).ConfigureAwait(false);
        var documentos = await repositorio.DocumentosAsync(idTorneo, ct).ConfigureAwait(false);
        DirectoTorneoFila? directo;
        try
        {
            directo = await repositorio.DirectoAsync(idTorneo, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            directo = null;   // el directo es un extra: sin él, la ficha sale igual
        }

        IReadOnlyList<ClasificatorioFila> clasificatorios = [];
        if (t.IdFederacion == 0 && string.Equals(TextoONulo(t.ModalidadTorneo), "MENORES", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                clasificatorios = await repositorio.ClasificatoriosAsync(idTorneo, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                clasificatorios = [];   // como el directo: sin la lista, la ficha sale igual
            }
        }

        var hoy = HoyMadrid(reloj ?? TimeProvider.System);
        var enCurso = Dia(t.FechaFin) is not { } fin || fin >= hoy;

        var equipos = t.TipoTorneo?.Trim() == "EQUIPOS";
        var anio = t.Anio?.ToString(CultureInfo.InvariantCulture);
        // En una liga por equipos se cobra la cuota del desglose del torneo (Camp_Liga_TPV.asp y PagosEquiposRepository), no la
        // de la categoría de liga: se enseña la misma que se va a pagar.
        var cuotas = equipos && liga
            ? (await repositorio.CategoriasDesgloseAsync(idTorneo, ct).ConfigureAwait(false)).Where(d => d.Cuota is > 0)
                .GroupBy(d => Genero(d.Genero)).ToDictionary(g => g.Key, g => g.Max(d => d.Cuota))
            : [];
        var admitidas = categorias.Where(c => AltaInscripcionPareja.ConCuota(t.ModalidadTorneo, c.Categoria, c.Cuota, t.Circuito)).ToList();   // como el formulario: con cuota escrita
        var aqui = pago is not null && admitidas.Count > 0
            && AltaInscripcionPareja.SeInscribeAqui(pago, t.IdFederacion, t.TipoTorneo, t.ModalidadTorneo, t.Circuito, t.Liga, admitidas.Any(c => c.Cuota is > 0));
        var copaParejas = false;
        if (aqui && copa is not null)
        {
            try
            {
                copaParejas = await AltaInscripcionPareja.EsCopaAsync(copa, idTorneo, t.ModalidadTorneo, t.Circuito, ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                copaParejas = false;   // solo cambia un aviso de la ficha: el formulario lo vuelve a mirar
            }
        }

        return new TorneoDetalleDto(
            t.IdPrueba, t.IdFederacion, t.Torneo?.Trim() ?? string.Empty, Dia(t.FechaInicio), Dia(t.FechaFin),
            equipos ? t.FechaPreInscripcion : t.FechaInscripcion, equipos ? t.FechaInscripcion : null,
            TextoONulo(t.TipoTorneo), TextoONulo(t.ModalidadTorneo), TextoONulo(t.Ciudad),
            int.TryParse(t.Provincia, NumberStyles.Integer, CultureInfo.InvariantCulture, out var provincia) ? provincia : null,
            string.IsNullOrWhiteSpace(t.Club) ? null : new ClubTorneoDto(
                t.IdClub?.Trim() ?? string.Empty, t.Club.Trim(), TextoONulo(t.Direccion), TextoONulo(t.Web), Coordenada(t.Latitud), Coordenada(t.Longitud)),
            t.Anio is { } a ? CartelUrl(a, t.FotoCartel) : null,
            TextoONulo(t.PagoTpv) == "S", TextoONulo(t.Wildcard) == "S", t.NumCoach ?? 0,
            TextoONulo(t.InfoAdicional), TextoONulo(t.InfoInscripcion), TextoONulo(t.TextoInfoObservaciones),
            TextoONulo(t.TextoInfoImagen), TextoONulo(t.TextoInfoSeguridad),
            [.. categorias.Select(c => new CategoriaInscripcionDto(
                liga ? c.IdCat?.ToString(CultureInfo.InvariantCulture) ?? string.Empty : c.Categoria?.Trim() ?? string.Empty,
                c.Categoria?.Trim() ?? string.Empty, TextoONulo(c.Genero), cuotas.GetValueOrDefault(Genero(c.Genero)) ?? c.Cuota, c.AnoMin, c.AnoMax, c.RankingIni, c.RankingFin,
                c.SunpadMin, c.SunpadMax,
                c.ResidenciaAutonomia is 0 ? null : TextoONulo(c.ResidenciaAutonomiaNombre),
                c.ClubAutonomia is 0 ? null : TextoONulo(c.ClubAutonomiaNombre),
                c.ResidenciaProvincia is 0 ? null : TextoONulo(c.ResidenciaProvinciaNombre),
                c.ClubProvincia is 0 ? null : TextoONulo(c.ClubProvinciaNombre),
                TextoONulo(c.Comunitarios) != "N", TextoONulo(c.Extranjeros) != "N", TextoONulo(c.Residentes) != "N", TextoONulo(c.Renovado) == "S"))],
            [.. jueces.Select(j => new JuezTorneoDto(j.NombreCompleto?.Trim() ?? string.Empty, TextoONulo(j.Tipo), j.IdJuez, j.IdJuez is null ? null : j.Firmado))],
            [.. documentos.Where(d => !string.IsNullOrWhiteSpace(d.Archivo) && anio is not null).Select(d => new DocumentoTorneoDto(
                TextoONulo(d.Link) ?? d.Archivo!.Trim(), UrlArchivos + anio + "/" + Uri.EscapeDataString(d.Archivo!.Trim())))],
            TextoONulo(directo?.VisibleVideo) == "S" ? VideoYoutube(directo!.Youtube) : null,
            [.. (directo?.Marcadores ?? []).Where(m => m.Visible && !string.IsNullOrWhiteSpace(m.Aleatorio))
                .Select(m => new MarcadorTorneoDto(m.IdPartido is > 0 ? m.IdPartido : null, UrlMarcador + Uri.EscapeDataString(m.Aleatorio!.Trim()),
                    enCurso && (m.Horario is { } h ? DateOnly.FromDateTime(h) == hoy : Dia(t.FechaInicio) is not { } ini || ini <= hoy)))],
            [.. (directo?.Marcadores ?? []).Where(m => m.IdPartido is > 0)
                .Select(m => (m.IdPartido, Url: VideoYoutube(m.Video))).Where(v => v.Url is not null)
                .DistinctBy(v => v.IdPartido).Select(v => new VideoPartidoDto(v.IdPartido!.Value, v.Url!))],
            [.. (directo?.Marcadores ?? []).Select(m => m.IdPartido).OfType<int>().Where(id => id > 0).Distinct().Order()],
            html.Sanear(t.Notificaciones),
            aqui,
            TextoONulo(t.Empresas) == "S" && equipos && TextoONulo(t.ModalidadTorneo) != "MENORES",
            equipos ? TextoONulo(t.ClaseEquipos)?.ToUpperInvariant() : null,
            equipos && TextoONulo(t.Empresas) != "S" && string.Equals(TextoONulo(t.ClaseEquipos), "CLUBES", StringComparison.OrdinalIgnoreCase)
                ? PreinscripcionClub.Plazo(t.Preinscripcion, t.FechaPreInscripcion, t.FechaInscripcion) : null,
            equipos && TorneosCopa.Es(t.IdPrueba, t.Circuito),
            TextoONulo(t.Liga) == "S",
            !equipos && string.Equals(TextoONulo(t.Circuito), "INCLUSIVO", StringComparison.OrdinalIgnoreCase),
            [.. clasificatorios.Select(c => new ClasificatorioDto(
                c.IdPrueba, c.IdFederacion, TextoONulo(c.Federacion), c.Torneo?.Trim() ?? string.Empty, Dia(c.FechaInicio), Dia(c.FechaFin), TextoONulo(c.Ciudad)))],
            copaParejas,
            GruposCompeticion.DeTorneo(t.ModalidadTorneo, t.Torneo, t.Circuito));

        static string Genero(string? genero) => TextoONulo(genero)?.ToUpperInvariant() ?? string.Empty;
    }
}
