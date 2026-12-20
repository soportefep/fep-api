namespace FEP.Application.Clubes;

/// <summary>Club tal como sale de <c>SFEP_Clubes</c> (+ nombre de provincia), sin normalizar.</summary>
public sealed record ClubFila(
    string IdClub, string? Club, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion,
    string? CP, string? Telefono, string? Email, string? Web, string? Latitud, string? Longitud);

/// <summary>Club con su distancia a un punto, en km.</summary>
public sealed record ClubCercanoFila(
    string IdClub, string? Club, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion,
    string? CP, string? Telefono, string? Email, string? Web, string? Latitud, string? Longitud, double Distancia);

/// <summary>Ficha completa de <c>SFEP_Clubes</c> (solo columnas no sensibles).</summary>
public sealed record ClubDetalleFila(
    string IdClub, string? Club, int? IdProvincia, string? Provincia, string? Localidad, string? Direccion, string? CP,
    string? Telefono, string? Telefono2, string? Email, string? EmailFiscal, string? Web, string? Latitud, string? Longitud,
    string? Clases, string? TPV, string? ReservaWeb, string? ReservaSMS, string? ReservaTelf, string? OrganizaPartidos,
    int? PistasCubMuro, int? PistasDesMuro, int? PistasCubCristal, int? PistasDesCristal, int? PistasInd, string? Logo);

/// <summary>Orden de <c>Clubes_Fed</c> (lista cerrada: nunca se concatena texto del usuario en el SQL).</summary>
public enum OrdenClubesLegacy
{
    Nombre,
    Provincia,
    Direccion,
    Email,
    Telefono,
}

/// <summary>Filtros de la búsqueda nueva de clubes.</summary>
public sealed record FiltroClubes(int? Federacion, int? Provincia, string? Localidad, string? Texto, int? RenovadosEnAnio = null);

/// <summary>Acceso a clubes (lo implementa FEP.Infrastructure). Nunca lee columnas de claves.</summary>
public interface IClubesRepository
{
    // ── Consultas con las reglas EXACTAS de la API antigua (fachada Legacy) ────────────────────────────

    /// <summary>
    /// <c>Clubes_Fed</c>: clubes de la comunidad de la federación con provincia existente. Sin <paramref name="busqueda"/>,
    /// <c>Baja='N'</c>; con ella, <c>Borrado='N'</c> y la búsqueda en club, teléfono, dirección, email o provincia.
    /// Ordenados por <c>Renovado DESC</c> y la columna indicada. Incluye los «NO ELEGIR» (los quita el caso de uso).
    /// </summary>
    Task<IReadOnlyList<ClubFila>> PorFederacionLegacyAsync(
        int idFederacion, string? busqueda, OrdenClubesLegacy orden, bool descendente, CancellationToken ct);

    /// <summary><c>Clubes_Listado</c>: <c>Baja='N'</c> e <c>Independiente='N'</c>, por nombre.</summary>
    Task<IReadOnlyList<ClubFila>> ListadoLegacyAsync(int? idProvincia, string? localidad, CancellationToken ct);

    /// <summary>
    /// Clubes a menos de <paramref name="radioKm"/> km (fórmula del coseno esférico, radio 6371), por distancia. Con
    /// <paramref name="soloActivos"/> = <c>false</c>, como <c>Clubes_Cercanos</c> (sin filtrar bajas).
    /// </summary>
    Task<IReadOnlyList<ClubCercanoFila>> CercanosAsync(double latitud, double longitud, double radioKm, bool soloActivos, CancellationToken ct);

    /// <summary>Localidades distintas no vacías con clubes de una provincia, por nombre.</summary>
    Task<IReadOnlyList<string>> LocalidadesAsync(int idProvincia, bool soloActivos, CancellationToken ct);

    /// <summary>Ficha de un club no dado de baja con provincia existente, o <c>null</c>; y sus fotos no borradas.</summary>
    Task<(ClubDetalleFila? Club, IReadOnlyList<string> Fotos)> DetalleAsync(string idClub, CancellationToken ct);

    /// <summary>Valor de <c>SFEP_Clubes_Licencia.Renovado</c> del año para cada club que tenga fila ese año.</summary>
    Task<IReadOnlyDictionary<string, string?>> RenovacionesAsync(IReadOnlyCollection<string> idsClub, int anio, CancellationToken ct);

    // ── Búsqueda nueva ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>Clubes activos (sin baja ni «NO ELEGIR») que cumplen los filtros, por nombre, paginados.</summary>
    Task<(int Total, IReadOnlyList<ClubFila> Filas)> BuscarAsync(FiltroClubes filtro, int saltar, int limite, CancellationToken ct);
}
