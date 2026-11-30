using FEP.Application.Comun;
using FEP.Contracts.Comun;
using FEP.Contracts.Competicion;

namespace FEP.Application.Competicion;

/// <summary>
/// Casos de uso de torneos para la cara nueva. Origen: Listado_Torneos de la API antigua, con los datos sin alterar,
/// fechas ISO y paginado.
/// </summary>
public sealed class ConsultarTorneos(ICompeticionRepository repositorio)
{
    private static string? TextoONulo(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static DateOnly? Dia(DateTime? fecha) => fecha is { } f ? DateOnly.FromDateTime(f) : null;

    /// <summary>
    /// Torneos visibles de una federación y una temporada, por fin de inscripción (el más lejano primero).
    /// <paramref name="liga"/>: solo ligas por equipos (si no, se excluyen).
    /// </summary>
    public async Task<Resultado<PaginaDto<TorneoResumenDto>>> TorneosAsync(
        int federacion, int temporada, string? modalidad, string? tipo, bool liga, int pagina, int limite, CancellationToken ct)
    {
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

        var filtro = new FiltroTorneos(federacion, temporada, liga ? "S" : "N", TextoONulo(modalidad), liga ? "EQUIPOS" : TextoONulo(tipo));
        var filas = await repositorio.TorneosAsync(filtro, ct).ConfigureAwait(false);
        var items = filas.Skip((pagina - 1) * limite).Take(limite).Select(f => new TorneoResumenDto(
            f.IdPrueba, f.IdFederacion, f.Torneo?.Trim() ?? string.Empty, Dia(f.FechaInicio), Dia(f.FechaFin), f.FechaInscripcion,
            TextoONulo(f.Club), TextoONulo(f.Ciudad), TextoONulo(f.ModalidadTorneo), TextoONulo(f.TipoTorneo))).ToList();
        return Resultado<PaginaDto<TorneoResumenDto>>.Ok(new PaginaDto<TorneoResumenDto>(filas.Count, pagina, limite, items));
    }
}
