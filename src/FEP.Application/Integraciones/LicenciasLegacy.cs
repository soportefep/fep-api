using System.Globalization;
using System.Text.Json;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Application.Licencias;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de licencias (lectura): Datos_Ficha, Info_Jugador, Jugadores, Precios_Licencias, Tarifas,
/// API_NumFEP_Cat y usuarioRegistrado, con la MISMA respuesta que la API antigua (ver docs/api-antigua/licencias.md).
/// Decisiones del 30/11/2026: Datos_Ficha igual que hoy (con todos los datos personales y bancarios) pero sin escribir en
/// la BD ni llamar a Sunpad; Jugadores igual que hoy pero sin inyección SQL. Los parámetros ya llegan limpios y
/// comprobados por el controlador.
/// </summary>
public sealed class LicenciasLegacy(ILicenciasRepository repositorio, INivelJuego nivelJuego, IReloj reloj)
{
    public const string Correcto = "100";
    public const string Fallo = "001";
    public const string FaltanDatos = "002";
    public const string SinDatos = "003";
    public const string FichaInexistente = "007";

    private const string UrlFotos = "https://www.padelfederacion.es/Gestion/Fotos/";
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private int AnioActual => reloj.AhoraMadrid.Year;

    private static Resultado<T> NoNumero<T>(string campo) => Resultado<T>.Invalido(campo, campo + " debe ser un número.");

    // ── Datos_Ficha ───────────────────────────────────────────────────────────────────────────────────

    public static FichaErrorLegacy FichaError(string estado) => new(estado, []);

    /// <summary>
    /// Ficha completa de una licencia (de cualquier federación, como hoy) con su licencia de jugador del año. Sin escribir
    /// <c>ClubLicenciaOriginal</c> (Ficha.asp lo rellenaba al consultar). Federación, provincia, nacionalidades o precio
    /// NULL (hoy, 500 o JSON roto): <c>null</c>.
    /// </summary>
    public async Task<Resultado<object>> FichaAsync(string numLicencia, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(numLicencia, out var licencia))
        {
            return NoNumero<object>("NumLicencia");
        }

        var (f, l, rankings) = await repositorio.FichaAsync(licencia, AnioActual, ct).ConfigureAwait(false);
        if (f is null)
        {
            return Resultado<object>.Ok(FichaError(FichaInexistente));
        }

        var (nivel, recreativa) = await nivelJuego.ConsultarAsync(f.LicenciaJugador, ct).ConfigureAwait(false);
        var idClub = LimpiarAsp.Rtrim(l?.ClubLicencia);
        var club = LimpiarAsp.Rtrim(l?.Club);
        int? federacion = l is null ? 0 : l.Federacion;
        return Resultado<object>.Ok(new FichaLegacy(Correcto, new FichaDatosLegacy(
            f.LicenciaJugador,
            LimpiarAsp.Rtrim(f.Nombre), LimpiarAsp.Rtrim(f.Apellido1), LimpiarAsp.Rtrim(f.Apellido2),
            l?.FechaFinLicencia1 is { } fin && fin.Date != new DateTime(1900, 1, 1) ? "Semanal" : "Anual",
            l is null ? "N" : l.Tramitado ?? string.Empty,
            recreativa,
            idClub, club,
            l is { ClubNacionalExiste: true } ? LimpiarAsp.Rtrim(l.ClubNacional) : idClub,
            l is { ClubNacionalExiste: true } ? LimpiarAsp.Rtrim(l.ClubNacionalNombre) : club,
            l is not null && string.IsNullOrEmpty(l.TorneoAut) ? "S" : "N",
            federacion,
            LimpiarAsp.Rtrim(f.Dni), FormatoVb.Fecha(f.FechaNac), f.Genero ?? string.Empty,
            LimpiarAsp.Rtrim(f.Domicilio), LimpiarAsp.Rtrim(f.Localidad), LimpiarAsp.Rtrim(f.CP),
            f.Provincia,
            l is null ? 0 : FormatoVb.Json(l.Precio),
            federacion == 14 ? f.NumSip ?? string.Empty : null,
            [.. rankings.Select(r => new RankingFichaLegacy(LimpiarAsp.Rtrim(r.Ranking), FormatoVb.SinDecimales(r.Posicion), FormatoVb.SinDecimales(r.Puntos)))],
            nivel,
            f.Nacionalidad, f.SegundaNacionalidad,
            f.Discapacitado == "S",
            new DatosPagoLegacy(LimpiarAsp.Rtrim(f.Iban), LimpiarAsp.Rtrim(f.Banco), LimpiarAsp.Rtrim(f.Oficina), LimpiarAsp.Rtrim(f.DC), LimpiarAsp.Rtrim(f.Cuenta)),
            LimpiarAsp.Rtrim(f.Movil),
            UrlFotos + (f.Foto == "N" ? "0" : f.LicenciaJugador.ToString(Inv)) + ".jpg",
            LimpiarAsp.Rtrim(f.Email))));
    }

    // ── Info_Jugador ──────────────────────────────────────────────────────────────────────────────────

    public static InfoJugadorErrorLegacy InfoJugadorError(string estado) => new(estado, new ObjetoVacioLegacy());

    /// <summary>Datos básicos de una licencia (con DNI, fecha de nacimiento y email, como hoy). Fecha NULL (hoy, 500): vacía.</summary>
    public async Task<Resultado<object>> InfoJugadorAsync(string numLicencia, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(numLicencia, out var licencia))
        {
            return NoNumero<object>("numlicencia");
        }

        var (j, tieneFederacion, federacion) = await repositorio.JugadorAsync(licencia, ct).ConfigureAwait(false);
        return Resultado<object>.Ok(j is null
            ? InfoJugadorError("No existe este número de licencia")
            : new InfoJugadorLegacy("OK", new JugadorInfoLegacy(
                licencia, LimpiarAsp.Rtrim(j.Nombre), LimpiarAsp.Rtrim(j.Apellido1), LimpiarAsp.Rtrim(j.Apellido2), LimpiarAsp.Rtrim(j.Dni),
                FormatoVb.FechaCorta(j.FechaNac), LimpiarAsp.Rtrim(j.Email), j.Genero ?? string.Empty,
                tieneFederacion ? federacion ?? string.Empty : "-")));
    }

    // ── Jugadores ─────────────────────────────────────────────────────────────────────────────────────

    public static JugadoresErrorLegacy JugadoresError(string estado) => new(estado, new ObjetoVacioLegacy());

    /// <summary>
    /// Lee los filtros del cuerpo JSON como el ASP (claves que distinguen mayúsculas; <c>null</c> = sin filtro). Cuerpo
    /// vacío o no JSON, provincias/federación/años/página que no son números (hoy, 500 o inyección SQL): 400. Una clave
    /// ausente cuenta como <c>null</c>.
    /// </summary>
    public Resultado<FiltroJugadores> LeerFiltroJugadores(string cuerpo)
    {
        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(string.IsNullOrWhiteSpace(cuerpo) ? "x" : cuerpo);
        }
        catch (JsonException)
        {
            return Resultado<FiltroJugadores>.Invalido("cuerpo", "El cuerpo debe ser un objeto JSON con los filtros.");
        }

        using (documento)
        {
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object)
            {
                return Resultado<FiltroJugadores>.Invalido("cuerpo", "El cuerpo debe ser un objeto JSON con los filtros.");
            }

            string? Texto(string clave) =>
                raiz.TryGetProperty(clave, out var v) ? v.ValueKind switch
                {
                    JsonValueKind.Null => null,
                    JsonValueKind.String => v.GetString(),
                    _ => v.GetRawText(),
                } : null;

            bool Entero(string clave, out int? valor)
            {
                valor = null;
                var texto = Texto(clave);
                if (texto is null)
                {
                    return true;
                }

                if (CompeticionLegacy.Numero(texto, out var n))
                {
                    valor = n;
                    return true;
                }

                return false;
            }

            List<int>? provincias = null;
            if (raiz.TryGetProperty("provincias", out var p) && p.ValueKind != JsonValueKind.Null)
            {
                if (p.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
                {
                    return NoNumero<FiltroJugadores>("provincias");
                }

                provincias = [];
                foreach (var trozo in (p.ValueKind == JsonValueKind.String ? p.GetString()! : p.GetRawText()).Split(','))
                {
                    if (!CompeticionLegacy.Numero(trozo, out var id))
                    {
                        return NoNumero<FiltroJugadores>("provincias");
                    }

                    provincias.Add(id);
                }
            }

            if (!Entero("anyoMin", out var anioMin) || !Entero("anyoMax", out var anioMax))
            {
                return NoNumero<FiltroJugadores>("anyoMin");
            }

            if (!Entero("idFederacion", out var idFederacion))
            {
                return NoNumero<FiltroJugadores>("idFederacion");
            }

            if (!Entero("limit", out var limite) || limite <= 0 || !Entero("page", out var pagina) || pagina <= 0)
            {
                return Resultado<FiltroJugadores>.Invalido("limit", "limit y page deben ser números mayores que 0.");
            }

            return Resultado<FiltroJugadores>.Ok(new FiltroJugadores(
                Texto("genero")?.ToUpperInvariant(), provincias, Texto("renovadojug")?.ToUpperInvariant(),
                anioMin, anioMax, anioMin is not null || anioMax is not null, idFederacion, Texto("Busqueda"),
                Texto("orderBy")?.ToUpperInvariant(), Texto("orderDirection")?.ToUpperInvariant() == "DESC",
                limite ?? 100000, pagina ?? 1, AnioActual));
        }
    }

    /// <summary>
    /// Una página de personas con licencia (de cualquier federación, con DNI, fecha de nacimiento, domicilio y email, como
    /// hoy), con los textos pasados por la variante I de <c>limpiar</c>, como hoy.
    /// </summary>
    public async Task<object> JugadoresAsync(FiltroJugadores filtro, CancellationToken ct)
    {
        if (filtro.AnioMin is { } min && filtro.AnioMax is { } max && min >= max)
        {
            return JugadoresError(FaltanDatos);
        }

        var (total, pagina) = await repositorio.JugadoresAsync(filtro, ct).ConfigureAwait(false);
        if (total == 0)
        {
            return JugadoresError(SinDatos);
        }

        static string L(string? valor) => LimpiarAsp.Texto(valor, VarianteLimpiar.I);
        return new JugadoresLegacy(Correcto, total, [.. pagina.Select(j => new JugadorListadoLegacy(
            j.LicenciaJugador, L(j.Nombre), L(j.Apellido1), L(j.Apellido2), L(j.Email),
            j.Ano == filtro.AnioActual && j.Tramitado == "S",
            j.ClubLicencia ?? string.Empty, j.Federacion, L(j.Dni), FormatoVb.Fecha(j.FechaNac), j.Genero ?? string.Empty,
            L(j.Domicilio), L(j.Localidad), L(j.CP), j.Provincia ?? string.Empty))]);
    }

    // ── Precios_Licencias ─────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Tarifas de una federación y año: jugador, técnico y árbitro, con la descripción pasada por la variante B de
    /// <c>limpiar</c>. Sin tarifas de jugador: «001», como hoy. Sin federación (hoy, 500): el «002» que pretendía el ASP.
    /// </summary>
    public async Task<Resultado<PreciosLicenciasLegacy>> PreciosAsync(string fed, string anio, CancellationToken ct)
    {
        if (fed.Length == 0)
        {
            return Resultado<PreciosLicenciasLegacy>.Ok(new(FaltanDatos, []));
        }

        if (!CompeticionLegacy.Numero(fed, out var idFederacion))
        {
            return NoNumero<PreciosLicenciasLegacy>("Fed");
        }

        var jugador = await repositorio.TarifasPorTipoAsync(idFederacion, anio, "J", ct).ConfigureAwait(false);
        if (jugador.Count == 0)
        {
            return Resultado<PreciosLicenciasLegacy>.Ok(new(Fallo, []));
        }

        var tecnico = await repositorio.TarifasPorTipoAsync(idFederacion, anio, "T", ct).ConfigureAwait(false);
        var arbitro = await repositorio.TarifasPorTipoAsync(idFederacion, anio, "A", ct).ConfigureAwait(false);
        static IEnumerable<TarifaPrecioLegacy> Bloque(IEnumerable<TarifaLicenciaFila> filas, string tipo) => filas.Select(t =>
            new TarifaPrecioLegacy(LimpiarAsp.Texto(t.Texto, VarianteLimpiar.B), tipo, t.AnoInicial, t.AnoFinal, FormatoVb.Json(t.Precio)));
        return Resultado<PreciosLicenciasLegacy>.Ok(new(Correcto,
            [.. Bloque(jugador, "Jugador"), .. Bloque(tecnico, "Técnico"), .. Bloque(arbitro, "Árbitro")]));
    }

    // ── Tarifas ───────────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Tarifas de una federación y año en orden de alta, con la descripción tal cual. Un tipo que no es J, T ni A repite
    /// el de la tarifa anterior, como hoy.
    /// </summary>
    public async Task<Resultado<TarifasLicenciaLegacy>> TarifasAsync(string federacion, string anio, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(federacion, out var idFederacion))
        {
            return NoNumero<TarifasLicenciaLegacy>("federacion");
        }

        var filas = await repositorio.TarifasAsync(idFederacion, anio, ct).ConfigureAwait(false);
        var tipo = string.Empty;
        var tarifas = new List<TarifaImporteLegacy>(filas.Count);
        foreach (var t in filas)
        {
            tipo = t.Tipo switch { "J" => "Jugador", "T" => "Técnico", "A" => "Árbitro", _ => tipo };
            tarifas.Add(new TarifaImporteLegacy(t.Texto ?? string.Empty, tipo, t.AnoInicial, t.AnoFinal, FormatoVb.Json(t.Precio)));
        }

        return Resultado<TarifasLicenciaLegacy>.Ok(new(Correcto, tarifas));
    }

    // ── API_NumFEP_Cat ────────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Número territorial y licencia FEP de TODAS las fichas que lo tienen, como hoy (decisión de datos personales
    /// pendiente). Un número territorial que no es un número (hoy, JSON roto): <c>null</c>.
    /// </summary>
    public async Task<IReadOnlyList<NumeroFepLegacy>> NumerosFepAsync(CancellationToken ct)
    {
        var filas = await repositorio.NumerosTerritorialesAsync(ct).ConfigureAwait(false);
        return [.. filas.Select(n => new NumeroFepLegacy(
            long.TryParse(n.NumTerritorial?.Trim(), NumberStyles.Integer, Inv, out var num) ? num : null,
            n.LicenciaJugador, LimpiarAsp.Rtrim(n.Nombre), LimpiarAsp.Rtrim(n.Apellido1), LimpiarAsp.Rtrim(n.Apellido2)))];
    }

    // ── usuarioRegistrado ─────────────────────────────────────────────────────────────────────────────

    private static readonly string[] FormatosFecha = ["d/M/yyyy", "d-M-yyyy", "d.M.yyyy"];

    /// <summary>
    /// Si hay una ficha con ese DNI y esa fecha de nacimiento (dd/mm/aaaa), como hoy. Mismas comprobaciones que el ASP
    /// (los dos primeros y los cuatro últimos caracteres de la fecha, numéricos); una fecha imposible (hoy, 500): «002».
    /// </summary>
    public async Task<UsuarioRegistradoLegacy> UsuarioRegistradoAsync(string dni, string fecha, CancellationToken ct)
    {
        var falso = new UsuarioRegistradoLegacy(FaltanDatos, "false");
        if (dni.Length == 0 || fecha.Length < 2 || !EsNumericoVb(fecha[..2]) || !EsNumericoVb(fecha[^Math.Min(4, fecha.Length)..])
            || !DateTime.TryParseExact(fecha, FormatosFecha, Inv, DateTimeStyles.None, out var nacimiento))
        {
            return falso;
        }

        var existe = await repositorio.ExisteFichaAsync(dni, nacimiento, ct).ConfigureAwait(false);
        return new UsuarioRegistradoLegacy(Correcto, existe ? "true" : "false");
    }

    /// <summary><c>IsNumeric</c> de VBScript (aproximado: número con la configuración es-ES).</summary>
    public static bool EsNumericoVb(string texto) =>
        decimal.TryParse(texto, NumberStyles.Number, Es, out _);
}
