using FEP.Application.Comun;
using FEP.Contracts.Territorios;

namespace FEP.Application.Territorios;

/// <summary>
/// Casos de uso de los datos geográficos de referencia para las superficies nuevas. Origen: operaciones
/// <c>paises</c>, <c>comunidades</c> y <c>provincias</c> de la API antigua (ver docs/api-antigua/territorios.md).
/// </summary>
public sealed class ConsultarTerritorios(ITerritoriosRepository repositorio)
{
    public async Task<IReadOnlyList<PaisDto>> PaisesAsync(CancellationToken ct) =>
        [.. (await repositorio.ObtenerPaisesAsync(ct).ConfigureAwait(false)).Select(p => new PaisDto(p.Id, Texto.Requerido(p.Nombre)))];

    public async Task<IReadOnlyList<ComunidadDto>> ComunidadesAsync(CancellationToken ct) =>
        [.. (await repositorio.ObtenerComunidadesAsync(ct).ConfigureAwait(false)).Select(c => new ComunidadDto(c.Id, Texto.Requerido(c.Nombre)))];

    /// <summary>Provincias de una comunidad (1–99) o de todas si no se indica.</summary>
    public async Task<Resultado<IReadOnlyList<ProvinciaDto>>> ProvinciasAsync(int? comunidad, CancellationToken ct)
    {
        if (comunidad is < 1 or > 99)
        {
            return Resultado<IReadOnlyList<ProvinciaDto>>.Invalido(nameof(comunidad), "La comunidad debe estar entre 1 y 99.");
        }

        var filas = await repositorio.ObtenerProvinciasAsync(comunidad, ct).ConfigureAwait(false);
        return Resultado<IReadOnlyList<ProvinciaDto>>.Ok(
            [.. filas.Select(p => new ProvinciaDto(p.Id, Texto.Requerido(p.Nombre), p.IdComunidad))]);
    }
}
