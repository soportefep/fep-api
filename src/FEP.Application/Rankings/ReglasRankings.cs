namespace FEP.Application.Rankings;

/// <summary>Reglas de rankings comunes a la cara nueva y a la fachada Legacy (docs/api-antigua/rankings.md).</summary>
public static class ReglasRankings
{
    /// <summary>Federación cuya clasificación provincial usa la provincia de la ficha (Canarias), no la del club.</summary>
    public const int FederacionProvinciaPorFicha = 6;

    /// <summary>
    /// Tipos que forman un ranking. La federación 13 (Madrid) tiene dos rankings que juntan varios: el 125 (114, 116,
    /// 118, 120, 122 y 124) y el 126 (115, 117, 119 y 121). El resto es un solo tipo.
    /// </summary>
    public static IReadOnlyList<int> Tipos(int idFederacion, int tipo) => (idFederacion, tipo) switch
    {
        (13, 125) => [114, 116, 118, 120, 122, 124],
        (13, 126) => [115, 117, 119, 121],
        _ => [tipo],
    };

    /// <summary>Provincia de club o de ficha por la que filtrar, según la federación.</summary>
    public static (int? Club, int? Ficha) FiltroProvincia(int idFederacion, int? provincia) =>
        provincia is not > 0 ? (null, null)
        : idFederacion == FederacionProvinciaPorFicha ? (null, provincia)
        : (provincia, null);

    /// <summary>
    /// La clasificación en orden y la posición de cada fila. Si el ranking no tiene puestos calculados (todos a 0 o
    /// vacíos, como hoy los de veteranos), se ordena por los puntos del average (a igualdad, por los puntos totales) y
    /// la posición se cuenta como en <see cref="PosicionesProvinciales"/>: los empates la comparten. Si los tiene, manda
    /// el puesto de la BD (o, con provincia, el puesto dentro de ella).
    /// </summary>
    public static (IReadOnlyList<PuestoFila> Puestos, IReadOnlyList<int?> Posiciones) Ordenar(IReadOnlyList<PuestoFila> puestos, bool provincial)
    {
        if (puestos.Count > 0 && !puestos.Any(p => p.Posicion > 0))
        {
            var porPuntos = puestos.OrderByDescending(p => p.Puntos ?? 0).ThenByDescending(p => p.PuntosTotal ?? 0)
                .ThenBy(p => p.TipoRanking).ThenBy(p => p.NumLicencia).ToList();
            return (porPuntos, PosicionesProvinciales(porPuntos));
        }

        return (puestos, provincial ? PosicionesProvinciales(puestos) : [.. puestos.Select(p => p.Posicion)]);
    }

    /// <summary>
    /// Posiciones de una clasificación filtrada por provincia: se cuentan las filas y la posición solo cambia cuando
    /// cambian los puntos del average redondeados (<c>CLng</c> de VBScript, redondeo bancario), así que los empates la
    /// comparten. Como en el ASP, si el primero tiene 0 puntos queda sin posición (<c>null</c>).
    /// </summary>
    public static IReadOnlyList<int?> PosicionesProvinciales(IReadOnlyList<PuestoFila> puestos)
    {
        var posiciones = new List<int?>(puestos.Count);
        int? posicion = null;
        long anteriores = 0;
        var contador = 1;
        foreach (var puesto in puestos)
        {
            var puntos = (long)Math.Round(puesto.Puntos ?? 0, MidpointRounding.ToEven);
            if (puntos != anteriores)
            {
                posicion = contador;
            }

            anteriores = puntos;
            contador++;
            posiciones.Add(posicion);
        }

        return posiciones;
    }

    /// <summary>
    /// Qué torneos del historial suman: de los que cuentan para el ranking, los <paramref name="torneosAverage"/> con
    /// más puntos (a igualdad, el más reciente). Como el ASP marca por torneo, si un torneo aparece dos veces se marcan
    /// las dos filas.
    /// </summary>
    public static IReadOnlySet<int> TorneosQueSuman(IReadOnlyList<HistorialFila> filas, int torneosAverage) =>
        filas.Where(f => f.Cuenta)
            .OrderByDescending(f => f.Puntos.HasValue).ThenByDescending(f => f.Puntos)
            .ThenByDescending(f => f.FechaFin.HasValue).ThenByDescending(f => f.FechaFin)
            .Take(Math.Max(torneosAverage, 0))
            .Select(f => f.IdPrueba)
            .ToHashSet();
}
