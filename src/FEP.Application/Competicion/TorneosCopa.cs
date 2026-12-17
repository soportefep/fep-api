namespace FEP.Application.Competicion;

/// <summary>
/// Cómo se reconoce una Copa (equipos de federaciones, con su propio proceso: Camp_Equipos_Copa_*.asp): por el circuito
/// <c>COPA</c>, como Camp_Equipos_Equipo.asp, o por los números de torneo que el ASP llevaba escritos.
/// </summary>
public static class TorneosCopa
{
    /// <summary>Los que el ASP mandaba a su propio proceso, para un <c>IN (…)</c>.</summary>
    public const string Numeros = "28676, 28677, 28854";

    private static readonly HashSet<int> Fijos = [.. Numeros.Split(',').Select(n => int.Parse(n, System.Globalization.CultureInfo.InvariantCulture))];

    public static bool Es(int idTorneo, string? circuito) =>
        Fijos.Contains(idTorneo) || string.Equals(circuito?.Trim(), "COPA", StringComparison.OrdinalIgnoreCase);
}
