using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FEP.Application.Competicion;

/// <summary>
/// Firma HMAC_SHA256_V1 de Redsys (la de redsys/include/dvim_apiRedsys_VB.asp de la web antigua): la clave del comercio
/// (base64) cifra con 3DES-CBC (IV a ceros, relleno de ceros) el número de pedido, y con esa clave derivada se calcula el
/// HMAC-SHA256 de los parámetros en base64. Redsys devuelve los parámetros y la firma en base64 «URL» (<c>-</c> y <c>_</c>).
/// </summary>
public static class FirmaRedsys
{
    /// <summary>Versión de firma que se manda a Redsys.</summary>
    public const string Version = "HMAC_SHA256_V1";

    /// <summary>Parámetros (JSON) en base64, como los espera Redsys en <c>Ds_MerchantParameters</c>.</summary>
    public static string Parametros(IReadOnlyDictionary<string, string> valores) =>
        Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(valores));

    /// <summary>Firma de unos parámetros (base64) para ese pedido con la clave del comercio (base64).</summary>
    public static string Firmar(string clave, string pedido, string parametros) =>
        Convert.ToBase64String(Hmac(clave, pedido, parametros));

    /// <summary>
    /// Comprueba la firma de una respuesta de Redsys (notificación o vuelta a la web) y devuelve sus parámetros; <c>null</c>
    /// si falta algo, no se puede leer o la firma no es la de este comercio.
    /// </summary>
    public static IReadOnlyDictionary<string, string>? Verificar(string? clave, string? version, string? parametros, string? firma)
    {
        if (string.IsNullOrWhiteSpace(clave) || string.IsNullOrWhiteSpace(parametros) || string.IsNullOrWhiteSpace(firma)
            || (!string.IsNullOrWhiteSpace(version) && !string.Equals(version.Trim(), Version, StringComparison.Ordinal))
            || parametros.Length > 8_000 || firma.Length > 200)
        {
            return null;
        }

        var valores = Leer(parametros.Trim());
        if (valores is null || Valor(valores, "Ds_Order") is not { Length: > 0 } pedido)
        {
            return null;
        }

        byte[] esperada;
        try
        {
            esperada = Hmac(clave, pedido, parametros.Trim());
        }
        catch (Exception e) when (e is FormatException or CryptographicException)
        {
            return null;   // clave mal configurada: nada se da por pagado
        }

        var recibida = DesdeBase64Url(firma.Trim());
        return recibida is not null && CryptographicOperations.FixedTimeEquals(esperada, recibida) ? valores : null;
    }

    /// <summary>Un valor de los parámetros de Redsys, sin distinguir mayúsculas en el nombre (Redsys usa Ds_Order o DS_ORDER).</summary>
    public static string? Valor(IReadOnlyDictionary<string, string> valores, string nombre) =>
        valores.FirstOrDefault(kv => string.Equals(kv.Key, nombre, StringComparison.OrdinalIgnoreCase)).Value is { } v
            ? Uri.UnescapeDataString(v).Trim()
            : null;

    /// <summary>Código de respuesta de Redsys de un pago autorizado (de 0000 a 0099).</summary>
    public static bool Autorizado(string? respuesta) =>
        int.TryParse(respuesta, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n is >= 0 and <= 99;

    private static byte[] Hmac(string clave, string pedido, string parametros)
    {
        var claveComercio = Convert.FromBase64String(clave.Trim());
        var datos = Encoding.UTF8.GetBytes(pedido);
        // 3DES es lo que exige Redsys para derivar la clave de cada pedido; no se usa para proteger datos.
#pragma warning disable CA5350
        using var tdes = TripleDES.Create();
#pragma warning restore CA5350
        tdes.Key = claveComercio;
        var derivada = tdes.EncryptCbc(datos, new byte[8], PaddingMode.Zeros);
        return HMACSHA256.HashData(derivada, Encoding.UTF8.GetBytes(parametros));
    }

    private static Dictionary<string, string>? Leer(string parametros)
    {
        if (DesdeBase64Url(parametros) is not { } json)
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                d[p.Name] = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() ?? "" : p.Value.GetRawText();
            }
            return d;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Base64 normal o «URL» (con o sin el relleno «=»).</summary>
    private static byte[]? DesdeBase64Url(string texto)
    {
        var b = texto.Replace('-', '+').Replace('_', '/').TrimEnd('=');
        b = b.PadRight(b.Length + ((4 - (b.Length % 4)) % 4), '=');
        try
        {
            return Convert.FromBase64String(b);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
