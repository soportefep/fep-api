using FEP.Application.Comun;
using FEP.Contracts.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>
/// Casos de uso de torneos para la cara nueva. Origen: Listado_Torneos de la API antigua, con los datos sin alterar,
/// fechas ISO y paginado.
/// </summary>
public sealed class ConsultarTorneos(ICompeticionRepository repositorio, IReloj reloj, Contenidos.OpcionesContenidos opciones)
{
    /// <summary>Único valor admitido hoy en el filtro <c>inscripcion</c>.</summary>
    public const string InscripcionAbierta = "abierta";

    /// <summary>
    /// Cartel del torneo: el suyo (<c>FotoCartel</c>) si lo tiene; si no, la imagen del banner de eventos que enlaza a él,
    /// que es donde comunicación sube los carteles.
    /// </summary>
    private string? Cartel(int temporada, TorneoFila f)
    {
        if (ConsultarFichaTorneo.CartelUrl(temporada, f.FotoCartel) is { } propio)
        {
            return propio;
        }

        if (TextoONulo(f.CartelBanner) is not { } banner)
        {
            return null;
        }

        if (banner.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || banner.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return banner;
        }

        var ruta = string.Join('/', banner.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
        return opciones.UrlBase + opciones.CarpetaBannersEvento + ruta;
    }

    /// <summary>Grupos: por los datos del torneo (modalidad y nombre); si no salen, por su prueba del calendario.</summary>
    private static IReadOnlyList<string> Grupos(TorneoFila f) =>
        GruposCompeticion.DeTorneo(f.ModalidadTorneo, f.Torneo, f.Circuito) is { Count: > 0 } g ? g
        : f.CategoriaCalendario is null && f.TextoCategoriaCalendario is null ? []
        : GruposCompeticion.DeCategoria(f.CategoriaCalendario, f.TextoCategoriaCalendario);

    private static string? TextoONulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static DateOnly? Dia(DateTime? fecha) => fecha is { } f ? DateOnly.FromDateTime(f) : null;

    /// <summary>
    /// Torneos visibles de una federación y una temporada, por fin de inscripción (el más lejano primero).
    /// <paramref name="liga"/>: solo ligas, por equipos salvo que <paramref name="tipo"/> diga otra cosa (sin ella, se excluyen).
    /// <paramref name="inscripcion"/> = <c>abierta</c>: solo los que tienen el plazo de inscripción abierto ahora (hora de
    /// Madrid), y entonces el que cierra antes, primero.
    /// </summary>
    public async Task<Resultado<PaginaDto<TorneoResumenDto>>> TorneosAsync(
        int federacion, int temporada, string? modalidad, string? tipo, bool liga, int pagina, int limite, CancellationToken ct,
        string? inscripcion = null)
    {
        var soloAbiertas = false;
        if (TextoONulo(inscripcion) is { } i)
        {
            if (!string.Equals(i, InscripcionAbierta, StringComparison.OrdinalIgnoreCase))
            {
                return Resultado<PaginaDto<TorneoResumenDto>>.Invalido(nameof(inscripcion), $"Valor admitido: {InscripcionAbierta}.");
            }
            soloAbiertas = true;
        }

        if (federacion is < 0 or > 99)
        {
            return Resultado<PaginaDto<TorneoResumenDto>>.Invalido(nameof(federacion), "La federación debe estar entre 0 y 99.");
        }

        if (temporada is < 1990 or > 2100)
        {
            return Resultado<PaginaDto<TorneoResumenDto>>.Invalido(nameof(temporada), "La temporada debe estar entre 1990 y 2100.");
        }

        if (modalidad?.Length > 50 || tipo?.Length > 50)
        {
            return Resultado<PaginaDto<TorneoResumenDto>>.Invalido(nameof(modalidad), "La modalidad y el tipo no pueden superar 50 caracteres.");
        }

        if (pagina is < 1 or > 10_000 || limite is < 1 or > 100)
        {
            return Resultado<PaginaDto<TorneoResumenDto>>.Invalido(nameof(limite), "La página debe estar entre 1 y 10000 y el límite entre 1 y 100.");
        }

        var filtro = new FiltroTorneos(federacion, temporada, liga ? "S" : "N", TextoONulo(modalidad), TextoONulo(tipo) ?? (liga ? "EQUIPOS" : null));
        var filas = await repositorio.TorneosAsync(filtro, ct).ConfigureAwait(false);
        if (soloAbiertas)
        {
            // Los plazos de la BD están en hora de Madrid (sin zona), como los escribe la gestión.
            var ahora = reloj.AhoraMadrid.DateTime;
            filas = [.. filas.Where(f => f.FechaInscripcion > ahora).OrderBy(f => f.FechaInscripcion).ThenBy(f => f.IdPrueba)];
        }

        var items = filas.Skip((pagina - 1) * limite).Take(limite).Select(f => Resumen(temporada, f)).ToList();
        return Resultado<PaginaDto<TorneoResumenDto>>.Ok(new PaginaDto<TorneoResumenDto>(filas.Count, pagina, limite, items));
    }

    /// <summary>
    /// Histórico de los torneos de empresas de la FEP (antes Empresas.asp), de todos los años, del más reciente al más antiguo.
    /// Ya no se organizan, y el listado de cada temporada los deja fuera.
    /// </summary>
    public async Task<IReadOnlyList<TorneoResumenDto>> EmpresasAsync(CancellationToken ct) =>
        [.. (await repositorio.TorneosEmpresasAsync(ct).ConfigureAwait(false)).Select(f => Resumen(f.FechaInicio?.Year ?? 0, f))];

    /// <summary>Torneos del Programa Impulso (antes Impulso.asp), de todos los años, del más reciente al más antiguo.</summary>
    public async Task<IReadOnlyList<TorneoResumenDto>> ImpulsoAsync(CancellationToken ct) =>
        [.. (await repositorio.TorneosImpulsoAsync(ct).ConfigureAwait(false))
            .Select(f => Resumen(f.FechaInicio?.Year ?? 0, f) with { Enlace = EnlaceExterno(f.LinkCuadros) })];

    /// <summary>
    /// La gestión guarda la dirección sin «https://» (el ASP se lo pone delante); si ya lo lleva, vale igual. <c>null</c> si está
    /// vacía o no es una dirección web: entonces el torneo tiene su ficha en la FEP.
    /// </summary>
    internal static string? EnlaceExterno(string? link)
    {
        if (TextoONulo(link)?.Replace('\\', '/') is not { } l)
        {
            return null;
        }

        var url = l.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || l.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ? l : "https://" + l.TrimStart('/');
        return Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Host.Contains('.', StringComparison.Ordinal) && u.UserInfo.Length == 0 ? u.AbsoluteUri : null;
    }

    private TorneoResumenDto Resumen(int temporada, TorneoFila f) => new(
            // La gestión guarda algunos nombres con entidades HTML (emojis como «&#128104;»): se devuelven ya convertidos.
            f.IdPrueba, f.IdFederacion, System.Net.WebUtility.HtmlDecode(f.Torneo?.Trim() ?? string.Empty), Dia(f.FechaInicio), Dia(f.FechaFin), f.FechaInscripcion,
            TextoONulo(f.Club), TextoONulo(f.Ciudad), TextoONulo(f.ModalidadTorneo), TextoONulo(f.TipoTorneo),
            Cartel(temporada, f),
            Grupos(f), f.FinPreinscripcion);
}
