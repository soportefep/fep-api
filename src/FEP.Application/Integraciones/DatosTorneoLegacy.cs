using System.Globalization;
using System.Text;
using FEP.Application.Comun;
using FEP.Application.Competicion;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de Datos_Torneo: la ficha completa de un torneo con la MISMA respuesta que la API antigua (ver
/// docs/api-antigua/competicion.md), incluidas sus rarezas (textos con <c>limpiar</c> variante C, descripciones de
/// cuadro heredadas del anterior, el «escapado» que se come dígitos, nombres de campo cruzados). Lo que el ASP calculaba
/// con ~10 consultas por cuadro llega aquí agrupado del repositorio.
/// </summary>
public sealed class DatosTorneoLegacy(IDatosTorneoRepository repositorio)
{
    public const string Correcto = "100";
    public const string NoExiste = "009";

    /// <summary>Federación cuyas credenciales no reciben <c>InfoAdicional</c> (regla fija del ASP).</summary>
    public const int FederacionSinInfoAdicional = 14;

    private const string UrlCartel = "https://padelfederacion.es/Paginas/Torneos/";
    private const string UrlDocumentos = "https://www.padelfederacion.es/Paginas/Torneos/";
    private const VarianteLimpiar C = VarianteLimpiar.C;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static RespuestaDatosTorneoLegacy Error(string estado) => new(estado, []);

    /// <summary>Ficha del torneo. <paramref name="id"/> ya viene limpio y no vacío.</summary>
    public async Task<Resultado<RespuestaDatosTorneoLegacy>> FichaAsync(string id, int federacionCredenciales, CancellationToken ct)
    {
        if (!CompeticionLegacy.Numero(id, out var idPrueba))
        {
            return Resultado<RespuestaDatosTorneoLegacy>.Invalido("IdTorneo", "IdTorneo debe ser un número.");
        }

        if (await repositorio.TorneoAsync(idPrueba, ct).ConfigureAwait(false) is not { } t)
        {
            return Resultado<RespuestaDatosTorneoLegacy>.Ok(new(NoExiste, []));
        }

        var anio = t.Anio?.ToString(Inv) ?? string.Empty;
        var sinClub = string.IsNullOrEmpty(t.Club);
        var equipos = t.TipoTorneo?.TrimEnd(' ') == "EQUIPOS";
        var observacionesNulas = t.TextoInfoObservaciones is null;

        var cuadros = await CuadrosAsync(idPrueba, ct).ConfigureAwait(false);
        var categorias = await CategoriasAsync(idPrueba, t.Liga, ct).ConfigureAwait(false);
        var jueces = await repositorio.JuecesAsync(idPrueba, ct).ConfigureAwait(false);
        var documentos = await repositorio.DocumentosAsync(idPrueba, ct).ConfigureAwait(false);

        var ficha = new FichaTorneoLegacy(
            t.IdPrueba,
            t.IdFederacion,
            LimpiarAsp.Texto(t.Torneo, C),
            LimpiarAsp.Texto(t.Club, C),
            sinClub ? "null" : t.IdClub ?? string.Empty,
            LimpiarAsp.Texto(sinClub ? "null" : t.Direccion, C),
            t.Provincia ?? string.Empty,
            LimpiarAsp.Texto(sinClub ? "null" : t.Web, C),
            FormatoVb.FechaCorta(t.FechaInicio),
            FormatoVb.FechaCorta(t.FechaFin),
            FormatoVb.FechaHoraCorta(equipos ? t.FechaPreInscripcion : t.FechaInscripcion),
            equipos ? FormatoVb.FechaHoraCorta(t.FechaInscripcion) : null,
            LimpiarAsp.Rtrim(t.Ciudad),
            LimpiarAsp.Rtrim(t.Latitud),
            LimpiarAsp.Rtrim(t.Longitud),
            LimpiarAsp.Texto(t.TipoTorneo, C),
            LimpiarAsp.Texto(t.ModalidadTorneo, C),
            UrlCartel + anio + "/" + t.FotoCartel,
            t.PagoTpv == "S" ? "SI" : "NO",
            t.Wildcard == "S" ? "SI" : "NO",
            t.NumCoach ?? 0,
            federacionCredenciales != FederacionSinInfoAdicional && t.InfoAdicional is not null ? Limpia2(Escape(t.InfoAdicional)) : null,
            t.InfoInscripcion is null ? string.Empty : Limpia2(Escape(t.InfoInscripcion)),
            observacionesNulas ? string.Empty : Limpia2(Escape(t.TextoInfoObservaciones!)),
            // El ASP mira si es NULL «Observaciones» para decidir si escribe «Imagen» y «Seguridad».
            observacionesNulas || t.TextoInfoImagen is null ? string.Empty : Limpia2(Escape(t.TextoInfoImagen)),
            observacionesNulas || t.TextoInfoSeguridad is null ? string.Empty : Limpia2(Escape(t.TextoInfoSeguridad)),
            cuadros,
            categorias,
            [.. jueces.Select(j => new JuezLegacy(LimpiarAsp.Texto(j.NombreCompleto, C), LimpiarAsp.Texto(j.Movil, C), LimpiarAsp.Texto(j.Tipo, C)))],
            [.. documentos.Select(d => new DocumentoLegacy(LimpiarAsp.Rtrim(d.Link), UrlDocumentos + anio + "/" + d.Archivo))]);

        return Resultado<RespuestaDatosTorneoLegacy>.Ok(new(Correcto, [ficha]));
    }

    // ── Cuadros ───────────────────────────────────────────────────────────────────────────────────────

    private async Task<IReadOnlyList<CuadroDatosTorneoLegacy>?> CuadrosAsync(int idPrueba, CancellationToken ct)
    {
        var (grupos, cuadros) = await repositorio.CuadrosAsync(idPrueba, ct).ConfigureAwait(false);
        if (grupos.Count == 0)
        {
            return null;   // «"CategoriasCuadro": null»
        }

        var desgloses = await repositorio.DesglosesAsync(idPrueba, ct).ConfigureAwait(false);
        var lista = new List<CuadroDatosTorneoLegacy>();

        // Variable del ASP que no se reinicia: un cuadro sin descripción propia hereda la del anterior.
        string? descripcion = string.Empty;
        foreach (var grupo in grupos)
        {
            foreach (var c in cuadros.Where(c => c.Genero == grupo.Genero && c.Cat == grupo.Cat))
            {
                descripcion = ReglasDatosTorneo.Descripcion(descripcion, c);
                if (!ReglasDatosTorneo.Visible(c, desgloses.GetValueOrDefault((ReglasDatosTorneo.Clave(c.Genero), ReglasDatosTorneo.Clave(c.Cat)))))
                {
                    continue;
                }

                var catInscripcion = !c.HayInscripciones ? c.Cat
                    : c.CatLigaInscripcion is null or 0 ? c.CategoriaInscripcion
                    : c.CategoriaLiga ?? "null";
                var cuadro = LimpiarAsp.Texto(c.Cuadro, C) is var limpio && limpio.StartsWith("GRU", StringComparison.Ordinal)
                    ? LimpiarAsp.Rtrim(c.Cuadro)
                    : limpio;

                lista.Add(new CuadroDatosTorneoLegacy(
                    LimpiarAsp.Texto(catInscripcion, C), c.Genero ?? string.Empty, LimpiarAsp.Texto(grupo.Cat, C), c.Nivel, cuadro,
                    descripcion ?? string.Empty, c.NumParejas, c.Tamano));
            }
        }

        return lista;
    }

    // ── Categorías de inscripción ─────────────────────────────────────────────────────────────────────

    private async Task<IReadOnlyList<CategoriaInscripcionLegacy>> CategoriasAsync(int idPrueba, string? ligaTorneo, CancellationToken ct)
    {
        // Torneo normal sin inscripciones en categorías de liga → desglose; con ellas → esas categorías de liga;
        // torneo de liga (Liga distinto de «N», también NULL) → sus categorías de liga.
        bool liga;
        IReadOnlyList<CategoriaInscripcionFila> filas;
        if (ligaTorneo == "N")
        {
            liga = await repositorio.HayInscripcionesDeLigaAsync(idPrueba, ct).ConfigureAwait(false);
            filas = liga
                ? await repositorio.CategoriasLigaInscritasAsync(idPrueba, ct).ConfigureAwait(false)
                : await repositorio.CategoriasDesgloseAsync(idPrueba, ct).ConfigureAwait(false);
        }
        else
        {
            liga = true;
            filas = await repositorio.CategoriasLigaAsync(idPrueba, ct).ConfigureAwait(false);
        }

        return [.. filas.Select(f =>
        {
            var categoria = LimpiarAsp.Rtrim(f.Categoria);
            var sufijo = liga ? string.Empty : f.Genero switch { "M" => " MASCULINO", "F" => " FEMENINO", "X" => " MIXTO", _ => string.Empty };
            return new CategoriaInscripcionLegacy(
                liga ? f.IdCat?.ToString(Inv) ?? string.Empty : categoria,
                f.Genero ?? string.Empty,
                categoria + sufijo,
                FormatoVb.Json(f.Cuota),
                f.Renovado != "S",
                f.AnoMin,
                f.AnoMax,
                f.RankingIni,
                f.RankingFin,
                Sunpad(f.SunpadMin),
                Sunpad(f.SunpadMax),
                Territorio(f.ResidenciaAutonomia, f.ResidenciaAutonomiaNombre),
                Territorio(f.ClubAutonomia, f.ClubAutonomiaNombre),
                Territorio(f.ResidenciaProvincia, f.ResidenciaProvinciaNombre),
                Territorio(f.ClubProvincia, f.ClubProvinciaNombre),
                f.Comunitarios != "N",
                f.Extranjeros != "N",
                f.Residentes != "N",
                f.Residentes != "N");   // «puedeInscribirse» es una copia de «Residentes», como hoy
        })];
    }

    /// <summary><c>Replace(FormatNumber(x, 2), ",", ".")</c>: dos decimales con punto (sin separador de miles: SUPUESTO).</summary>
    private static decimal? Sunpad(decimal? valor) =>
        valor is { } v ? decimal.Round(v, 2, MidpointRounding.AwayFromZero) + 0.00m : null;

    /// <summary>Id 0 → «»; si no, el nombre (id NULL o inexistente: hoy, error 500; aquí, «»).</summary>
    private static string Territorio(int? id, string? nombre) => id is 0 or null ? string.Empty : nombre ?? string.Empty;

    // ── escape() + limpia2() del ASP ──────────────────────────────────────────────────────────────────

    /// <summary>
    /// <c>escape()</c> de Datos_Torneo.asp (oculta la de VBScript): cambia cada carácter de control, <c>"</c> y <c>\</c>
    /// por su código en dos cifras hexadecimales (CR → «0D», LF → «0A», <c>"</c> → «22»…).
    /// </summary>
    public static string Escape(string valor)
    {
        var sb = new StringBuilder(valor.Length);
        foreach (var c in valor)
        {
            if (c <= '\u001F' || c == '"' || c == '\\')
            {
                sb.Append(((int)c).ToString("X2", Inv));
            }
            else
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// <c>limpia2()</c>: quita «0D0A09», «09» y «0D0A» y cambia «22» por «'». Como no distingue un código de unos dígitos
    /// del texto, también altera números reales («2009» → «20», «2022» → «20'»), igual que hoy.
    /// </summary>
    public static string Limpia2(string valor) =>
        valor.Replace("0D0A09", "", StringComparison.Ordinal)
            .Replace("09", "", StringComparison.Ordinal)
            .Replace("22", "'", StringComparison.Ordinal)
            .Replace("0D0A", "", StringComparison.Ordinal);
}
