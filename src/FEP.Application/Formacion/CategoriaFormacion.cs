namespace FEP.Application.Formacion;

/// <summary>Grupos de convocatorias de formación tal y como los muestra la portada.</summary>
public enum CategoriaFormacion
{
    /// <summary>Técnicos: ParcialN1, Monitor, EntrenadorN2, EntrenadorN3, FC.</summary>
    Monitor,

    /// <summary>Cursos FOCO.</summary>
    Foco,

    /// <summary>Jueces árbitros.</summary>
    Juez,
}

/// <summary>
/// Regla de negocio: qué valores de <c>SFEP_Formacion_Calendario.Categoria</c> forman cada grupo y cómo se llaman en
/// la API (<c>?categoria=monitor|foco|juez</c>). Origen: <c>index.asp</c> (sql_monitor, sql_foco, sql_juez).
/// </summary>
public static class CategoriasFormacion
{
    /// <summary>Valores admitidos en <c>?categoria=</c>, para el mensaje de error.</summary>
    public const string ValoresAdmitidos = "monitor, foco, juez";

    private static readonly Dictionary<CategoriaFormacion, string[]> ValoresBdPorCategoria = new()
    {
        [CategoriaFormacion.Monitor] = ["ParcialN1", "Monitor", "EntrenadorN2", "EntrenadorN3", "FC"],
        [CategoriaFormacion.Foco] = ["Foco"],
        [CategoriaFormacion.Juez] = ["Juez"],
    };

    /// <summary>Interpreta la clave pública, sin distinguir mayúsculas ni espacios alrededor.</summary>
    public static bool TryParse(string? clave, out CategoriaFormacion categoria)
    {
        CategoriaFormacion? resultado = clave?.Trim().ToUpperInvariant() switch
        {
            "MONITOR" => CategoriaFormacion.Monitor,
            "FOCO" => CategoriaFormacion.Foco,
            "JUEZ" => CategoriaFormacion.Juez,
            _ => null,
        };
        categoria = resultado.GetValueOrDefault();
        return resultado.HasValue;
    }

    /// <summary>Clave pública en minúsculas.</summary>
    public static string Clave(CategoriaFormacion categoria) => categoria switch
    {
        CategoriaFormacion.Monitor => "monitor",
        CategoriaFormacion.Foco => "foco",
        CategoriaFormacion.Juez => "juez",
        _ => throw new ArgumentOutOfRangeException(nameof(categoria), categoria, null),
    };

    /// <summary>Valores de la columna <c>Categoria</c> que componen el grupo.</summary>
    public static IReadOnlyList<string> ValoresBd(CategoriaFormacion categoria) => ValoresBdPorCategoria[categoria];

    /// <summary>Todos los valores de <c>Categoria</c> de los tres grupos.</summary>
    public static IReadOnlyList<string> TodosLosValoresBd() => [.. ValoresBdPorCategoria.Values.SelectMany(v => v)];

    /// <summary>Grupo al que pertenece un valor de la columna <c>Categoria</c> (<c>null</c> si no es de ninguno).</summary>
    public static CategoriaFormacion? DesdeValorBd(string? valorBd)
    {
        var valor = valorBd?.Trim();
        if (string.IsNullOrEmpty(valor))
        {
            return null;
        }

        foreach (var (categoria, valores) in ValoresBdPorCategoria)
        {
            if (valores.Contains(valor, StringComparer.OrdinalIgnoreCase))
            {
                return categoria;
            }
        }

        return null;
    }
}
