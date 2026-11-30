namespace FEP.Application.Competicion;

/// <summary>Reglas de los cuadros de la ficha de un torneo (Datos_Torneo; ver docs/api-antigua/competicion.md).</summary>
public static class ReglasDatosTorneo
{
    private static readonly IReadOnlyDictionary<int, string> TextosNivel = new Dictionary<int, string>
    {
        [1] = "1ª Categoría", [2] = "2ª Categoría", [3] = "3ª Categoría", [4] = "4ª Categoría", [5] = "5ª Categoría",
        [6] = "6ª Categoría", [7] = "7ª Categoría", [8] = "8ª Categoría", [9] = "9ª Categoría", [10] = "10ª Categoría",
        [21] = "Previa", [31] = "Pre-Previa",
        [201] = "Previa 2ª Categoría", [301] = "Previa 3ª Categoría", [401] = "Previa 4ª Categoría", [501] = "Previa 5ª Categoría",
    };

    // Columna «Ver…» del desglose que decide si se muestra un cuadro, por letra inicial y nivel.
    private static readonly IReadOnlyDictionary<int, string> ColumnasFinal = new Dictionary<int, string>
    {
        [1] = "VerPrimera", [2] = "VerSegunda", [3] = "VerTercera", [4] = "VerCuarta", [5] = "verQuinta", [6] = "verSexta",
        [7] = "verSeptima", [8] = "verOctava", [9] = "verNovena", [10] = "verDecima", [21] = "VerPrevia", [31] = "verPrePrevia",
        [201] = "verPrevia2", [301] = "verPrevia3", [401] = "verPrevia4", [501] = "verPrevia5",
    };

    /// <summary>
    /// Descripción de un cuadro a partir de la del anterior (<paramref name="anterior"/>), como el ASP: el nombre
    /// personalizado si lo hay; si es la consolación («Consola») y el «Final» de su nivel tiene nombre, la anterior +
    /// « consolación»; si no tiene, el texto del nivel + « consolación» + el género; en cualquier otro caso, la anterior.
    /// </summary>
    public static string? Descripcion(string? anterior, CuadroTorneoFila cuadro)
    {
        if (cuadro.TieneNombre)
        {
            return cuadro.Nombre?.TrimEnd(' ');
        }

        if (cuadro.Cuadro?.TrimEnd(' ') != "Consola")
        {
            return anterior;
        }

        if (cuadro.FinalTieneNombre)
        {
            return anterior + " consolación";
        }

        var texto = cuadro.Nivel is { } n && TextosNivel.TryGetValue(n, out var t) ? t : anterior;
        return texto + " consolación" + cuadro.Genero switch
        {
            "M" => " Masculina",
            "F" => " Femenina",
            "X" => " Mixta",
            _ => string.Empty,
        };
    }

    /// <summary>
    /// Si se muestra el cuadro: según la primera letra (F, C, L, G) y el nivel, la columna <c>Ver…</c> correspondiente
    /// del desglose de su género y categoría debe valer «S». Otras letras o niveles: siempre. Sin desglose o sin esa
    /// columna el ASP daba error 500: aquí, no se muestra.
    /// </summary>
    public static bool Visible(CuadroTorneoFila cuadro, IReadOnlyDictionary<string, object?>? desglose)
    {
        if (Columna(cuadro) is not { } columna)
        {
            return true;
        }

        return desglose is not null
            && desglose.TryGetValue(columna, out var valor)
            && (valor as string)?.TrimEnd(' ') == "S";
    }

    /// <summary>Clave de género o categoría como la compara SQL Server (sin espacios a la derecha ni mayúsculas).</summary>
    public static string Clave(string? valor) => valor?.TrimEnd(' ').ToUpperInvariant() ?? string.Empty;

    /// <summary>Columna <c>Ver…</c> que decide la visibilidad del cuadro, o <c>null</c> si no depende de ninguna.</summary>
    public static string? Columna(CuadroTorneoFila cuadro)
    {
        var letra = string.IsNullOrEmpty(cuadro.Cuadro) ? '\0' : cuadro.Cuadro[0];
        var nivel = cuadro.Nivel ?? -1;
        return letra switch
        {
            'F' => ColumnasFinal.GetValueOrDefault(nivel),
            'C' => ColumnasFinal.TryGetValue(nivel, out var c) ? c + "C" : null,
            'L' => nivel switch { 1 => "VerLiguilla", 2 or 3 or 4 or 5 => "VerLiguilla" + nivel, _ => null },
            'G' => "Ver" + cuadro.Cuadro!.TrimEnd(' '),
            _ => null,
        };
    }
}
