namespace FEP.Application.Comun;

/// <summary>Normalización de textos leídos de columnas <c>char</c>/<c>varchar</c> de la BD heredada.</summary>
public static class Texto
{
    /// <summary>Recorta espacios (las columnas <c>char</c> vienen rellenas, como hacía <c>rtrim()</c> en ASP); vacío → <c>null</c>.</summary>
    public static string? Limpio(string? valor)
    {
        var recortado = valor?.Trim();
        return string.IsNullOrEmpty(recortado) ? null : recortado;
    }

    /// <summary>Como <see cref="Limpio"/> pero nunca devuelve <c>null</c> (vacío → cadena vacía).</summary>
    public static string Requerido(string? valor) => valor?.Trim() ?? string.Empty;

    /// <summary>
    /// Si los dos son el mismo DNI o NIE: sin mirar mayúsculas, espacios, guiones, puntos ni los ceros de delante del número
    /// (en la FEP hay fichas con ellos y sin ellos). Un documento vacío no es igual a ninguno.
    /// </summary>
    public static bool MismoDni(string? uno, string? otro) =>
        ClaveDni(uno) is { Length: > 0 } clave && string.Equals(clave, ClaveDni(otro), StringComparison.Ordinal);

    private static string ClaveDni(string? valor)
    {
        var limpio = new string([.. (valor ?? "").Where(char.IsLetterOrDigit)]).ToUpperInvariant().TrimStart('0');
        // NIE: los ceros van detrás de la X, la Y o la Z.
        return limpio.Length > 1 && limpio[0] is 'X' or 'Y' or 'Z' ? limpio[0] + limpio[1..].TrimStart('0') : limpio;
    }
}
