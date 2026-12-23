namespace FEP.Infrastructure.Datos.Repositorios.Competicion;

/// <summary>Sede de un torneo: su club y la segunda sede (<c>SFEP_Torneos.Club2</c>, texto libre).</summary>
internal static class Sede
{
    /// <summary>
    /// Como Campeonatos.asp y las fichas (Camp_*.asp): el club y, si la hay, «y» la segunda sede; si no hay club, solo la
    /// segunda. <c>null</c> si no hay ninguna.
    /// </summary>
    public static string? Nombre(string? club, string? club2) =>
        string.IsNullOrWhiteSpace(club2) ? club : string.IsNullOrWhiteSpace(club) ? club2.Trim() : $"{club.Trim()} y {club2.Trim()}";
}
