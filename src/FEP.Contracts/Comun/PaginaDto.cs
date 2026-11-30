namespace FEP.Contracts.Comun;

/// <summary>Respuesta paginada común a los listados nuevos.</summary>
/// <typeparam name="T">Tipo de cada elemento.</typeparam>
/// <param name="Total">Número total de elementos que cumplen los filtros.</param>
/// <param name="Pagina">Página devuelta (desde 1).</param>
/// <param name="Limite">Elementos por página.</param>
/// <param name="Items">Elementos de la página.</param>
public sealed record PaginaDto<T>(int Total, int Pagina, int Limite, IReadOnlyList<T> Items);
