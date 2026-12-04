using FEP.Application.Comun;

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
        var normalizado = string.Join(' ', textos.Where(t => !string.IsNullOrWhiteSpace(t)).Select(TextoBusqueda.Normalizar));
        return [.. Raices.Where(r => normalizado.Contains(r.Raiz, StringComparison.Ordinal)).Select(r => r.Grupo)];
    }

    private static readonly string[] PalabrasSilla = ["silla", "psr", "cadira", "cadeira"];

    /// <summary>
    /// Grupo de un torneo a partir de sus propios datos, que en la BD real sí están siempre:
    /// <list type="bullet">
    /// <item>Silla de ruedas si <c>Circuito</c> = SILLA (lo que mira Campeonatos.asp para poner «SILLA RUEDAS») o si el nombre lo dice («EN SILLA», «PSR» = pádel en silla de ruedas, «EN CADIRA»): estos torneos
    /// tienen <c>ModalidadTorneo</c> = ABSOLUTO.</item>
    /// <item>Si no, por <c>ModalidadTorneo</c>: ABSOLUTO y SEL_ABS → absoluto; MENORES y SEL_MEN → menores; VETERANOS y
    /// SEL_VET → veteranos (valores reales a 02/12/2026).</item>
    /// </list>
    /// Vacía si no encaja en ninguno.
    /// </summary>
    public static IReadOnlyList<string> DeTorneo(string? modalidad, string? nombre, string? circuito = null)
    {
        if (string.Equals(circuito?.Trim(), "SILLA", StringComparison.OrdinalIgnoreCase))
        {
            return [Silla];
        }

        var palabras = TextoBusqueda.Normalizar(nombre).Split(
            [' ', '-', '.', ',', '(', ')', '/'], StringSplitOptions.RemoveEmptyEntries);
        if (palabras.Any(p => PalabrasSilla.Contains(p, StringComparer.Ordinal)))
        {
            return [Silla];
        }

        var m = TextoBusqueda.Normalizar(modalidad).Trim();
        return m switch
        {
            "absoluto" or "sel_abs" => [Absoluto],
            "menores" or "sel_men" => [Menores],
            "veteranos" or "sel_vet" => [Veteranos],
            _ => DeCategoria(m),
        };
    }
}
