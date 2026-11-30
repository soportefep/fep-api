using FEP.Application.Comun;
using FEP.Application.Federacion;
using FEP.Application.Territorios;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de las operaciones de territorios: misma forma de respuesta que la API antigua en producción
/// (ver docs/api-antigua/territorios.md). Los textos se devuelven tal cual están en la BD, como hacía el ASP.
/// </summary>
public sealed class TerritoriosLegacy(ITerritoriosRepository territorios, IFederacionesRepository federaciones)
{
    /// <summary>Estado de éxito de la API antigua.</summary>
    public const string Correcto = "100";

    /// <summary>Estado de credenciales incorrectas de la API antigua.</summary>
    public const string CredencialesIncorrectas = "001";

    /// <summary><c>comunidad</c> vacío o «0» = todas; otro número = esa comunidad; no numérico = error de validación.</summary>
    public async Task<Resultado<ProvinciasLegacy>> ProvinciasAsync(string? comunidad, CancellationToken ct)
    {
        var valor = comunidad?.Trim();
        int? idComunidad = null;
        if (!string.IsNullOrEmpty(valor))
        {
            if (!int.TryParse(valor, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var numero))
            {
                return Resultado<ProvinciasLegacy>.Invalido(nameof(comunidad), "La comunidad debe ser un número.");
            }

            idComunidad = numero == 0 ? null : numero;
        }

        var filas = await territorios.ObtenerProvinciasAsync(idComunidad, ct).ConfigureAwait(false);
        return Resultado<ProvinciasLegacy>.Ok(new ProvinciasLegacy(
            Correcto, [.. filas.Select(p => new ProvinciaLegacy(p.Id, p.Nombre, p.IdComunidad))]));
    }

    public async Task<ComunidadesLegacy> ComunidadesAsync(CancellationToken ct) =>
        new(Correcto, [.. (await territorios.ObtenerComunidadesAsync(ct).ConfigureAwait(false)).Select(c => new ComunidadLegacy(c.Id, c.Nombre))]);

    public async Task<PaisesLegacy> PaisesAsync(CancellationToken ct) =>
        new(Correcto, [.. (await territorios.ObtenerPaisesAsync(ct).ConfigureAwait(false)).Select(p => new PaisLegacy(p.Id, p.Nombre))]);

    public async Task<FederacionesLegacy> FederacionesAsync(CancellationToken ct) =>
        new(Correcto, [.. (await federaciones.ObtenerFederacionesAsync(ct).ConfigureAwait(false))
            .Select(f => new FederacionLegacy(f.Id, f.Nombre, f.Abreviatura, f.IdComunidad))]);
}
