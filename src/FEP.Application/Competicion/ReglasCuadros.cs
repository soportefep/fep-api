namespace FEP.Application.Competicion;

/// <summary>Reglas de presentación de los cuadros de un torneo (Cat_Visibles; ver docs/api-antigua/competicion.md).</summary>
public static class ReglasCuadros
{
    private static readonly IReadOnlyDictionary<int, string> TextosNivel = new Dictionary<int, string>
    {
        [2] = "2ª Categoría", [3] = "3ª Categoría", [4] = "4ª Categoría", [5] = "5ª Categoría", [6] = "6ª Categoría",
        [7] = "7ª Categoría", [8] = "8ª Categoría", [9] = "9ª Categoría", [10] = "10ª Categoría",
        [21] = "Cuadro Previa", [31] = "Cuadro Pre-Previa",
        [201] = "Cuadro Previa 2ª Cat", [301] = "Cuadro Previa 3ª Cat", [401] = "Cuadro Previa 4ª Cat", [501] = "Cuadro Previa 5ª Cat",
    };

    /// <summary>
    /// Descripción por defecto de un cuadro según la primera letra de su nombre (F = final, C = consolación, L =
    /// liguilla, G = grupos) y su nivel, y si se muestra (una consolación «espejo», con su <c>Consola…</c> = 1, no).
    /// Devuelve <c>null</c> como texto cuando el ASP no asignaba ninguno (letra o nivel no previstos): entonces se
    /// mantiene la descripción del cuadro anterior.
    /// </summary>
    public static (string? Texto, bool Visible) Descripcion(string? cuadro, int? nivel, int? cat2, int? consolaNivel)
    {
        var letra = string.IsNullOrEmpty(cuadro) ? '\0' : cuadro[0];   // VBScript Left(…, 1) distingue mayúsculas
        string? Final() => nivel == 1 ? (cat2 is { } c && c != 0 ? "1ª Categoría" : "Cuadro Final")
            : nivel is { } n && TextosNivel.TryGetValue(n, out var t) ? t
            : null;

        switch (letra)
        {
            case 'F':
                return (Final(), true);
            case 'C':
                // El ASP escribe «ConsolaciónCuadro Pre-Previa» sin espacio en el nivel 31.
                var final = Final();
                var texto = final is null ? null : nivel == 31 ? "Consolación" + final : "Consolación " + final;
                return (texto, final is null || consolaNivel != 1);
            case 'L':
                return (nivel switch
                {
                    1 => "Liguilla",
                    2 or 3 or 4 or 5 => $"Liguilla {nivel}ª Categoría",
                    _ => null,
                }, true);
            case 'G':
                return (cuadro!.TrimEnd(' '), true);
            default:
                return (null, true);
        }
    }
}
