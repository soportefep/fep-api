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
        new(t.IdFederacion, t.TipoRanking, Texto(t.Ranking), TextoONulo(t.Modalidad), TextoONulo(t.Genero), TextoONulo(t.Categoria));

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

    /// <summary>Clasificación paginada, opcionalmente de una provincia (con la posición dentro de la provincia).</summary>
    public async Task<Resultado<PaginaDto<PuestoRankingDto>>> ClasificacionAsync(
        int federacion, int tipo, int? provincia, int pagina, int limite, CancellationToken ct)
    {
        if (Validar(federacion, tipo) is { } error)
        {
            return Error<PaginaDto<PuestoRankingDto>>(error);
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
        var posiciones = provincia is not null ? ReglasRankings.PosicionesProvinciales(puestos) : [.. puestos.Select(p => p.Posicion)];

        var items = puestos
            .Select((p, i) => new PuestoRankingDto(
                posiciones[i], p.NumLicencia, Texto(p.NombreCompleto), p.TorneosJugador, p.PuntosTotal, p.Torneos, p.Puntos))
            .Skip((pagina - 1) * limite)
            .Take(limite)
            .ToList();
        return Resultado<PaginaDto<PuestoRankingDto>>.Ok(new PaginaDto<PuestoRankingDto>(puestos.Count, pagina, limite, items));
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
        return Resultado<PuestoRankingDto?>.Ok(puestos.FirstOrDefault(p => p.NumLicencia == licencia) is { } p
            ? new PuestoRankingDto(p.Posicion, p.NumLicencia, Texto(p.NombreCompleto), p.TorneosJugador, p.PuntosTotal, p.Torneos, p.Puntos)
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
        return Resultado<IReadOnlyList<ResultadoRankingDto>>.Ok([.. filas
            .OrderByDescending(f => f.FechaFin.HasValue).ThenByDescending(f => f.FechaFin)
            .Select(f => new ResultadoRankingDto(
                f.IdPrueba, f.Anio, TextoONulo(f.Torneo), f.FechaFin is { } d ? DateOnly.FromDateTime(d) : null,
                TextoONulo(f.Ronda), TextoONulo(f.Extra), f.Puntos, TextoONulo(f.Obs), suman.Contains(f.IdPrueba)))]);
    }
}
