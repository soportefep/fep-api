namespace FEP.Contracts.Territorios;

/// <summary>País (<c>GET /api/v1/territorios/paises</c>).</summary>
/// <param name="Id">Identificador del país.</param>
/// <param name="Nombre">Nombre del país.</param>
public sealed record PaisDto(int Id, string Nombre);

/// <summary>Comunidad autónoma (<c>GET /api/v1/territorios/comunidades</c>).</summary>
/// <param name="Id">Identificador de la comunidad.</param>
/// <param name="Nombre">Nombre de la comunidad.</param>
public sealed record ComunidadDto(int Id, string Nombre);

/// <summary>Provincia (<c>GET /api/v1/territorios/provincias</c>).</summary>
/// <param name="Id">Identificador de la provincia (código INE).</param>
/// <param name="Nombre">Nombre de la provincia.</param>
/// <param name="IdComunidad">Comunidad autónoma a la que pertenece.</param>
public sealed record ProvinciaDto(int Id, string Nombre, int? IdComunidad);
