using System.Globalization;

namespace FEP.Application.Competicion;

/// <summary>Reglas del listado de inscritos (Listado_Insc; ver docs/api-antigua/competicion-cuadros.md).</summary>
public static class ReglasInscritos
{
    /// <summary>
    /// Cuadro que corresponde a la pareja en la posición <paramref name="pos"/> del sorteo según los tamaños del desglose
    /// (parejas = tamaño − byes − letras), como Listado_Inscritos.asp: Primera (o «Cuadro Final» si hay previa), Previa,
    /// Pre-Previa, Segunda… Octava. Reproduce su error en la Sexta (comprueba con el tamaño de la Quinta). Devuelve
    /// <c>null</c> si la posición no cae en ninguno: entonces se mantiene el de la pareja anterior.
    /// </summary>
    public static string? Cuadro(int pos, IReadOnlyDictionary<string, object?> desglose)
    {
        int N(string columna) =>
            desglose.TryGetValue(columna, out var v) && v is not null and not DBNull ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : 0;
        int P(int n) => N($"Cat{n}") - N($"Cat{n}Byes");

        var p1 = N("Cat1") - N("Cat1Byes") - N("Cat1Letras");
        var p21 = N("CatPrevia") - N("CatPreviaByes") - N("CatPreviaLetras");
        var p31 = N("CatPrePrevia") - N("CatPrePreviaByes");

        string? cuadro = null;
        if (pos <= p1)
        {
            cuadro = p21 > 0 ? "Cuadro Final" : "Primera";
        }

        if (pos > p1 && pos <= p1 + p21)
        {
            cuadro = "Previa";
        }

        var total = p21 > 0 ? p1 + p21 : p1;
        if (p31 > 0)
        {
            if (pos > p1 + p21 && pos <= p1 + p21 + p31)
            {
                cuadro = "Pre-Previa";
            }

            total = p1 + p21 + p31;
        }

        foreach (var (n, nombre) in new[] { (2, "Segunda"), (3, "Tercera"), (4, "Cuarta"), (5, "Quinta"), (6, "Sexta"), (7, "Séptima"), (8, "Octava") })
        {
            var tamanoComprobado = n == 6 ? P(5) : P(n);   // el ASP usa el tamaño de la Quinta para decidir la Sexta
            if (pos > total && pos <= total + tamanoComprobado)
            {
                cuadro = nombre;
            }

            total += P(n);
        }

        return cuadro;
    }
}
