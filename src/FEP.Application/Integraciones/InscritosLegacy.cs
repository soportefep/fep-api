using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de los inscritos de un torneo: Inscritos, Listado_Insc, Listado_Eliminados y Coach_Autorizados, con la
/// MISMA respuesta que la API antigua (ver docs/api-antigua/competicion-cuadros.md). Listado_Insc sigue devolviendo los
/// datos personales de los jugadores y Listado_Eliminados el id de la operación de pago, como hoy (decisión pendiente).
/// Los parámetros ya llegan limpios (variante A) y comprobados por el controlador.
/// </summary>
public sealed class InscritosLegacy(IInscritosRepository repositorio, IDatosTorneoRepository desgloses, IReloj reloj)
{
    public const string Correcto = "100";

    /// <summary>Integrador para el que Listado_Insc usa el sorteo de previas y añade orden, cuadro y wildcard.</summary>
    public const int FederacionSorteo = 1004;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string Nombre(string? apellido1, string? nombre) => apellido1 + ", " + nombre;

    // ── Inscritos ─────────────────────────────────────────────────────────────────────────────────────

    public static RespuestaInscritosLegacy InscritosError(string estado) => new(estado, []);

    /// <summary>
    /// Parejas inscritas en un género y una categoría (si empieza por A, B, I, C, J o P) o en una categoría de liga
    /// (número; sin filtrar género), por puntos.
    /// </summary>
    public async Task<Resultado<RespuestaInscritosLegacy>> InscritosAsync(string id, string categoria, string genero, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(id, out var idPrueba))
        {
            return Resultado<RespuestaInscritosLegacy>.Invalido("id", "id debe ser un número.");
        }

        int? catLiga = null;
        if (categoria[0] is not ('A' or 'B' or 'I' or 'C' or 'J' or 'P'))
        {
            if (!CompeticionLegacy.Numero(categoria, out var numero))
            {
                return Resultado<RespuestaInscritosLegacy>.Invalido("Categoria", "Una categoría de liga debe ser un número.");
            }

            catLiga = numero;
        }

        var filas = await repositorio.InscritosAsync(idPrueba, genero, categoria, catLiga, ct).ConfigureAwait(false);
        return Resultado<RespuestaInscritosLegacy>.Ok(new(Correcto, [.. filas.Select(f =>
        {
            var sinPareja = f.Jug2Licencia is null or 0;   // con licencia NULL el ASP fallaba (CLng): aquí, sin pareja
            return new InscritoLegacy(
                f.IdInsc, FormatoVb.FechaCorta(f.FechaInscripcion), Nombre(f.Jug1Apellido1, f.Jug1Nombre),
                Ranking(f.SunpadJug1), IdSunpad(f.IdSunpadJug1), f.Jug1Fed ?? "-",
                sinPareja ? "Busca Pareja" : Nombre(f.Jug2Apellido1, f.Jug2Nombre),
                sinPareja ? null : Ranking(f.SunpadJug2), sinPareja ? null : IdSunpad(f.IdSunpadJug2), sinPareja ? "-" : f.Jug2Fed ?? "-",
                FormatoVb.Json(f.PtPareja));
        })]));
    }

    /// <summary><c>Replace(FormatNumber(Sunpad / 100, 2), ",", ".")</c>; vacío o NULL → <c>null</c>.</summary>
    private static decimal? Ranking(string? sunpad) =>
        decimal.TryParse(sunpad?.Trim(), NumberStyles.Float, Inv, out var valor)
            ? decimal.Round(valor / 100, 2, MidpointRounding.AwayFromZero) + 0.00m
            : null;

    /// <summary>Id de Sunpad tal cual: número, o texto si no lo es (hoy, JSON roto); vacío o NULL → <c>null</c>.</summary>
    private static object? IdSunpad(string? id) =>
        string.IsNullOrEmpty(id) ? null
        : long.TryParse(id, NumberStyles.AllowLeadingSign, Inv, out var numero) ? numero
        : id;

    // ── Listado_Insc ──────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Inscritos de un torneo con sus datos personales. Para la federación 1004: con la inscripción cerrada, en el orden
    /// del sorteo de previas (o todos sin orden si no hay sorteo), con su posición y el cuadro que le corresponde.
    /// </summary>
    public async Task<Resultado<ListadoInscritosLegacy>> ListadoAsync(string id, string categoria, string genero, int federacion, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(id, out var idPrueba))
        {
            return Resultado<ListadoInscritosLegacy>.Invalido("id", "id debe ser un número.");
        }

        // Torneo inexistente: el ASP fallaba (500); aquí, la lista vacía.
        var (existe, finInscripcion, _) = await repositorio.TorneoAsync(idPrueba, ct).ConfigureAwait(false);
        if (!existe)
        {
            return Resultado<ListadoInscritosLegacy>.Ok(new(Correcto, []));
        }

        var cerrado = finInscripcion is not { } fin || fin <= reloj.AhoraMadrid.DateTime;
        var sorteo = federacion == FederacionSorteo;
        var cat = categoria.Length == 0 ? null : categoria;
        var gen = genero.Length == 0 ? null : genero;

        IReadOnlyList<InscripcionFila> filas;
        if (sorteo && cerrado)
        {
            filas = await repositorio.SorteoAsync(idPrueba, ct).ConfigureAwait(false);
            if (filas.Count == 0)
            {
                filas = await repositorio.ListadoAsync(idPrueba, null, null, OrdenListadoInscritos.SinFiltros, ct).ConfigureAwait(false);
            }
        }
        else
        {
            filas = await repositorio.ListadoAsync(
                idPrueba, cat, gen, sorteo ? OrdenListadoInscritos.Puntos : OrdenListadoInscritos.CategoriaGeneroPuntos, ct).ConfigureAwait(false);
        }

        var tamanos = sorteo ? await desgloses.DesglosesAsync(idPrueba, ct).ConfigureAwait(false) : null;
        var lista = new List<InscritoListadoLegacy>(filas.Count);
        var cuadro = string.Empty;   // no se reinicia entre filas, como en el ASP
        var pos = 1;                 // tampoco al cambiar de género (el ASP lo intentaba y no lo conseguía)
        foreach (var f in filas)
        {
            if (tamanos is not null)
            {
                var desglose = tamanos.GetValueOrDefault((ReglasDatosTorneo.Clave(f.Genero), ReglasDatosTorneo.Clave(f.Categoria)))
                    ?? tamanos.GetValueOrDefault((ReglasDatosTorneo.Clave(f.Genero), "ABSOLUTO"));
                if (desglose is not null)
                {
                    cuadro = ReglasInscritos.Cuadro(pos, desglose) ?? cuadro;
                }
            }

            lista.Add(new InscritoListadoLegacy(
                f.IdInsc, FormatoVb.FechaHoraCorta(f.FechaInscripcion),
                f.Jug1Licencia?.ToString(Inv) ?? string.Empty, Nombre(f.Jug1Apellido1, f.Jug1Nombre), (double)(f.PtJug1 ?? 0),
                LimpiarAsp.Rtrim(f.Jug1Dni), LimpiarAsp.Rtrim(f.Jug1Telf), LimpiarAsp.Rtrim(f.Jug1Email), LimpiarAsp.Rtrim(f.Jug1FechaNac), f.Jug1Fed ?? "-",
                f.Jug2Licencia?.ToString(Inv) ?? string.Empty, Nombre(f.Jug2Apellido1, f.Jug2Nombre), (double)(f.PtJug2 ?? 0),
                LimpiarAsp.Rtrim(f.Jug2Dni), LimpiarAsp.Rtrim(f.Jug2Telf), LimpiarAsp.Rtrim(f.Jug2Email), LimpiarAsp.Rtrim(f.Jug2FechaNac), f.Jug2Fed ?? "-",
                FormatoVb.Json(f.PtPareja), LimpiarAsp.Rtrim(f.Categoria), LimpiarAsp.Rtrim(f.Genero), LimpiarAsp.Rtrim(f.Aleatorio),
                sorteo ? pos.ToString(Inv) : null,
                sorteo ? cuadro : null,
                sorteo ? (LimpiarAsp.Rtrim(f.Wildcard) == "S" ? "SI" : "NO") : null));
            pos++;
        }

        return Resultado<ListadoInscritosLegacy>.Ok(new(Correcto, lista));
    }

    // ── Listado_Eliminados ────────────────────────────────────────────────────────────────────────────

    public const string EliminadosCredenciales = "Error de autentificación";
    public const string EliminadosSinTorneo = "Selecciona un torneo";
    public const string EliminadosNinguno = "No hay inscripciones eliminadas";
    public const string EliminadosCorrecto = "OK";

    public static EliminadosLegacy EliminadosError(string estado) => new(estado, []);

    /// <summary>Inscripciones borradas de un torneo, la más reciente primero, con el id de la operación de pago.</summary>
    public async Task<Resultado<EliminadosLegacy>> EliminadosAsync(string idtorneo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(idtorneo, out var idPrueba))
        {
            return Resultado<EliminadosLegacy>.Invalido("idtorneo", "idtorneo debe ser un número.");
        }

        var filas = await repositorio.EliminadasAsync(idPrueba, ct).ConfigureAwait(false);
        if (filas.Count == 0)
        {
            return Resultado<EliminadosLegacy>.Ok(EliminadosError(EliminadosNinguno));
        }

        return Resultado<EliminadosLegacy>.Ok(new(EliminadosCorrecto, [.. filas.Select(f => new EliminadoLegacy(
            f.IdInsc, LimpiarAsp.Rtrim(f.Aleatorio), FormatoVb.FechaCorta(f.FechaInscripcion), FormatoVb.FechaCorta(f.ModFecha),
            Nombre(f.Jug1Apellido1, f.Jug1Nombre), Nombre(f.Jug2Apellido1, f.Jug2Nombre),
            string.IsNullOrEmpty(LimpiarAsp.Rtrim(f.IdTpv)) ? string.Empty : f.IdTpv!,
            f.PagoTpv == "0000" ? "SI" : "NO"))]));
    }

    // ── Coach_Autorizados ─────────────────────────────────────────────────────────────────────────────

    public const string CoachCredenciales = "Error de autentificación";
    public const string CoachSinTorneo = "Código del torneo no seleccionado";
    public const string CoachTorneoNoExiste = "No existe el torneo seleccionado";
    public const string CoachNinguno = "No hay coach acreditados";
    public const string CoachCorrecto = "OK";

    public static CoachAutorizadosLegacy CoachError(string estado) => new(estado, []);

    /// <summary>
    /// Técnicos acreditados en un torneo. El ASP solo llegaba a responder «OK» o «No hay coach acreditados» (el resto de
    /// sus mensajes acababan en error 500); aquí se responden todos.
    /// </summary>
    public async Task<Resultado<CoachAutorizadosLegacy>> CoachesAsync(string idtorneo, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(idtorneo, out var idPrueba))
        {
            return Resultado<CoachAutorizadosLegacy>.Invalido("idtorneo", "idtorneo debe ser un número.");
        }

        var (existe, _, anio) = await repositorio.TorneoAsync(idPrueba, ct).ConfigureAwait(false);
        if (!existe)
        {
            return Resultado<CoachAutorizadosLegacy>.Ok(CoachError(CoachTorneoNoExiste));
        }

        var filas = await repositorio.CoachesAsync(idPrueba, anio, ct).ConfigureAwait(false);
        return Resultado<CoachAutorizadosLegacy>.Ok(filas.Count == 0
            ? CoachError(CoachNinguno)
            : new(CoachCorrecto, [.. filas.Select(f => new CoachLegacy(f.IdLicencia, f.NombreCompleto ?? string.Empty))]));
    }
}
