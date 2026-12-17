using FEP.Application.Comun;
using FEP.Contracts.Comun;
using FEP.Contracts.Rankings;

namespace FEP.Application.Rankings;

/// <summary>
/// Casos de uso de rankings para la cara nueva. Origen: RankingFed, CategoriasRanking, RankingFinal, RankingTorneo y
/// RankingHistorial de la API antigua, con los datos sin alterar, números como números y sin el DNI.
/// </summary>
public sealed class ConsultarRankings(IRankingsRepository repositorio)
{
    private static ErrorValidacion? Validar(int federacion, int tipo) =>
        federacion is < 0 or > 99 ? new(nameof(federacion), "La federación debe estar entre 0 y 99.")
        : tipo < 1 ? new(nameof(tipo), "El ranking debe ser mayor que 0.")
        : null;

    private static Resultado<T> Error<T>(ErrorValidacion e) => Resultado<T>.Invalido(e.Campo, e.Mensaje);

    private static string Texto(string? valor) => valor?.Trim() ?? string.Empty;

    private static string? TextoONulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static RankingDto Ranking(RankingTipoFila t) =>
        new(t.IdFederacion, t.TipoRanking, Texto(t.Ranking), TextoONulo(t.Modalidad), TextoONulo(t.Genero), TextoONulo(t.Categoria),
            t.FechaAct is { } f ? DateOnly.FromDateTime(f) : null, t.Jugadores, t.Pruebas, UrlPdf(t.ArchivoPdf), t.TorneosAverage is > 0 ? t.TorneosAverage : null);

    /// <summary>Carpeta de los PDF de los rankings en la web actual (<c>refs/docs/</c>, como Ranking_Absoluto.asp).</summary>
    internal const string UrlDocumentos = "https://www.padelfederacion.es/refs/docs/";

    private static string? UrlPdf(string? archivo) =>
        TextoONulo(archivo) is not { } a ? null
        : a.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || a.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? a
        : UrlDocumentos + string.Join('/', a.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));

    /// <summary>Rankings visibles de una federación.</summary>
    public async Task<Resultado<IReadOnlyList<RankingDto>>> RankingsAsync(int federacion, CancellationToken ct)
    {
        if (Validar(federacion, 1) is { } error)
        {
            return Error<IReadOnlyList<RankingDto>>(error);
        }

        var tipos = await repositorio.TiposAsync(federacion, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<RankingDto>>.Ok([.. tipos.Select(Ranking)]);
    }

    /// <summary>Rankings en los que aparece un jugador.</summary>
    public async Task<Resultado<IReadOnlyList<RankingDto>>> RankingsDeJugadorAsync(int licencia, CancellationToken ct)
    {
        if (licencia < 1)
        {
            return Resultado<IReadOnlyList<RankingDto>>.Invalido(nameof(licencia), "La licencia debe ser mayor que 0.");
        }

        var tipos = await repositorio.TiposDeJugadorAsync(licencia, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<RankingDto>>.Ok([.. tipos.Select(Ranking)]);
    }

    /// <summary>
    /// Clasificación paginada, opcionalmente de una provincia (con la posición dentro de la provincia).
    /// Buscador del ranking (CargarRnkAbsNombre y CargarRnkAbs?id= de la web actual): con <paramref name="texto"/>, solo los
    /// jugadores cuyo nombre contiene todas sus palabras (sin distinguir mayúsculas ni tildes); con
    /// <paramref name="licencia"/>, solo ese jugador. Cada uno conserva su puesto real.
    /// </summary>
    public async Task<Resultado<PaginaDto<PuestoRankingDto>>> ClasificacionAsync(
        int federacion, int tipo, int? provincia, int pagina, int limite, CancellationToken ct, string? texto = null, int? licencia = null)
    {
        if (Validar(federacion, tipo) is { } error)
        {
            return Error<PaginaDto<PuestoRankingDto>>(error);
        }

        var palabras = (texto ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(TextoBusqueda.Normalizar).ToList();
        if (texto is not null && (palabras.Sum(p => p.Length) < 3 || palabras.Count > 5))
        {
            return Resultado<PaginaDto<PuestoRankingDto>>.Invalido(nameof(texto), "Escribe entre 3 letras y 5 palabras del nombre.");
        }

        if (licencia is < 1)
        {
            return Resultado<PaginaDto<PuestoRankingDto>>.Invalido(nameof(licencia), "La licencia debe ser mayor que 0.");
        }

        if (provincia is < 1 or > 99)
        {
            return Resultado<PaginaDto<PuestoRankingDto>>.Invalido(nameof(provincia), "La provincia debe estar entre 1 y 99.");
        }

        if (pagina is < 1 or > 10_000)
        {
            return Resultado<PaginaDto<PuestoRankingDto>>.Invalido(nameof(pagina), "La página debe estar entre 1 y 10000.");
        }

        if (limite is < 1 or > 200)
        {
            return Resultado<PaginaDto<PuestoRankingDto>>.Invalido(nameof(limite), "El límite debe estar entre 1 y 200.");
        }

        var (club, ficha) = ReglasRankings.FiltroProvincia(federacion, provincia);
        var puestos = await repositorio.ClasificacionAsync(federacion, ReglasRankings.Tipos(federacion, tipo), club, ficha, ct)
            .ConfigureAwait(false);
        var (ordenados, posiciones) = ReglasRankings.Ordenar(puestos, provincial: provincia is not null);

        var todos = ordenados
            .Select((p, i) => new PuestoRankingDto(
                posiciones[i], p.NumLicencia, Texto(p.NombreCompleto), p.TorneosJugador, p.PuntosTotal, p.Torneos, p.Puntos, p.Sube, p.JornadasPuesto,
                FotosJugador.De(p.NumLicencia, p.Foto)))
            .Where(p => licencia is null || p.Licencia == licencia)
            .Where(p => palabras.Count == 0 || palabras.TrueForAll(TextoBusqueda.Normalizar(p.Jugador).Contains))
            .ToList();
        var items = todos.Skip((pagina - 1) * limite).Take(limite).ToList();
        return Resultado<PaginaDto<PuestoRankingDto>>.Ok(new PaginaDto<PuestoRankingDto>(todos.Count, pagina, limite, items));
    }

    /// <summary>
    /// Buscador de jugador en todos los rankings visibles de una federación a la vez (el de la portada de la web): por
    /// nombre (<paramref name="texto"/>, todas sus palabras, sin distinguir mayúsculas ni tildes) o por
    /// <paramref name="licencia"/>. Lee todas las clasificaciones en UNA consulta (antes la web hacía una por ranking, 34 a
    /// la vez en la FEP) y cada jugador conserva su puesto real en cada ranking. Solo salen los rankings con resultados,
    /// en el orden de la lista de rankings; un ranking repetido en la BD sale una vez.
    /// </summary>
    public async Task<Resultado<IReadOnlyList<BusquedaRankingDto>>> BuscarAsync(
        int federacion, string? texto, int? licencia, int limite, CancellationToken ct)
    {
        if (Validar(federacion, 1) is { } error)
        {
            return Error<IReadOnlyList<BusquedaRankingDto>>(error);
        }

        var palabras = (texto ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(TextoBusqueda.Normalizar).ToList();
        if (licencia is null && (palabras.Sum(p => p.Length) < 3 || palabras.Count > 5))
        {
            return Resultado<IReadOnlyList<BusquedaRankingDto>>.Invalido(nameof(texto), "Escribe entre 3 letras y 5 palabras del nombre, o la licencia.");
        }

        if (licencia is < 1)
        {
            return Resultado<IReadOnlyList<BusquedaRankingDto>>.Invalido(nameof(licencia), "La licencia debe ser mayor que 0.");
        }

        if (limite is < 1 or > 200)
        {
            return Resultado<IReadOnlyList<BusquedaRankingDto>>.Invalido(nameof(limite), "El límite debe estar entre 1 y 200.");
        }

        var rankings = (await repositorio.TiposAsync(federacion, ct).ConfigureAwait(false))
            .DistinctBy(t => t.TipoRanking).ToList();
        if (rankings.Count == 0)
        {
            return Resultado<IReadOnlyList<BusquedaRankingDto>>.Ok([]);
        }

        var tiposDe = rankings.ToDictionary(r => r.TipoRanking, r => ReglasRankings.Tipos(federacion, r.TipoRanking));
        var todos = await repositorio.ClasificacionAsync(federacion, [.. tiposDe.Values.SelectMany(t => t).Distinct()], null, null, ct)
            .ConfigureAwait(false);

        var resultado = new List<BusquedaRankingDto>();
        foreach (var r in rankings)
        {
            var suyos = tiposDe[r.TipoRanking];
            var (ordenados, posiciones) = ReglasRankings.Ordenar([.. todos.Where(p => suyos.Contains(p.TipoRanking))], provincial: false);
            var encontrados = ordenados
                .Select((p, i) => (p, i))
                .Where(x => licencia is { } l ? x.p.NumLicencia == l
                    : palabras.TrueForAll(TextoBusqueda.Normalizar(Texto(x.p.NombreCompleto)).Contains))
                .Select(x => new PuestoRankingDto(
                    posiciones[x.i], x.p.NumLicencia, Texto(x.p.NombreCompleto), x.p.TorneosJugador, x.p.PuntosTotal, x.p.Torneos, x.p.Puntos,
                    x.p.Sube, x.p.JornadasPuesto, FotosJugador.De(x.p.NumLicencia, x.p.Foto)))
                .ToList();
            if (encontrados.Count > 0)
            {
                resultado.Add(new BusquedaRankingDto(Ranking(r), encontrados.Count, [.. encontrados.Take(limite)]));
            }
        }

        return Resultado<IReadOnlyList<BusquedaRankingDto>>.Ok(resultado);
    }

    /// <summary>Puesto de un jugador en una clasificación completa; <c>null</c> si no aparece (lo usa el asistente).</summary>
    public async Task<Resultado<PuestoRankingDto?>> PuestoAsync(int federacion, int tipo, int licencia, CancellationToken ct)
    {
        if (Validar(federacion, tipo) is { } error)
        {
            return Error<PuestoRankingDto?>(error);
        }

        if (licencia < 1)
        {
            return Resultado<PuestoRankingDto?>.Invalido(nameof(licencia), "La licencia debe ser mayor que 0.");
        }

        var (club, ficha) = ReglasRankings.FiltroProvincia(federacion, null);
        var puestos = await repositorio.ClasificacionAsync(federacion, ReglasRankings.Tipos(federacion, tipo), club, ficha, ct)
            .ConfigureAwait(false);
        var (ordenados, posiciones) = ReglasRankings.Ordenar(puestos, provincial: false);
        var i = ordenados.ToList().FindIndex(p => p.NumLicencia == licencia);
        return Resultado<PuestoRankingDto?>.Ok(i < 0 ? null : ordenados[i] is var p
            ? new PuestoRankingDto(posiciones[i], p.NumLicencia, Texto(p.NombreCompleto), p.TorneosJugador, p.PuntosTotal, p.Torneos, p.Puntos, p.Sube, p.JornadasPuesto,
                FotosJugador.De(p.NumLicencia, p.Foto))
            : null);
    }

    /// <summary>Puntos que dio un torneo en un ranking, de más a menos.</summary>
    public async Task<Resultado<IReadOnlyList<PuntosTorneoDto>>> PuntosTorneoAsync(int federacion, int tipo, int idTorneo, CancellationToken ct)
    {
        if (Validar(federacion, tipo) is { } error)
        {
            return Error<IReadOnlyList<PuntosTorneoDto>>(error);
        }

        if (idTorneo < 1)
        {
            return Resultado<IReadOnlyList<PuntosTorneoDto>>.Invalido(nameof(idTorneo), "El torneo debe ser mayor que 0.");
        }

        var filas = await repositorio.PuntosTorneoAsync(idTorneo, federacion, tipo, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<PuntosTorneoDto>>.Ok([.. filas.Select(f => new PuntosTorneoDto(
            f.Licencia, Texto(f.NombreCompleto), TextoONulo(f.Ronda), f.Puntos, TextoONulo(f.Extra), TextoONulo(f.Obs)))]);
    }

    /// <summary>Torneos de un jugador en un ranking (por fecha, el más reciente primero) y cuáles entran en su average.</summary>
    public async Task<Resultado<IReadOnlyList<ResultadoRankingDto>>> HistorialAsync(int federacion, int tipo, int licencia, CancellationToken ct)
    {
        if (Validar(federacion, tipo) is { } error)
        {
            return Error<IReadOnlyList<ResultadoRankingDto>>(error);
        }

        if (licencia < 1)
        {
            return Resultado<IReadOnlyList<ResultadoRankingDto>>.Invalido(nameof(licencia), "La licencia debe ser mayor que 0.");
        }

        var (filas, torneosAverage) = await repositorio.HistorialAsync(licencia, tipo, federacion, ct).ConfigureAwait(false);
        var suman = ReglasRankings.TorneosQueSuman(filas, torneosAverage);
        // Como CargarPruebas.asp: puntúan los torneos terminados en los 12 meses anteriores a la actualización del ranking.
        var actualizado = (await repositorio.TiposAsync(federacion, ct).ConfigureAwait(false))
            .FirstOrDefault(t => t.TipoRanking == tipo)?.FechaAct;
        var desde = actualizado?.Date.AddYears(-1);
        return Resultado<IReadOnlyList<ResultadoRankingDto>>.Ok([.. filas
            .OrderByDescending(f => f.FechaFin.HasValue).ThenByDescending(f => f.FechaFin)
            .Select(f => new ResultadoRankingDto(
                f.IdPrueba, f.Anio, TextoONulo(f.Torneo), f.FechaFin is { } d ? DateOnly.FromDateTime(d) : null,
                TextoONulo(f.Ronda), TextoONulo(f.Extra), f.Puntos, TextoONulo(f.Obs), suman.Contains(f.IdPrueba),
                desde is { } inicio ? f.FechaFin > inicio : null))]);
    }
}
