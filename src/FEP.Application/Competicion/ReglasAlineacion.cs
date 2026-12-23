using System.Globalization;
using FEP.Application.Comun;

namespace FEP.Application.Competicion;

/// <summary>Jugador/a de un equipo con lo que miran las normas de la alineación.</summary>
/// <param name="CategoriaSuperior">Categoría superior en la que también puede jugar (<c>Categoriasup</c>, menores).</param>
/// <param name="AnioNacimiento">Año de nacimiento de su ficha.</param>
/// <param name="Genero">M o F, de su ficha (menores: hay partidos solo de chicos o de chicas).</param>
/// <param name="Firmado">Ha firmado las autorizaciones (<c>AceptaFotosJug</c> con valor, como en el ASP).</param>
public sealed record JugadorAlineacionFila(
    int Licencia, string? Nombre, string? Categoria, string? CategoriaSuperior, decimal? Puntos, int? AnioNacimiento, bool Firmado,
    string? Genero = null);

/// <summary>
/// Normas de las alineaciones, las de Equipos-Alineaciones-Absoluto/Menores/Veteranos.asp. Allí solo las miraba el navegador;
/// aquí, el servidor. Lo que el ASP no impedía guardar sale como aviso, menos la categoría del partido en menores (23/12/2026: no se guarda).
/// </summary>
public static class ReglasAlineacion
{
    /// <summary>Minutos antes del partido en que se cierra la alineación si el torneo no tiene los suyos (en el ASP, siempre estos).</summary>
    public const int MinutosAntes = 30;

    /// <summary>Máximo de partidos por eliminatoria.</summary>
    public const int MaximoPartidos = 6;

    private const string Veteranos = "VETERANOS", Menores = "MENORES", Absoluto = "ABSOLUTO";

    /// <summary>Los minutos de un torneo (<c>MinutosTopeAlineaciones</c>); sin ellos o a 0, <see cref="MinutosAntes"/>.</summary>
    public static int Minutos(int? delTorneo) => delTorneo is > 0 and var m ? m : MinutosAntes;

    /// <summary>Última hora para poner o cambiar la alineación de un partido.</summary>
    public static DateTime Tope(DateTime partido, int minutos) => partido.AddMinutes(-minutos);

    /// <summary>Si la alineación ya no se puede cambiar (a la hora tope en punto, todavía sí).</summary>
    public static bool Cerrada(DateTime partido, DateTime ahora, int minutos) => ahora > Tope(partido, minutos);

    /// <summary>La hora de un partido; <c>null</c> si solo tiene puesto el día (a las 00:00): la hora está por publicar y no cierra nada.</summary>
    public static DateTime? ConHora(DateTime? dia) => dia is { } d && d.TimeOfDay > TimeSpan.Zero ? d : null;

    /// <summary>Si es un torneo de veteranos (también de selecciones).</summary>
    public static bool EsVeteranos(string? modalidad) => Tipo(modalidad) == Veteranos;

    /// <summary>Lo que pide un partido según <c>TopeEdadElim</c>; <c>null</c> si nada.</summary>
    public static string? Requisito(string? modalidad, int partidos, int? tope) => Tipo(modalidad) switch
    {
        Veteranos when PorEdad(partidos) && tope is > 0 =>
            string.Create(CultureInfo.InvariantCulture, $"La pareja tiene que sumar {tope} años o más"),
        Menores when tope == 9 => "Pareja masculina con más puntos",
        Menores when tope == 10 => "Pareja masculina con menos puntos",
        Menores when tope == 11 => "Pareja femenina",
        Menores when CategoriaMenores(tope) is { } c => $"Categoría {c.Nombre}",
        _ => null,
    };

    /// <summary>La suma de edades que pide un partido (veteranos); <c>null</c> si nada.</summary>
    public static int? EdadMinima(string? modalidad, int partidos, int? tope) =>
        Tipo(modalidad) == Veteranos && PorEdad(partidos) && tope is > 0 ? tope : null;

    /// <summary>M o F si el partido es solo de chicos o de chicas (menores, equipos mixtos); <c>null</c> si da igual.</summary>
    public static string? Genero(string? modalidad, int? tope) => Tipo(modalidad) != Menores ? null : tope switch
    {
        9 or 10 => "M",
        11 => "F",
        _ => null,
    };

    /// <summary>Comprueba una alineación completa: errores (no se guarda) y avisos.</summary>
    /// <param name="modalidad"><c>ModalidadTorneo</c>.</param>
    /// <param name="anio">Año del torneo, para las edades.</param>
    /// <param name="topes"><c>TopeEdadElim1</c>… de cada partido; tantos como partidos.</param>
    /// <param name="equipo">Jugadores/as del equipo.</param>
    /// <param name="parejas">Las licencias elegidas para cada partido.</param>
    public static (IReadOnlyList<string> Errores, IReadOnlyList<string> Avisos) Comprobar(
        string? modalidad, int anio, IReadOnlyList<int?> topes, IReadOnlyCollection<JugadorAlineacionFila> equipo,
        IReadOnlyList<(int? Jugador1, int? Jugador2)> parejas)
    {
        ArgumentNullException.ThrowIfNull(topes);
        ArgumentNullException.ThrowIfNull(equipo);
        ArgumentNullException.ThrowIfNull(parejas);
        List<string> errores = [];
        List<string> avisos = [];
        var partidos = topes.Count;
        if (parejas.Count != partidos || parejas.Any(p => p.Jugador1 is not > 0 || p.Jugador2 is not > 0))
        {
            errores.Add("Elige los dos jugadores/as de cada partido.");
            return (errores, avisos);
        }

        var porLicencia = equipo.GroupBy(j => j.Licencia).ToDictionary(g => g.Key, g => g.First());
        List<JugadorAlineacionFila[]> elegidas = [];
        foreach (var (a, b) in parejas)
        {
            if (!porLicencia.TryGetValue(a!.Value, out var j1) || !porLicencia.TryGetValue(b!.Value, out var j2))
            {
                errores.Add("Alguno de los jugadores/as elegidos no es de este equipo.");
                return (errores, avisos);
            }
            elegidas.Add([j1, j2]);
        }

        foreach (var j in elegidas.SelectMany(p => p).DistinctBy(j => j.Licencia).Where(j => !j.Firmado))
        {
            errores.Add($"{Nombre(j)} todavía no ha firmado sus autorizaciones y no puede jugar.");
        }

        var tipo = Tipo(modalidad);
        var porEdad = tipo == Veteranos && PorEdad(partidos);
        for (var i = 0; i < partidos; i++)
        {
            if (elegidas[i][0].Licencia == elegidas[i][1].Licencia)
            {
                errores.Add($"En el partido {N(i)} has elegido dos veces a {Nombre(elegidas[i][0])}.");
            }
        }

        // Nadie juega dos partidos de la misma eliminatoria. En veteranos a 3 partidos el ASP dejaba repetir en el 2.
        foreach (var g in elegidas.SelectMany((p, i) => p.DistinctBy(j => j.Licencia).Select(j => (Jugador: j, Partido: i)))
                     .GroupBy(x => x.Jugador.Licencia).Where(g => g.Count() > 1))
        {
            var texto = $"{Nombre(g.First().Jugador)} está en más de un partido ({string.Join(", ", g.Select(x => N(x.Partido)))})";
            if (porEdad && partidos == 3 && g.Count(x => x.Partido != 1) <= 1)
            {
                avisos.Add(texto + ": comprueba que la normativa del torneo lo permite.");
            }
            else
            {
                errores.Add(texto + ".");
            }
        }

        if (porEdad)
        {
            for (var i = 0; i < partidos; i++)
            {
                if (topes[i] is not > 0)
                {
                    continue;
                }

                if (elegidas[i].FirstOrDefault(j => j.AnioNacimiento is null) is { } sinFecha)
                {
                    avisos.Add($"No consta la fecha de nacimiento de {Nombre(sinFecha)}: no se ha podido comprobar la edad del partido {N(i)}.");
                }
                else if (elegidas[i].Sum(j => anio - j.AnioNacimiento!.Value) is var suma && suma < topes[i])
                {
                    errores.Add(string.Create(CultureInfo.InvariantCulture,
                        $"La pareja del partido {i + 1} suma {suma} años y tiene que sumar {topes[i]} o más."));
                }
            }

            return (errores, avisos);
        }

        if (tipo == Menores)
        {
            for (var i = 0; i < partidos; i++)
            {
                if (Genero(modalidad, topes[i]) is { } g)
                {
                    foreach (var j in elegidas[i].Where(j => Texto.Limpio(j.Genero) is { } de && !de.Equals(g, StringComparison.OrdinalIgnoreCase)))
                    {
                        errores.Add($"{Nombre(j)} no puede jugar el partido {N(i)}: es de {(g == "M" ? "chicos" : "chicas")}.");
                    }
                }

                if (CategoriaMenores(topes[i]) is { } c)
                {
                    foreach (var j in elegidas[i].Where(j => !EsDe(j.Categoria, c.Codigo) && !EsDe(j.CategoriaSuperior, c.Codigo)))
                    {
                        errores.Add($"{Nombre(j)} no puede jugar el partido {N(i)}: no consta en la categoría {c.Nombre}.");
                    }
                }
            }
        }

        // Orden por puntos. Menores: a 3 partidos solo se compara el 3 con el 1; a 5 o más, nada (cada uno es de una categoría).
        List<(int Antes, int Despues)> orden = tipo == Menores && partidos == 3 ? [(0, 2)]
            : tipo == Menores && partidos >= 5 ? []
            : [.. Enumerable.Range(1, partidos - 1).Select(i => (i - 1, i))];
        foreach (var (antes, despues) in orden)
        {
            // Sin decimales, como comparaba el ASP.
            var (pa, pd) = (Puntos(elegidas[antes]), Puntos(elegidas[despues]));
            if (pd > pa)
            {
                errores.Add(string.Create(CultureInfo.InvariantCulture,
                    $"La pareja del partido {despues + 1} ({pd} puntos) no puede tener más puntos que la del partido {antes + 1} ({pa} puntos)."));
            }
        }

        return (errores, avisos);
    }

    private static bool PorEdad(int partidos) => partidos is 3 or 5;

    private static string N(int indice) => (indice + 1).ToString(CultureInfo.InvariantCulture);

    private static string Nombre(JugadorAlineacionFila j) =>
        Texto.Limpio(j.Nombre) ?? "Licencia " + j.Licencia.ToString(CultureInfo.InvariantCulture);

    private static int Puntos(JugadorAlineacionFila[] pareja) => (int)decimal.Truncate(pareja.Sum(j => j.Puntos ?? 0));

    private static bool EsDe(string? categoria, string codigo) =>
        Texto.Limpio(categoria)?.StartsWith(codigo, StringComparison.OrdinalIgnoreCase) == true;

    private static string Tipo(string? modalidad) => Texto.Limpio(modalidad)?.ToUpperInvariant() switch
    {
        "VETERANOS" or "SEL_VET" => Veteranos,
        "MENORES" or "SEL_MEN" => Menores,
        _ => Absoluto,
    };

    private static (string Codigo, string Nombre)? CategoriaMenores(int? tope) => tope switch
    {
        8 => ("BEN", "benjamín"),
        7 => ("ALE", "alevín"),
        6 => ("INF", "infantil"),
        5 => ("CAD", "cadete"),
        4 => ("JUN", "junior"),
        _ => null,
    };
}
