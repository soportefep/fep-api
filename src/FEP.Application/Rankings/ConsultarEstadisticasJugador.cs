using FEP.Application.Comun;
using FEP.Contracts.Rankings;

namespace FEP.Application.Rankings;

/// <summary>
/// Estadísticas públicas de un jugador para la web nueva (origen: <c>Estadisticas.asp</c>): ficha deportiva, partidos,
/// sets y juegos del último año en el ranking único, última pareja, mejor resultado, evolución en el ranking único y
/// campeonatos por equipos. Nunca devuelve el DNI ni la fecha de nacimiento.
/// </summary>
public sealed class ConsultarEstadisticasJugador(IEstadisticasJugadorRepository repositorio, IReloj reloj)
{

    private static readonly string[] Rondas = ["Campeón", "Finalista", "Semifinalista", "Cuartos", "Octavos", "16's", "32's", "64's"];

    private static readonly string[] Niveles =
        ["Primera", "Segunda", "Tercera", "Cuarta", "Quinta", "Sexta", "Séptima", "Octava", "Novena", "Décima"];

    /// <summary>Estadísticas de un jugador; <c>null</c> si no existe (o está marcado como fallecido).</summary>
    public async Task<Resultado<EstadisticasJugadorDto?>> EstadisticasAsync(int licencia, CancellationToken ct)
    {
        if (licencia < 1)
        {
            return Resultado<EstadisticasJugadorDto?>.Invalido(nameof(licencia), "La licencia debe ser mayor que 0.");
        }

        if (await repositorio.EstadisticasAsync(licencia, ct).ConfigureAwait(false) is not { } d)
        {
            return Resultado<EstadisticasJugadorDto?>.Ok(null);
        }

        var f = d.Ficha;
        var edad = f.FechaNac is { } n ? reloj.HoyMadrid.Year - n.Year : (int?)null;
        var nombre = string.Join(' ', new[] { f.Nombre, f.Apellido1, f.Apellido2 }.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p!.Trim()));
        if (nombre.Length == 0)
        {
            nombre = f.NombreCompleto?.Trim() ?? string.Empty;
        }

        var (partidos, sets, juegos) = Balances(d.Parejas, d.Partidos);
        var ultima = d.Parejas.Where(p => !string.IsNullOrWhiteSpace(p.Companero))
            .OrderByDescending(p => p.FechaFin).ThenByDescending(p => p.IdPrueba).FirstOrDefault()?.Companero?.Trim();

        return Resultado<EstadisticasJugadorDto?>.Ok(new EstadisticasJugadorDto(
            f.Licencia,
            nombre,
            CategoriaPorEdad(edad),
            Recortado(f.ClubAutonomico),
            Recortado(f.ClubNacional),
            // Como la web actual, la de todos los que la tienen (FotosJugador).
            FotosJugador.De(f.Licencia, f.Foto),
            partidos, sets, juegos,
            ultima,
            MejorResultado(d.Cuadros),
            [.. d.Historico.OrderByDescending(h => h.Fecha).Take(12).OrderBy(h => h.Fecha)
                .Select(h => new EvolucionRankingDto(DateOnly.FromDateTime(h.Fecha), h.Posicion, h.Puntos))],
            [.. d.Equipos.OrderByDescending(e => e.Anio).ThenByDescending(e => e.FechaFin)
                .Select(e => new TorneoEquiposDto(
                    e.IdPrueba, e.Anio, e.Torneo?.Trim() ?? string.Empty, e.FechaFin is { } ff ? DateOnly.FromDateTime(ff) : null,
                    e.Juega?.Trim() == "S", e.Puntua?.Trim() == "S"))],
            d.Parejas.Select(p => p.IdPrueba).Distinct().Count(),
            Palmares(d.Cuadros),
            Companeros(d.Parejas),
            d.MejorPuesto is { } m ? new EvolucionRankingDto(DateOnly.FromDateTime(m.Fecha), m.Posicion, m.Puntos) : null));
    }

    /// <summary>
    /// Su mejor ronda en cada torneo y cuántas veces ha sido cada una, de campeón hacia abajo (dato nuevo: la web actual
    /// solo enseñaba la mejor). Las filas sin torneo cuentan cada una como un torneo.
    /// </summary>
    internal static IReadOnlyList<PalmaresDto> Palmares(IReadOnlyList<ResultadoCuadroFila> cuadros) =>
        [.. cuadros.Where(c => c.Avance is >= 0 and <= 7)
            .Select((c, i) => (Clave: c.IdPrueba ?? -1 - i, c.Avance))
            .GroupBy(c => c.Clave, c => c.Avance)
            .Select(g => g.Min())
            .GroupBy(a => a)
            .OrderBy(g => g.Key)
            .Select(g => new PalmaresDto(Rondas[g.Key], g.Count()))];

    /// <summary>Sus parejas más habituales (hasta 3): más torneos juntos y, a igualdad, la más reciente.</summary>
    internal static IReadOnlyList<CompaneroDto> Companeros(IReadOnlyList<ParejaTorneoFila> parejas) =>
        [.. parejas.Where(p => !string.IsNullOrWhiteSpace(p.Companero))
            .GroupBy(p => p.Companero!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => (Nombre: g.First().Companero!.Trim(), Torneos: g.Select(p => p.IdPrueba).Distinct().Count(), Ultimo: g.Max(p => p.FechaFin)))
            .OrderByDescending(c => c.Torneos).ThenByDescending(c => c.Ultimo)
            .Take(3)
            .Select(c => new CompaneroDto(c.Nombre, c.Torneos))];

    /// <summary>
    /// Categoría por edad en el año en curso, como la web actual (años cumplidos este año). Corrige sus huecos: de 24 a 34
    /// años, SENIOR (allí salía vacía), y a partir de 60, CAT-60 (allí, CAT-55). Sin fecha de nacimiento, <c>null</c>.
    /// </summary>
    internal static string? CategoriaPorEdad(int? edad) => edad switch
    {
        null or <= 0 => null,
        >= 60 => "CAT-60",
        >= 55 => "CAT-55",
        >= 50 => "CAT-50",
        >= 45 => "CAT-45",
        >= 40 => "CAT-40",
        >= 35 => "CAT-35",
        >= 24 => "SENIOR",
        >= 19 => "SUB-23",
        >= 17 => "JUNIOR",
        >= 15 => "CADETE",
        >= 13 => "INFANTIL",
        >= 11 => "ALEVIN",
        _ => "BENJAMIN",
    };

    /// <summary>
    /// Partidos, sets y juegos ganados y perdidos con la pareja de cada torneo, como Estadisticas.asp: el partido lo gana
    /// quien tiene <c>GanaPareja</c> = S; un set, quien hizo más juegos; los juegos solo cuentan en los sets con ganador.
    /// <c>null</c> si no ha jugado ningún partido.
    /// </summary>
    internal static (BalanceDto? Partidos, BalanceDto? Sets, BalanceDto? Juegos) Balances(
        IReadOnlyList<ParejaTorneoFila> parejas, IReadOnlyList<PartidoFila> partidos)
    {
        // Como el ASP, una pareja por torneo (la primera).
        var parejaDe = parejas.GroupBy(p => p.IdPrueba).ToDictionary(g => g.Key, g => g.OrderBy(p => p.NumPareja).First().NumPareja);
        int pg = 0, pp = 0, sg = 0, sp = 0, jg = 0, jp = 0;
        foreach (var p in partidos)
        {
            if (!parejaDe.TryGetValue(p.IdPrueba, out var pareja))
            {
                continue;
            }

            bool soy1;
            if (p.IdPareja1 == pareja)
            {
                soy1 = true;
            }
            else if (p.IdPareja2 == pareja)
            {
                soy1 = false;
            }
            else
            {
                continue;
            }

            if ((soy1 ? p.GanaPareja1 : p.GanaPareja2)?.Trim() == "S")
            {
                pg++;
            }
            else if ((soy1 ? p.GanaPareja2 : p.GanaPareja1)?.Trim() == "S")
            {
                pp++;
            }

            foreach (var (a, b) in new[] { (p.Set1Jug1, p.Set1Jug2), (p.Set2Jug1, p.Set2Jug2), (p.Set3Jug1, p.Set3Jug2) })
            {
                var mios = (soy1 ? a : b) ?? 0;
                var suyos = (soy1 ? b : a) ?? 0;
                if (mios == suyos)
                {
                    continue;
                }

                if (mios > suyos)
                {
                    sg++;
                }
                else
                {
                    sp++;
                }
                jg += mios;
                jp += suyos;
            }
        }

        static BalanceDto? B(int g, int p) => g + p == 0 ? null : new BalanceDto(g, p);
        return (B(pg, pp), B(sg, sp), B(jg, jp));
    }

    /// <summary>La mejor ronda en el mejor nivel (1 = Primera) y cuántas veces la alcanzó; <c>null</c> sin cuadros.</summary>
    internal static MejorResultadoDto? MejorResultado(IReadOnlyList<ResultadoCuadroFila> cuadros)
    {
        var validos = cuadros.Where(c => c.Avance is >= 0 and <= 7 && c.Nivel >= 1).ToList();
        if (validos.Count == 0)
        {
            return null;
        }

        var mejor = validos.OrderBy(c => c.Nivel).ThenBy(c => c.Avance).First();
        return new MejorResultadoDto(
            Rondas[mejor.Avance],
            mejor.Nivel <= Niveles.Length ? $"{Niveles[mejor.Nivel - 1]} Categoría" : null,
            validos.Count(c => c.Nivel == mejor.Nivel && c.Avance == mejor.Avance));
    }

    private static string? Recortado(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
