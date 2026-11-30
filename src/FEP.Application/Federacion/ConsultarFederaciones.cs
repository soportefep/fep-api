using FEP.Application.Comun;
using FEP.Contracts.Federacion;

namespace FEP.Application.Federacion;

/// <summary>Fila de <c>SFEP_Federaciones</c> (solo columnas no sensibles).</summary>
public sealed record FederacionFila(int Id, string? Nombre, string? Abreviatura, int? IdComunidad);

/// <summary>Acceso a las federaciones (lo implementa FEP.Infrastructure). Nunca lee credenciales ni claves.</summary>
public interface IFederacionesRepository
{
    /// <summary>Federaciones con identificador menor que 100 (filtro de la API antigua), por identificador.</summary>
    Task<IReadOnlyList<FederacionFila>> ObtenerFederacionesAsync(CancellationToken ct);
}

/// <summary>Caso de uso: listado de federaciones. Origen: operación <c>federaciones</c> de la API antigua.</summary>
public sealed class ConsultarFederaciones(IFederacionesRepository repositorio)
{
    public async Task<IReadOnlyList<FederacionDto>> FederacionesAsync(CancellationToken ct) =>
        [.. (await repositorio.ObtenerFederacionesAsync(ct).ConfigureAwait(false))
            .Select(f => new FederacionDto(f.Id, Texto.Requerido(f.Nombre), Texto.Limpio(f.Abreviatura), f.IdComunidad))];
}
