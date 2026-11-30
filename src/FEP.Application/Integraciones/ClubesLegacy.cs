using System.Globalization;
using System.Text.Json.Nodes;
using FEP.Application.Clubes;
using FEP.Application.Comun;
using FEP.Contracts.Legacy;

namespace FEP.Application.Integraciones;

/// <summary>
/// Fachada Legacy de clubes: mismas reglas y misma respuesta que la API antigua (ver docs/api-antigua/clubes.md),
/// incluida la alteración de los textos con <see cref="LimpiarAsp"/>. Los parámetros llegan tal cual del integrador.
/// Las credenciales las comprueba el controlador antes (salvo en Datos_Club, donde va primero el idclub, como en el ASP).
/// </summary>
public sealed class ClubesLegacy(IClubesRepository repositorio, IReloj reloj)
{
    public const string Correcto = "100";
    public const string CredencialesIncorrectas = "001";

    private const string UrlFotos = "https://www.padelfederacion.es/refs/images/Clubes/";
    private const string UrlLogos = "https://padelfederacion.es/Paginas/images/";
    private const VarianteLimpiar B = VarianteLimpiar.B;
    private const VarianteLimpiar C = VarianteLimpiar.C;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static bool NoElegir(string? nombre) => nombre?.Contains("NO ELEGIR", StringComparison.OrdinalIgnoreCase) == true;

    private async Task<Func<string, string>> RenovadoAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var renovaciones = await repositorio.RenovacionesAsync([.. ids.Distinct()], reloj.HoyMadrid.Year, ct).ConfigureAwait(false);
        // Sin fila del año: «N»; con fila: su valor (NULL → «», como la concatenación de VBScript).
        return id => renovaciones.TryGetValue(id.TrimEnd(' '), out var valor) ? valor ?? string.Empty : "N";
    }

    // ── Clubes_Fed ────────────────────────────────────────────────────────────────────────────────────

    public static ClubesFedLegacy FedSinDatos(string estado) => new(estado, null, []);

    public async Task<Resultado<ClubesFedLegacy>> FedAsync(
        string? fed, string? busqueda, string? limit, string? page, string? orderBy, string? orderDirection, CancellationToken ct)
    {
        var f = LimpiarAsp.Texto(fed, B);
        if (f.Length == 0)
        {
            return Resultado<ClubesFedLegacy>.Ok(FedSinDatos("002"));
        }

        if (!int.TryParse(f, NumberStyles.Integer, Inv, out var idFederacion))
        {
            return Resultado<ClubesFedLegacy>.Invalido("Fed", "Fed debe ser un número.");
        }

        if (!Entero(LimpiarAsp.Texto(limit, B), 1000, out var limite) || limite < 1)
        {
            return Resultado<ClubesFedLegacy>.Invalido("limit", "limit debe ser un número mayor que 0.");
        }

        if (!Entero(LimpiarAsp.Texto(page, B), 1, out var pagina) || pagina < 1)
        {
            return Resultado<ClubesFedLegacy>.Invalido("page", "page debe ser un número mayor que 0.");
        }

        var orden = LimpiarAsp.Texto(orderBy, B) switch
        {
            "PROVINCIA" => OrdenClubesLegacy.Provincia,
            "DIRECCION" => OrdenClubesLegacy.Direccion,
            "EMAIL" => OrdenClubesLegacy.Email,
            "TELEFONO" => OrdenClubesLegacy.Telefono,
            _ => OrdenClubesLegacy.Nombre,
        };
        var descendente = LimpiarAsp.Texto(orderDirection, B) == "DESC";
        var texto = LimpiarAsp.Texto(busqueda, B);

        var filas = await repositorio.PorFederacionLegacyAsync(idFederacion, texto.Length == 0 ? null : texto, orden, descendente, ct)
            .ConfigureAwait(false);
        if (filas.Count == 0)
        {
            return Resultado<ClubesFedLegacy>.Ok(FedSinDatos("003"));
        }

        // Paginación de ADO: salta (page-1)*limit filas contando las «NO ELEGIR» y escribe hasta limit válidas.
        var total = filas.Count(c => !NoElegir(c.Club));
        var paginaFilas = filas.Skip((pagina - 1) * limite).Where(c => !NoElegir(c.Club)).Take(limite).ToList();
        var renovado = await RenovadoAsync(paginaFilas.Select(c => c.IdClub), ct).ConfigureAwait(false);

        return Resultado<ClubesFedLegacy>.Ok(new ClubesFedLegacy(
            Correcto,
            total.ToString(Inv),
            [.. paginaFilas.Select(c => new ClubFedLegacy(
                LimpiarAsp.Rtrim(c.IdClub),
                LimpiarAsp.Texto(c.Club, B),
                LimpiarAsp.Texto(c.Provincia, B),
                LimpiarAsp.Texto(c.Localidad, B),
                LimpiarAsp.Texto(c.Direccion, B),
                LimpiarAsp.Texto(c.Email, B),
                LimpiarAsp.Texto(c.CP?.TrimEnd(' '), B),
                LimpiarAsp.Rtrim(c.Latitud),
                LimpiarAsp.Rtrim(c.Longitud),
                LimpiarAsp.Texto(c.Telefono?.TrimEnd(' '), B),
                LimpiarAsp.Texto(c.Web, B),
                renovado(c.IdClub)))]));
    }

    // ── Clubes_Listado ────────────────────────────────────────────────────────────────────────────────

    public static ClubesListadoLegacy ListadoSinDatos(string estado) => new(estado, []);

    public async Task<Resultado<ClubesListadoLegacy>> ListadoAsync(string? provincia, string? localidad, CancellationToken ct)
    {
        if (!Entero(LimpiarAsp.Texto(provincia, B), 0, out var idProvincia))
        {
            return Resultado<ClubesListadoLegacy>.Invalido(nameof(provincia), "La provincia debe ser un número.");
        }

        var loc = LimpiarAsp.Texto(localidad, B);
        var filas = await repositorio.ListadoLegacyAsync(idProvincia > 0 ? idProvincia : null, loc.Length == 0 ? null : loc, ct)
            .ConfigureAwait(false);
        var renovado = await RenovadoAsync(filas.Select(c => c.IdClub), ct).ConfigureAwait(false);

        // Como en el ASP, con éxito «resultado» va vacío (el código nunca asigna el 100).
        return Resultado<ClubesListadoLegacy>.Ok(new ClubesListadoLegacy(
            string.Empty,
            [.. filas.Select(c => new ClubListadoLegacy(
                LimpiarAsp.Rtrim(c.IdClub),
                LimpiarAsp.Texto(c.Club, B),
                LimpiarAsp.Texto(c.IdProvincia?.ToString(Inv), B),
                LimpiarAsp.Texto(c.Localidad, B),
                LimpiarAsp.Texto(c.Direccion, B),
                LimpiarAsp.Texto(c.Email, B),
                LimpiarAsp.Texto(c.CP?.TrimEnd(' '), B),
                LimpiarAsp.Texto(c.Telefono?.TrimEnd(' '), B),
                LimpiarAsp.Texto(c.Web, B),
                renovado(c.IdClub)))]));
    }

    // ── Clubes_Cercanos ───────────────────────────────────────────────────────────────────────────────

    public static ClubesCercanosLegacy CercanosSinDatos(string estado) => new(estado, []);

    public async Task<Resultado<ClubesCercanosLegacy>> CercanosAsync(string? latitud, string? longitud, string? radio, CancellationToken ct)
    {
        var lat = LimpiarAsp.Texto(latitud, C);
        var lon = LimpiarAsp.Texto(longitud, C);
        var rad = LimpiarAsp.Texto(radio, C);

        // El ASP sobrescribe el estado en este orden: gana el último parámetro que falte.
        var falta = rad.Length == 0 ? "004" : lon.Length == 0 ? "003" : lat.Length == 0 ? "002" : null;
        if (falta is not null)
        {
            return Resultado<ClubesCercanosLegacy>.Ok(CercanosSinDatos(falta));
        }

        if (!Decimal(lat, out var la) || !Decimal(lon, out var lo) || !Decimal(rad, out var ra))
        {
            return Resultado<ClubesCercanosLegacy>.Invalido("Latitud", "Latitud, Longitud y Radio deben ser números con punto decimal.");
        }

        var filas = await repositorio.CercanosAsync(la, lo, ra, soloActivos: false, ct).ConfigureAwait(false);
        if (filas.Count == 0)
        {
            return Resultado<ClubesCercanosLegacy>.Ok(CercanosSinDatos("048"));
        }

        return Resultado<ClubesCercanosLegacy>.Ok(new ClubesCercanosLegacy(
            Correcto,
            [.. filas.Select(c => new ClubCercanoLegacy(
                LimpiarAsp.Rtrim(c.IdClub),
                LimpiarAsp.Texto(c.Club, C),
                LimpiarAsp.Rtrim(c.Provincia),
                LimpiarAsp.Texto(c.Localidad, C),
                LimpiarAsp.Texto(c.CP, C),
                LimpiarAsp.Rtrim(c.Latitud),
                LimpiarAsp.Rtrim(c.Longitud),
                decimal.Parse(c.Distancia.ToString("0.0", Inv), Inv),
                LimpiarAsp.Texto(c.Direccion, C),
                LimpiarAsp.Texto(c.Telefono, C),
                LimpiarAsp.Texto(c.Web, C)))]));
    }

    // ── Clubes_Localidades ────────────────────────────────────────────────────────────────────────────

    public static LocalidadesLegacy LocalidadesSinDatos(string estado) => new(estado, []);

    public async Task<Resultado<LocalidadesLegacy>> LocalidadesAsync(string? provincia, CancellationToken ct)
    {
        var p = LimpiarAsp.Texto(provincia, B);
        if (p.Length == 0)
        {
            return Resultado<LocalidadesLegacy>.Ok(LocalidadesSinDatos("002"));
        }

        if (!int.TryParse(p, NumberStyles.Integer, Inv, out var idProvincia))
        {
            return Resultado<LocalidadesLegacy>.Invalido(nameof(provincia), "La provincia debe ser un número.");
        }

        var localidades = await repositorio.LocalidadesAsync(idProvincia, soloActivos: false, ct).ConfigureAwait(false);
        return Resultado<LocalidadesLegacy>.Ok(new LocalidadesLegacy(Correcto, [.. localidades.Select(l => new LocalidadLegacy(LimpiarAsp.Rtrim(l)))]));
    }

    // ── Datos_Club ────────────────────────────────────────────────────────────────────────────────────

    public static DatosClubLegacy DatosClubSinDatos(string estado) => new(estado, Array.Empty<object>());

    /// <summary><c>idclub</c> ya limpio (variante D); vacío → 002 (antes de comprobar credenciales).</summary>
    public static string IdClubLimpio(string? idclub) => LimpiarAsp.Texto(idclub, VarianteLimpiar.D);

    public async Task<DatosClubLegacy> DatosClubAsync(string idClubLimpio, CancellationToken ct)
    {
        var (club, fotos) = await repositorio.DetalleAsync(idClubLimpio, ct).ConfigureAwait(false);
        if (club is null)
        {
            return DatosClubSinDatos("008");
        }

        var email2 = club.Email is not null && club.EmailFiscal is not null && string.Equals(club.Email, club.EmailFiscal, StringComparison.Ordinal)
            ? string.Empty
            : LimpiarAsp.Rtrim(club.EmailFiscal);
        var logo = club.Logo is null or "" or "1" or "0" ? string.Empty : UrlLogos + club.Logo;

        return new DatosClubLegacy(Correcto, new ClubDatosLegacy(
            idClubLimpio,
            LimpiarAsp.Rtrim(club.Club),
            LimpiarAsp.Rtrim(club.Direccion),
            LimpiarAsp.Rtrim(club.Provincia),
            LimpiarAsp.Rtrim(club.Localidad),
            LimpiarAsp.Rtrim(club.CP),
            Numero(club.Longitud),
            Numero(club.Latitud),
            LimpiarAsp.Rtrim(club.Telefono),
            LimpiarAsp.Rtrim(club.Telefono2),
            LimpiarAsp.Rtrim(club.Web),
            LimpiarAsp.Rtrim(club.Email),
            email2,
            [
                new("Pistas Cubiertas Muro", club.PistasCubMuro),
                new("Pistas Descubiertas Muro", club.PistasDesMuro),
                new("Pistas Cubiertas Cristal", club.PistasCubCristal),
                new("Pistas Descubiertas Cristal", club.PistasDesCristal),
                new("Pistas Individuales", club.PistasInd),
            ],
            club.Clases == "S",
            club.TPV == "S",
            club.ReservaWeb == "S",
            club.ReservaSMS == "S",
            club.ReservaTelf == "S",
            club.OrganizaPartidos == "S",
            [.. fotos.Select(f => UrlFotos + f)],
            logo));
    }

    // ── Utilidades ────────────────────────────────────────────────────────────────────────────────────

    /// <summary>Entero con valor por defecto si está vacío (como los <c>if x="" then x=…</c> del ASP).</summary>
    private static bool Entero(string texto, int porDefecto, out int valor)
    {
        if (texto.Length == 0)
        {
            valor = porDefecto;
            return true;
        }

        return int.TryParse(texto, NumberStyles.Integer, Inv, out valor);
    }

    private static bool Decimal(string texto, out double valor) =>
        double.TryParse(texto, NumberStyles.Float, Inv, out valor);

    /// <summary>Coordenada como número JSON: el texto de la BD tal cual, o 0 si está vacío o no es un número.</summary>
    private static JsonNode Numero(string? texto)
    {
        var limpio = LimpiarAsp.Rtrim(texto);
        return decimal.TryParse(limpio, NumberStyles.Float, Inv, out var valor) ? JsonValue.Create(valor) : JsonValue.Create(0);
    }
}
