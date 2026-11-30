namespace FEP.Application.Territorios;

/// <summary>Fila de <c>SFEP_Paises</c>.</summary>
public sealed record Pais(int Id, string? Nombre);

/// <summary>Fila de <c>SFEP_Comunidades</c>.</summary>
public sealed record Comunidad(int Id, string? Nombre);

/// <summary>Fila de <c>SFEP_Provincias</c>.</summary>
public sealed record Provincia(int Id, string? Nombre, int? IdComunidad);

/// <summary>Datos de referencia geográficos (lo implementa FEP.Infrastructure).</summary>
public interface ITerritoriosRepository
{
    /// <summary>Todos los países, por identificador.</summary>
    Task<IReadOnlyList<Pais>> ObtenerPaisesAsync(CancellationToken ct);

    /// <summary>Comunidades con identificador menor que 20 (filtro de la API antigua), por identificador.</summary>
    Task<IReadOnlyList<Comunidad>> ObtenerComunidadesAsync(CancellationToken ct);

    /// <summary>Provincias con identificador mayor que 0, de una comunidad o de todas, por identificador y nombre.</summary>
    Task<IReadOnlyList<Provincia>> ObtenerProvinciasAsync(int? idComunidad, CancellationToken ct);
}
