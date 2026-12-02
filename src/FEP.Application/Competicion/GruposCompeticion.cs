using System.Globalization;
using System.Text;

namespace FEP.Application.Competicion;

/// <summary>
/// Grupos en los que la web y la app reparten la competición: absoluto, menores, veteranos y silla de ruedas.
/// Se deducen del texto de la categoría del calendario (<c>SFEP_Calendario_Categorias</c>), sin distinguir mayúsculas ni
/// tildes, para que las variantes («Absoluta FFAA», «SILLA RUEDAS») y las categorías nuevas se clasifiquen solas.
/// Una categoría puede estar en varios grupos («Absoluta y Veteranos») o en ninguno («Sub 23», «Autonómico»).
/// Categorías reales a 01/12/2026: 1–2 Absoluta, 3–4 Menores, 5 Sub 23, 6–7 Veteranos, 8 Autonómico,
/// 9 Absoluta y Veteranos, 10 SILLA (RUEDAS).
/// </summary>
public static class GruposCompeticion
{
    public const string Absoluto = "absoluto";
    public const string Menores = "menores";
    public const string Veteranos = "veteranos";
    public const string Silla = "silla";

    private static readonly (string Raiz, string Grupo)[] Raices =
    [
        ("absolut", Absoluto), ("menor", Menores), ("veteran", Veteranos), ("silla", Silla),
    ];

    /// <summary>Grupos de una categoría a partir de sus textos (clave y texto largo), en el orden absoluto, menores, veteranos, silla.</summary>
    public static IReadOnlyList<string> DeCategoria(params string?[] textos)
    {
        var normalizado = string.Join(' ', textos.Where(t => !string.IsNullOrWhiteSpace(t)).Select(Normalizar));
        return [.. Raices.Where(r => normalizado.Contains(r.Raiz, StringComparison.Ordinal)).Select(r => r.Grupo)];
    }

    private static string Normalizar(string? texto)
    {
        var sb = new StringBuilder();
        foreach (var c in (texto ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }
        return sb.ToString();
    }
}
