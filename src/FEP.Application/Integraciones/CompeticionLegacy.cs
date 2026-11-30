using System.Globalization;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de competición (calendario, torneos y categorías): mismas reglas y misma respuesta que la API antigua
/// (ver docs/api-antigua/competicion.md). Los parámetros ya llegan pasados por la <c>limpiar()</c> de su operación y
/// comprobados (no vacíos) por el controlador, que sigue el orden de cada .asp.
/// </summary>
public sealed class CompeticionLegacy(ICompeticionRepository repositorio, IReloj reloj)
{
    public const string Correcto = "100";
    public const string CredencialesIncorrectas = "001";

    /// <summary>Año de nacimiento que el ASP supone cuando no hay ficha o la fecha está vacía.</summary>
    public const int AnioSinFecha = 1930;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// Número escrito en un parámetro. VBScript y SQL Server aceptan espacios alrededor (la variante de <c>limpiar</c>
    /// puede no recortarlos); cualquier otra cosa hacía fallar el SQL (500) y aquí es un 400.
    /// </summary>
    public static bool Numero(string texto, out int numero) =>
        int.TryParse(texto, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite | NumberStyles.AllowLeadingSign, Inv, out numero);

    // ── Calendario ────────────────────────────────────────────────────────────────────────────────────

    public static CalendarioLegacy CalendarioError(string estado) => new(estado, []);

    /// <summary>
    /// Calendario de una federación y un año. 004 si la federación no existe; 100 aunque no haya pruebas.
    /// <paramref name="categoria"/> vacía o «-» = todas.
    /// </summary>
    public async Task<Resultado<CalendarioLegacy>> CalendarioAsync(string anyo, string fed, string categoria, CancellationToken ct)
    {
        if (!Numero(fed, out var idFederacion))
        {
            return Resultado<CalendarioLegacy>.Invalido("Fed", "Fed debe ser un número.");
        }

        if (!await repositorio.FederacionExisteAsync(idFederacion, ct).ConfigureAwait(false))
        {
            return Resultado<CalendarioLegacy>.Ok(CalendarioError("004"));
        }

        // SUPUESTO: Año numérico en la BD (el ASP lo pone entre comillas; un texto no numérico daba error de conversión).
        if (!Numero(anyo, out var anio))
        {
            return Resultado<CalendarioLegacy>.Invalido("anyo", "anyo debe ser un número.");
        }

        var filas = await repositorio.CalendarioAsync(idFederacion, anio, categoria is "" or "-" ? null : categoria, ct).ConfigureAwait(false);
        return Resultado<CalendarioLegacy>.Ok(new CalendarioLegacy(Correcto, [.. filas.Select(f => new PruebaCalendarioLegacy(
            FormatoVb.FechaCorta(f.FechaIni), FormatoVb.FechaCorta(f.FechaFin), f.Campeonato ?? string.Empty, f.Sede ?? string.Empty, f.Categoria ?? string.Empty))]));
    }

    // ── Listado_Torneos ───────────────────────────────────────────────────────────────────────────────

    public static ListadoTorneosLegacy TorneosError(string estado) => new(estado, []);

    /// <summary>
    /// Torneos visibles de una federación (por defecto, la de las credenciales) y una temporada (por defecto 0).
    /// <c>tipo=LIGAS</c> → ligas por equipos. Sin resultados → 002.
    /// </summary>
    public async Task<Resultado<ListadoTorneosLegacy>> TorneosAsync(
        string fed, int federacionCredenciales, string temporada, string modalidad, string tipo, CancellationToken ct)
    {
        var idFederacion = federacionCredenciales;
        if (fed.Length > 0 && !Numero(fed, out idFederacion))
        {
            return Resultado<ListadoTorneosLegacy>.Invalido("Fed", "Fed debe ser un número.");
        }

        var anio = 0;
        if (temporada.Length > 0 && !Numero(temporada, out anio))
        {
            return Resultado<ListadoTorneosLegacy>.Invalido("temporada", "temporada debe ser un número.");
        }

        var liga = tipo == "LIGAS" ? "S" : "N";
        var tipoTorneo = tipo == "LIGAS" ? "EQUIPOS" : tipo;
        var filas = await repositorio.TorneosAsync(new FiltroTorneos(
            idFederacion, anio, liga, modalidad is "" or "-" ? null : modalidad, tipoTorneo is "" or "-" ? null : tipoTorneo), ct).ConfigureAwait(false);
        if (filas.Count == 0)
        {
            return Resultado<ListadoTorneosLegacy>.Ok(TorneosError("002"));
        }

        return Resultado<ListadoTorneosLegacy>.Ok(new ListadoTorneosLegacy(Correcto, [.. filas.Select(f => new TorneoListadoLegacy(
            f.IdPrueba, LimpiarAsp.Rtrim(f.Torneo), FormatoVb.FechaCorta(f.FechaInicio), FormatoVb.FechaCorta(f.FechaFin),
            FormatoVb.FechaHoraCorta(f.FechaInscripcion), LimpiarAsp.Rtrim(f.Club), LimpiarAsp.Rtrim(f.Ciudad),
            LimpiarAsp.Rtrim(f.ModalidadTorneo), LimpiarAsp.Rtrim(f.TipoTorneo)))]));
    }

    // ── Categorias_Torneo ─────────────────────────────────────────────────────────────────────────────

    public static CategoriasTorneoLegacy CategoriasError(string estado) => new(estado, []);

    /// <summary>
    /// Categorías de un torneo en las que encajan por año de nacimiento una o dos licencias. Torneo inexistente o
    /// borrado → 004; ninguna categoría → 005.
    /// </summary>
    public async Task<Resultado<CategoriasTorneoLegacy>> CategoriasAsync(string id, string jug1, string jug2, CancellationToken ct)
    {
        if (!Numero(id, out var idPrueba))
        {
            return Resultado<CategoriasTorneoLegacy>.Invalido("id", "id debe ser un número.");
        }

        if (!await repositorio.TorneoExisteAsync(idPrueba, ct).ConfigureAwait(false))
        {
            return Resultado<CategoriasTorneoLegacy>.Ok(CategoriasError("004"));
        }

        var licencia2 = 0;
        if (!Numero(jug1, out var licencia1) || (jug2.Length > 0 && !Numero(jug2, out licencia2)))
        {
            return Resultado<CategoriasTorneoLegacy>.Invalido("Jug1_lic", "Jug1_lic y Jug2_lic deben ser números.");
        }

        // Como el ASP: los dos si ambos son distintos de 0; si no, el 1 si no es 0; si no, el 2 (que puede ser 0).
        IReadOnlyList<int> licencias = licencia1 != 0 && licencia2 != 0 ? [licencia1, licencia2]
            : licencia1 != 0 ? [licencia1]
            : [licencia2];
        var anios = new List<int>(licencias.Count);
        foreach (var licencia in licencias)
        {
            anios.Add(await AnioNacimientoAsync(licencia, ct).ConfigureAwait(false));
        }

        var filas = await repositorio.CategoriasPorEdadAsync(idPrueba, anios, ct).ConfigureAwait(false);
        if (filas.Count == 0)
        {
            return Resultado<CategoriasTorneoLegacy>.Ok(CategoriasError("005"));
        }

        return Resultado<CategoriasTorneoLegacy>.Ok(new CategoriasTorneoLegacy(Correcto, [.. filas.Select(f => new CategoriaTorneoLegacy(
            LimpiarAsp.Rtrim(f.Tipo),
            LimpiarAsp.Rtrim(f.Descripcion) is { Length: > 0 } descripcion ? descripcion : LimpiarAsp.Rtrim(f.Tipo)))]));
    }

    /// <summary>
    /// Año de nacimiento como lo calcula el ASP: sin ficha o con fecha «» → 1930. Con fecha NULL el ASP dejaba el SQL
    /// con un valor vacío, que SQL Server toma como 0 (con dos jugadores) o rompía (500, con uno): aquí, 0 en los dos.
    /// </summary>
    private async Task<int> AnioNacimientoAsync(int licencia, CancellationToken ct) =>
        await repositorio.NacimientoAsync(licencia, ct).ConfigureAwait(false) switch
        {
            null or { Vacia: true } => AnioSinFecha,
            { Anio: { } anio } => anio,
            _ => 0,
        };

    // ── TorneosFinalizadosJugador ─────────────────────────────────────────────────────────────────────

    public static TorneosFinalizadosLegacy FinalizadosError(string estado) => new(estado, []);

    /// <summary>
    /// Torneos de parejas terminados de la federación del jugador (la de su licencia más reciente) y de la FEP,
    /// paginados. Como el ASP, NO filtra por el jugador. Licencia sin licencia de jugador → 007. La página vacía
    /// (el ASP daba un error de ADO) devuelve 100 sin torneos.
    /// </summary>
    public async Task<Resultado<TorneosFinalizadosLegacy>> FinalizadosAsync(string licjugador, string limit, string page, CancellationToken ct)
    {
        if (!Numero(licjugador, out var licencia))
        {
            return Resultado<TorneosFinalizadosLegacy>.Invalido("licjugador", "licjugador debe ser un número.");
        }

        if (await repositorio.FederacionDeJugadorAsync(licencia, ct).ConfigureAwait(false) is not { } idFederacion)
        {
            return Resultado<TorneosFinalizadosLegacy>.Ok(FinalizadosError("007"));
        }

        if (!Numero(limit, out var limite) || limite < 1 || !Numero(page, out var pagina) || pagina < 1)
        {
            return Resultado<TorneosFinalizadosLegacy>.Invalido("limit", "limit y page deben ser números mayores que 0.");
        }

        var (_, filas) = await repositorio.FinalizadosAsync(
            idFederacion, reloj.AhoraMadrid.DateTime, (int)Math.Min((long)(pagina - 1) * limite, int.MaxValue), limite, ct).ConfigureAwait(false);
        return Resultado<TorneosFinalizadosLegacy>.Ok(new TorneosFinalizadosLegacy(Correcto, [.. filas.Select(f => new TorneoFinalizadoLegacy(
            f.IdPrueba, LimpiarAsp.Rtrim(f.Torneo), LimpiarAsp.Rtrim(f.Club), FormatoVb.FechaCorta(f.FechaInicio), FormatoVb.FechaCorta(f.FechaFin)))]));
    }
}
