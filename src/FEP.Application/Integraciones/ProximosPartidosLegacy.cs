using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de ProximosPartidos: partidos de una persona (por su <c>IdFicha</c>, aunque el parámetro se llame
/// <c>licjugador</c>) con la MISMA respuesta que la API antigua (ver docs/api-antigua/competicion-cuadros.md): pese al
/// nombre, los de los últimos 48 meses y los futuros; la ronda se arrastra de un partido a otro si no se reconoce.
/// </summary>
public sealed class ProximosPartidosLegacy(IPartidosJugadorRepository repositorio, IReloj reloj)
{
    public const string Correcto = "100";

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static RespuestaProximosPartidosLegacy Error(string estado) => new(estado, []);

    /// <summary>Partidos de la persona: primero aquellos en los que su inscripción es la pareja 2 y después la 1.</summary>
    public async Task<Resultado<RespuestaProximosPartidosLegacy>> PartidosAsync(string licjugador, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(licjugador, out var idFicha))
        {
            return Resultado<RespuestaProximosPartidosLegacy>.Invalido("licjugador", "licjugador debe ser un número.");
        }

        var (comoPareja2, comoPareja1) = await repositorio.PartidosAsync(idFicha, reloj.AhoraMadrid.DateTime.AddMonths(-48), ct).ConfigureAwait(false);
        var ronda = string.Empty;   // no se reinicia entre partidos (ni entre las dos consultas)
        var partidos = new List<PartidoLegacy>();
        foreach (var p in comoPareja2.Concat(comoPareja1))
        {
            ronda = Ronda(ronda, p.Cuadro, p.Nivel, p.Avance);
            partidos.Add(new PartidoLegacy(
                p.IdPrueba, LimpiarAsp.Rtrim(p.Torneo), ronda, FormatoVb.FechaCorta(p.Dia), p.Dia?.ToString("HH:mm", Inv) ?? string.Empty,
                LimpiarAsp.Rtrim(p.Lugar) is { Length: > 0 } lugar ? lugar : p.ClubTorneo ?? string.Empty,
                LimpiarAsp.Rtrim(p.Pista),
                p.HayOponente ? $"{p.OponenteJug1Nombre} {p.OponenteJug1Apellido1}-{p.OponenteJug2Nombre} {p.OponenteJug2Apellido1}" : string.Empty));
        }

        return Resultado<RespuestaProximosPartidosLegacy>.Ok(new(Correcto, partidos));
    }

    /// <summary>
    /// Ronda del partido como el ASP: en grupos y liguillas («Gru…», «Lig…», distinguiendo mayúsculas) el cuadro y la
    /// categoría (2ª–5ª); en el resto, la ronda (1 Final … 7 64s; otra, la ronda ANTERIOR completa), el cuadro (nada si es
    /// el Final, « consolación» si es la Consola) y la categoría o previa.
    /// </summary>
    public static string Ronda(string anterior, string? cuadro, int? nivel, int? avance)
    {
        if (cuadro is not null && (cuadro.StartsWith("Gru", StringComparison.Ordinal) || cuadro.StartsWith("Lig", StringComparison.Ordinal)))
        {
            return cuadro + (nivel is >= 2 and <= 5 ? $" {nivel}ª Categoría" : string.Empty);
        }

        var ronda = avance switch
        {
            1 => "Final", 2 => "Semifinal", 3 => "Cuartos", 4 => "Octavos", 5 => "16s", 6 => "32s", 7 => "64s",
            _ => anterior,
        };
        var nombreCuadro = LimpiarAsp.Rtrim(cuadro);
        ronda += nombreCuadro switch { "Final" => string.Empty, "Consola" => " consolación", _ => " " + nombreCuadro };
        return ronda + nivel switch
        {
            >= 1 and <= 10 => $" {nivel}ª Categoría",
            21 => " Previa",
            31 => " Pre-Previa",
            201 or 301 or 401 or 501 => $" Previa {nivel / 100}ª Categoría",
            _ => string.Empty,
        };
    }
}
