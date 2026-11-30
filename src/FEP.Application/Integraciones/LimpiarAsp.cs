namespace FEP.Application.Integraciones;

/// <summary>Variantes de la función <c>limpiar()</c> de la API antigua (ver docs/api-antigua/clubes.md).</summary>
public enum VarianteLimpiar
{
    /// <summary>provincias, comunidades, paises, federaciones…: recorta espacios; termina con <c>&amp;</c> → « AND ».</summary>
    A,

    /// <summary>Clubes_Fed, Clubes_Listado, Clubes_Localidades: NULL → NULL; NO recorta; termina con / y \ → «:».</summary>
    B,

    /// <summary>Clubes_Cercanos: NULL → NULL; recorta; termina con / y \ → «:».</summary>
    C,

    /// <summary>club (Datos_Club): NO recorta; termina con <c>&amp;</c> → « AND ».</summary>
    D,

    /// <summary>RankingFinal: como la A pero SIN quitar «CHR».</summary>
    E,

    /// <summary>Listado_Torneos (Torneos.asp): como la D (no recorta; termina con &amp; → « AND ») y además quita «ª» y «º».</summary>
    F,

    /// <summary>Cat_Visibles, Cuadro, Partidos: como la D (no recorta) pero SIN cambiar «&amp;» por « AND » (lo deja tal cual).</summary>
    G,

    /// <summary>Jugadores (licencias): como la C (NULL → NULL; recorta; / y \ → «:») y además quita las comillas dobles y cambia «&amp;» por « AND » (antes de / y \).</summary>
    I,
}

/// <summary>
/// Reproducción EXACTA de la función <c>limpiar()</c> de la API antigua, solo para la fachada Legacy: los integradores
/// reciben hoy los datos pasados por ella (en mayúsculas, sin tildes y con palabras «peligrosas» borradas) y la
/// fachada debe devolver lo mismo. La cara nueva de la API nunca la usa.
/// </summary>
/// <remarks>
/// Mismo orden de sustituciones que el ASP. <c>Replace</c> de VBScript distingue mayúsculas, así que las sustituciones
/// en minúsculas (<c>CurDir</c>, <c>exists</c>, <c>script</c>, <c>http</c>, <c>style</c>) no hacen nada tras <c>UCASE</c>;
/// se mantienen por fidelidad. <c>RTRIM</c>/<c>LTRIM</c> de VBScript solo quitan espacios.
/// </remarks>
public static class LimpiarAsp
{
    private static readonly (string Buscar, string Poner)[] Comunes =
    [
        ("Á", "A"), ("É", "E"), ("Í", "I"), ("Ó", "O"), ("Ú", "U"),
        ("'", "´"), ("=", "."), ("UPDATE", "."), ("INSERT", "."), ("SELECT", ""), ("UNION", ""),
        ("%", "&#37;"), ("DELETE", "."), ("%00", ""), ("TOP", ""), ("GROUP ", ""), ("DROP", "."),
        (">", "&#62;"), ("<", "&#60;"), ("IIF", ""), ("CHR", ""), ("ASC(", ""), ("CurDir", ""), ("SHELL", ""),
        ("SUBSTRING", ""), ("exists", ""), (";", ","), ("script", "."), ("http", "."), ("style", "."),
    ];

    /// <summary>
    /// Aplica la variante. <c>null</c> → <c>null</c> en todas (en A y D el ASP fallaría; aquí se devuelve <c>null</c> y
    /// quien escribe la respuesta lo convierte en texto vacío, como hace la concatenación de VBScript).
    /// </summary>
    public static string? Aplicar(string? valor, VarianteLimpiar variante)
    {
        if (valor is null)
        {
            return null;
        }

        var texto = valor.ToUpperInvariant();
        if (variante is VarianteLimpiar.A or VarianteLimpiar.C or VarianteLimpiar.E or VarianteLimpiar.I)
        {
            texto = texto.Trim(' ');
        }

        foreach (var (buscar, poner) in Comunes)
        {
            if (variante == VarianteLimpiar.E && buscar == "CHR")
            {
                continue;
            }

            texto = texto.Replace(buscar, poner, StringComparison.Ordinal);
        }

        if (variante == VarianteLimpiar.F)
        {
            texto = texto.Replace("ª", "", StringComparison.Ordinal).Replace("º", "", StringComparison.Ordinal);
        }

        if (variante == VarianteLimpiar.I)
        {
            texto = texto.Replace("\"", "", StringComparison.Ordinal).Replace("&", " AND ", StringComparison.Ordinal);
        }

        texto = variante is VarianteLimpiar.G ? texto
            : variante is VarianteLimpiar.A or VarianteLimpiar.D or VarianteLimpiar.E or VarianteLimpiar.F
            ? texto.Replace("&", " AND ", StringComparison.Ordinal)
            : texto.Replace("/", ":", StringComparison.Ordinal).Replace("\\", ":", StringComparison.Ordinal);

        return texto.Replace("DROP", ".", StringComparison.Ordinal);
    }

    /// <summary>Como <see cref="Aplicar"/> pero devuelve «» en vez de <c>null</c> (lo que acaba escrito en el JSON).</summary>
    public static string Texto(string? valor, VarianteLimpiar variante) => Aplicar(valor, variante) ?? string.Empty;

    /// <summary><c>RTRIM</c> de VBScript (solo espacios); <c>null</c> → «».</summary>
    public static string Rtrim(string? valor) => valor?.TrimEnd(' ') ?? string.Empty;
}
