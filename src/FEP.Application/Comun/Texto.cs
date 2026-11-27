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
}
