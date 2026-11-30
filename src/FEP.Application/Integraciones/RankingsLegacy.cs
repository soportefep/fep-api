using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Rankings;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de rankings: mismas reglas y misma respuesta que la API antigua (ver docs/api-antigua/rankings.md),
/// incluida la alteración de los textos con <see cref="LimpiarAsp"/> y los estados de cada operación (códigos o textos).
/// El orden de comprobación de cada operación (parámetros y credenciales) lo sigue el controlador.
/// </summary>
public sealed class RankingsLegacy(IRankingsRepository repositorio)
{
    public const string Correcto = "100";
    public const string CredencialesIncorrectas = "001";
    public const string FaltaParametro = "002";

    private const VarianteLimpiar A = VarianteLimpiar.A;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>Texto de un parámetro pasado por <c>limpiar()</c> (variante A, la de todas menos RankingFinal).</summary>
    public static string Parametro(string? valor) => LimpiarAsp.Texto(valor, A);

    private static bool Numero(string texto, out int numero) =>
        int.TryParse(texto, NumberStyles.AllowLeadingSign, Inv, out numero);

    // ── RankingFed ────────────────────────────────────────────────────────────────────────────────────

    public static RankingFedLegacy FedSinDatos(string estado) => new(estado, []);

    /// <summary>Rankings de una federación. <paramref name="federacion"/> ya viene limpio y no vacío.</summary>
    public async Task<Resultado<RankingFedLegacy>> FedAsync(string federacion, CancellationToken ct)
    {
        if (!Numero(federacion, out var idFederacion))
        {
            return Resultado<RankingFedLegacy>.Invalido("federacion", "federacion debe ser un número.");
        }

        var tipos = await repositorio.TiposAsync(idFederacion, ct).ConfigureAwait(false);
        return Resultado<RankingFedLegacy>.Ok(new RankingFedLegacy(Correcto, [.. tipos.Select(t => new RankingFedItemLegacy(
            t.TipoRanking, LimpiarAsp.Rtrim(t.Modalidad), t.Genero ?? string.Empty, LimpiarAsp.Rtrim(t.Categoria), LimpiarAsp.Rtrim(t.Ranking)))]));
    }

    // ── CategoriasRanking ─────────────────────────────────────────────────────────────────────────────

    public static CategoriasRankingLegacy CategoriasSinDatos(string estado) => new(estado, []);

    /// <summary>Rankings en los que aparece un jugador. <paramref name="licencia"/> ya viene limpia y no vacía.</summary>
    public async Task<Resultado<CategoriasRankingLegacy>> CategoriasAsync(string licencia, CancellationToken ct)
    {
        if (!Numero(licencia, out var lic))
        {
            return Resultado<CategoriasRankingLegacy>.Invalido("licjugador", "licjugador debe ser un número.");
        }

        var tipos = await repositorio.TiposDeJugadorAsync(lic, ct).ConfigureAwait(false);
        return Resultado<CategoriasRankingLegacy>.Ok(new CategoriasRankingLegacy(Correcto, [.. tipos.Select(t => new CategoriaRankingLegacy(
            t.TipoRanking, t.IdFederacion, LimpiarAsp.Rtrim(t.Modalidad), LimpiarAsp.Rtrim(t.Categoria), LimpiarAsp.Rtrim(t.Ranking)))]));
    }

    // ── RankingFinal ──────────────────────────────────────────────────────────────────────────────────

    public static RankingFinalLegacy FinalSinDatos(string estado) => new(estado, []);

    /// <summary>Clasificación. <paramref name="numRanking"/> y <paramref name="federacion"/> ya vienen limpios y no vacíos.</summary>
    public async Task<Resultado<RankingFinalLegacy>> FinalAsync(string numRanking, string federacion, string? provincia, CancellationToken ct)
    {
        if (!Numero(numRanking, out var tipo))
        {
            return Resultado<RankingFinalLegacy>.Invalido("NumRanking", "NumRanking debe ser un número.");
        }

        if (!Numero(federacion, out var idFederacion))
        {
            return Resultado<RankingFinalLegacy>.Invalido("Federacion", "Federacion debe ser un número.");
        }

        var prov = Parametro(provincia);
        var idProvincia = 0;
        if (prov.Length > 0 && !Numero(prov, out idProvincia))
        {
            return Resultado<RankingFinalLegacy>.Invalido("provincia", "provincia debe ser un número.");
        }

        var (club, ficha) = ReglasRankings.FiltroProvincia(idFederacion, idProvincia);
        var puestos = await repositorio.ClasificacionAsync(idFederacion, ReglasRankings.Tipos(idFederacion, tipo), club, ficha, ct)
            .ConfigureAwait(false);
        var posiciones = idProvincia > 0 ? ReglasRankings.PosicionesProvinciales(puestos) : [.. puestos.Select(p => p.Posicion)];

        return Resultado<RankingFinalLegacy>.Ok(new RankingFinalLegacy(Correcto, [.. puestos.Select((p, i) => new PuestoFinalLegacy(
            posiciones[i],
            p.Dni is null ? string.Empty : LimpiarAsp.Texto(p.Dni.TrimEnd(' '), VarianteLimpiar.E),
            LimpiarAsp.Texto(p.NombreCompleto, VarianteLimpiar.E),
            p.TorneosJugador,
            FormatoVb.Json(p.PuntosTotal),
            p.Torneos,
            FormatoVb.Json(p.Puntos)))]));
    }

    // ── RankingTorneo ─────────────────────────────────────────────────────────────────────────────────

    public static RankingTorneoLegacy TorneoSinDatos(string estado) => new(estado, []);

    /// <summary>
    /// Puntos de un torneo. <paramref name="numRanking"/> y <paramref name="federacion"/> ya vienen limpios y no vacíos.
    /// Sin <c>idtorneo</c> el ASP daba un error 500: aquí, el 002 que usa para los demás parámetros.
    /// </summary>
    public async Task<Resultado<RankingTorneoLegacy>> TorneoAsync(string numRanking, string federacion, string? idTorneo, CancellationToken ct)
    {
        var torneo = Parametro(idTorneo);
        if (torneo.Length == 0)
        {
            return Resultado<RankingTorneoLegacy>.Ok(TorneoSinDatos(FaltaParametro));
        }

        if (!Numero(numRanking, out var tipo) || !Numero(federacion, out var idFederacion) || !Numero(torneo, out var idPrueba))
        {
            return Resultado<RankingTorneoLegacy>.Invalido("NumRanking", "NumRanking, Federacion e idtorneo deben ser números.");
        }

        var filas = await repositorio.PuntosTorneoAsync(idPrueba, idFederacion, tipo, ct).ConfigureAwait(false);
        return Resultado<RankingTorneoLegacy>.Ok(new RankingTorneoLegacy(Correcto, [.. filas.Select(f => new PuntosTorneoLegacy(
            long.TryParse(LimpiarAsp.Texto(f.Licencia.ToString(Inv), A), NumberStyles.AllowLeadingSign, Inv, out var lic) ? lic : null,
            LimpiarAsp.Texto(f.NombreCompleto, A),
            LimpiarAsp.Rtrim(f.Ronda),
            FormatoVb.Json(f.Puntos),
            LimpiarAsp.Rtrim(f.Extra),
            LimpiarAsp.Rtrim(f.Obs)))]));
    }

    // ── RankingHistorial ──────────────────────────────────────────────────────────────────────────────

    public const string HistorialCorrecto = "OK";
    public const string HistorialCredenciales = "Error de autentificación";
    public const string HistorialSinLicencia = "Introduce una licencia de jugador/a";
    public const string HistorialSinRanking = "Introduce un número de ranking";

    public static RankingHistorialLegacy HistorialSinDatos(string estado) => new(estado, []);

    /// <summary>
    /// Torneos de un jugador en un ranking y cuáles suman, calculado en memoria (el ASP lo calculaba escribiendo en
    /// <c>SFEP_Aux_RankingsListados</c> en cada consulta). Los dos parámetros ya vienen limpios y no vacíos.
    /// </summary>
    public async Task<Resultado<RankingHistorialLegacy>> HistorialAsync(string licencia, string numRanking, CancellationToken ct)
    {
        if (!Numero(licencia, out var lic) || !Numero(numRanking, out var tipo))
        {
            return Resultado<RankingHistorialLegacy>.Invalido("licjugador", "licjugador y NumRanking deben ser números.");
        }

        // Sin licencia de jugador el ASP fallaba (500): aquí, «OK» sin torneos.
        if (await repositorio.FederacionDeJugadorAsync(lic, ct).ConfigureAwait(false) is not { } idFederacion)
        {
            return Resultado<RankingHistorialLegacy>.Ok(HistorialSinDatos(HistorialCorrecto));
        }

        var (filas, torneosAverage) = await repositorio.HistorialAsync(lic, tipo, idFederacion, ct).ConfigureAwait(false);
        var suman = ReglasRankings.TorneosQueSuman(filas, torneosAverage);

        // Orden final por fecha de fin descendente (sin fecha, al final). Con fecha nula, el ASP repetía el mes anterior.
        var mes = string.Empty;
        var resultados = new List<ResultadoHistorialLegacy>(filas.Count);
        foreach (var f in filas.OrderByDescending(f => f.FechaFin.HasValue).ThenByDescending(f => f.FechaFin))
        {
            if (f.FechaFin is { } fecha)
            {
                mes = FormatoVb.Mes(fecha.Month);
            }

            resultados.Add(new ResultadoHistorialLegacy(
                f.Anio, mes, LimpiarAsp.Rtrim(f.Torneo), LimpiarAsp.Rtrim(f.Ronda), LimpiarAsp.Rtrim(f.Extra),
                FormatoVb.Json(f.Puntos), LimpiarAsp.Rtrim(f.Obs), suman.Contains(f.IdPrueba) ? "S" : "N"));
        }

        return Resultado<RankingHistorialLegacy>.Ok(new RankingHistorialLegacy(HistorialCorrecto, resultados));
    }

    // ── Ranking_FEP ───────────────────────────────────────────────────────────────────────────────────

    public const string FepSinRanking = "003";
    public const string FepSinDatos = "005";

    public static RankingFepErrorLegacy FepError(string estado) => new(estado, []);

    /// <summary>
    /// Clasificación de un ranking de la FEP. <paramref name="ranking"/> ya viene limpio y no vacío. Sin filas el ASP
    /// pretendía devolver 005 pero fallaba (500): aquí, el 005 con la misma forma y los datos vacíos.
    /// </summary>
    public async Task<Resultado<RankingFepLegacy>> FepAsync(string ranking, CancellationToken ct)
    {
        if (!Numero(ranking, out var tipo))
        {
            return Resultado<RankingFepLegacy>.Invalido("ranking", "ranking debe ser un número.");
        }

        var puestos = await repositorio.ClasificacionFepAsync(tipo, ct).ConfigureAwait(false);
        if (puestos.Count == 0)
        {
            return Resultado<RankingFepLegacy>.Ok(new RankingFepLegacy(FepSinDatos, ranking, string.Empty, string.Empty, []));
        }

        return Resultado<RankingFepLegacy>.Ok(new RankingFepLegacy(
            Correcto, ranking, puestos[0].Ranking ?? string.Empty, FormatoVb.Fecha(puestos[0].FechaAct),
            [.. puestos.Select(p => new DeportistaFepLegacy(
                p.NumLicencia.ToString(Inv), p.Nombre ?? string.Empty, p.Apellido1 ?? string.Empty, p.Apellido2 ?? string.Empty,
                p.Posicion?.ToString(Inv) ?? string.Empty, p.TorneosJugador?.ToString(Inv) ?? string.Empty,
                FormatoVb.Numero(p.PuntosTotal), p.Torneos?.ToString(Inv) ?? string.Empty, FormatoVb.Numero(p.Puntos)))]));
    }

    // ── FCP_Rnk_FEP ───────────────────────────────────────────────────────────────────────────────────

    public const string UnicoSinGenero = "Selecciona el género";
    public const string UnicoSinCategoria = "Selecciona la categoría";
    public const string UnicoCredenciales = "Fallo de autentificación";
    public const string UnicoSinDatos = "Ranking no generado";

    public static RankingUnicoErrorLegacy UnicoError(string estado) => new(estado, []);

    /// <summary>Tipo de ranking único de la FEP de una categoría de edad y un género («M» = masculino; otro, femenino).</summary>
    public static int? TipoUnico(string categoria, string genero)
    {
        int? baseTipo = categoria switch
        {
            "ABSOLUTO" => 10000,
            "BENJAMIN" => 8000,
            "ALEVIN" => 7000,
            "INFANTIL" => 6000,
            "CADETE" => 5000,
            "JUNIOR" => 4000,
            _ => null,
        };
        return baseTipo + (genero == "M" ? 0 : 1);
    }

    /// <summary>
    /// Ranking único con los torneos que suman de cada jugador. Correcto: un ARRAY de puestos; sin datos, un objeto con
    /// el estado. Categoría desconocida (hoy, SQL roto y error 500): 400. Los dos parámetros ya vienen limpios y no vacíos.
    /// </summary>
    public async Task<Resultado<object>> UnicoAsync(string genero, string categoria, CancellationToken ct)
    {
        if (TipoUnico(categoria, genero) is not { } tipo)
        {
            return Resultado<object>.Invalido("cat", "cat debe ser ABSOLUTO, BENJAMIN, ALEVIN, INFANTIL, CADETE o JUNIOR.");
        }

        var (puestos, torneos) = await repositorio.RankingUnicoAsync(tipo, ct).ConfigureAwait(false);
        if (puestos.Count == 0)
        {
            return Resultado<object>.Ok(UnicoError(UnicoSinDatos));
        }

        var porJugador = torneos.ToLookup(t => t.IdJugador);
        IReadOnlyList<PuestoUnicoLegacy> lista = [.. puestos.Select(p => new PuestoUnicoLegacy(
            p.Posicion,
            p.NumLicencia,
            NumeroTerritorial(p.NumTerritorial),
            p.NombreCompleto ?? string.Empty,
            p.TorneosJugador,
            FormatoVb.SinDecimales(p.PuntosTotal),
            p.Torneos,
            FormatoVb.SinDecimales(p.Puntos),
            [.. porJugador[p.NumLicencia].Select(t => new TorneoUnicoLegacy(
                LimpiarAsp.Texto(t.Torneo, A), FormatoVb.FechaCorta(t.FechaFin), FormatoVb.SinDecimales(t.Puntos), t.Obs ?? string.Empty))]))];
        return Resultado<object>.Ok(lista);
    }

    private static object NumeroTerritorial(string? valor) =>
        string.IsNullOrEmpty(valor) ? 0L
        : long.TryParse(valor, NumberStyles.AllowLeadingSign, Inv, out var numero) ? numero
        : valor;
}
