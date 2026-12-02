using FEP.Application.Comun;
using FEP.Application.Contenidos;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>Prueba de <c>SFEP_Calendario</c> con el texto de su categoría.</summary>
public sealed record PruebaCalendarioFila(
    int Id, DateTime FechaIni, DateTime? FechaFin, string? Campeonato, int? IdCategoria, string? Categoria, string? Sede,
    int? IdPrueba, string? Link);

/// <summary>Fila de <c>SFEP_Calendario_Archivo</c> (una sola).</summary>
public sealed record ArchivoCalendarioFila(
    string? Archivo, DateTime? Fecha, string? ArchivosLicitacion, string? CalendarioLicitacion, string? HabitaSolicitud);

/// <summary>Categoría de <c>SFEP_Calendario_Categorias</c>.</summary>
public sealed record CategoriaCalendarioFila(int Id, string? Categoria, string? TextoCategoria);

/// <summary>Lectura del calendario de la web (lo implementa FEP.Infrastructure).</summary>
public interface ICalendarioRepository
{
    /// <summary>Años con pruebas visibles de la federación, del más reciente al más antiguo.</summary>
    Task<IReadOnlyList<int>> AniosAsync(int federacion, CancellationToken ct);

    /// <summary>Pruebas visibles con fecha de inicio, por fecha (y desempate por id); opcionalmente de una categoría.</summary>
    Task<IReadOnlyList<PruebaCalendarioFila>> PruebasAsync(int federacion, int anio, int? categoria, CancellationToken ct);

    /// <summary>Ficheros del calendario de la FEP; <c>null</c> si la tabla está vacía.</summary>
    Task<ArchivoCalendarioFila?> ArchivoAsync(CancellationToken ct);

    Task<IReadOnlyList<CategoriaCalendarioFila>> CategoriasAsync(CancellationToken ct);
}

/// <summary>
/// Calendario de la web (Calendario.asp y sus copias; docs/web-antigua/competicion.md, lote 1). Diferencias con la web:
/// los años son los de la federación pedida (la web ofrecía siempre los de la FEP); sin año, el más reciente de esa
/// federación; los tres ficheros del calendario por separado (la web enlazaba la licitación como «Descarga del
/// Calendario» con la fecha de subida del calendario); enlace al torneo solo si lo tiene (<c>IdPrueba</c> y
/// <c>Link</c> distinto de «#»); orden estable.
/// </summary>
public sealed class ConsultarCalendario(ICalendarioRepository repositorio, IReloj reloj, ConsultarContenidos enlaces)
{
    private const string CarpetaDocumentos = "refs/docs/";

    public async Task<Resultado<IReadOnlyList<int>>> AniosAsync(int federacion, CancellationToken ct) =>
        Federacion(federacion) is { } error
            ? Resultado<IReadOnlyList<int>>.Invalido(error.Campo, error.Mensaje)
            : Resultado<IReadOnlyList<int>>.Ok(await repositorio.AniosAsync(federacion, ct).ConfigureAwait(false));

    public async Task<Resultado<CalendarioDto>> CalendarioAsync(int federacion, int? anio, int? categoria, CancellationToken ct)
    {
        if (Federacion(federacion) is { } error)
        {
            return Resultado<CalendarioDto>.Invalido(error.Campo, error.Mensaje);
        }

        if (anio is < 1990 or > 2100)
        {
            return Resultado<CalendarioDto>.Invalido(nameof(anio), "El año debe estar entre 1990 y 2100.");
        }

        if (categoria is < 1)
        {
            return Resultado<CalendarioDto>.Invalido(nameof(categoria), "La categoría debe ser mayor que 0.");
        }

        var elegido = anio ?? (await repositorio.AniosAsync(federacion, ct).ConfigureAwait(false) is [var ultimo, ..] ? ultimo : reloj.HoyMadrid.Year);
        var pruebas = await repositorio.PruebasAsync(federacion, elegido, categoria, ct).ConfigureAwait(false);
        var archivo = await repositorio.ArchivoAsync(ct).ConfigureAwait(false);

        var documentos = federacion == 0 && archivo is not null
            ? new DocumentosCalendarioDto(
                enlaces.Fichero(CarpetaDocumentos, archivo.Archivo),
                archivo.Fecha,
                enlaces.Fichero(CarpetaDocumentos, archivo.ArchivosLicitacion),
                enlaces.Fichero(CarpetaDocumentos, archivo.CalendarioLicitacion))
            : null;

        return Resultado<CalendarioDto>.Ok(new CalendarioDto(
            federacion,
            elegido,
            documentos,
            string.Equals(archivo?.HabitaSolicitud?.Trim(), "S", StringComparison.OrdinalIgnoreCase),
            [.. pruebas.Select(p => new PruebaCalendarioDto(
                p.Id,
                DateOnly.FromDateTime(p.FechaIni),
                p.FechaFin is { } fin ? DateOnly.FromDateTime(fin) : null,
                Texto.Requerido(p.Campeonato),
                p.IdCategoria,
                Texto.Limpio(p.Categoria),
                Texto.Limpio(p.Sede),
                p.IdPrueba is > 0 && Texto.Limpio(p.Link) != "#" ? p.IdPrueba : null,
                GruposCompeticion.DeCategoria(p.Categoria)))]));
    }

    public async Task<IReadOnlyList<CategoriaCalendarioDto>> CategoriasAsync(CancellationToken ct) =>
        [.. (await repositorio.CategoriasAsync(ct).ConfigureAwait(false))
            .Select(c => new CategoriaCalendarioDto(
                c.Id, Texto.Limpio(c.TextoCategoria) ?? Texto.Requerido(c.Categoria), Texto.Limpio(c.Categoria),
                GruposCompeticion.DeCategoria(c.Categoria, c.TextoCategoria)))];

    private static ErrorValidacion? Federacion(int federacion) =>
        federacion is < 0 or > 99 ? new(nameof(federacion), "La federación debe estar entre 0 y 99.") : null;
}
