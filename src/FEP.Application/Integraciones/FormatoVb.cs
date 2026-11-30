using System.Globalization;

namespace FEP.Application.Integraciones;

/// <summary>
/// Cómo escribe VBScript fechas y números al concatenarlos en texto, solo para la fachada Legacy.
/// </summary>
/// <remarks>
/// SUPUESTO: configuración regional española en el servidor de la API antigua (fecha corta <c>dd/MM/yyyy</c>, hora
/// <c>H:mm:ss</c>, coma decimal). Se confirmará con la comparación en sombra (tools/comparar-api.ps1) antes de desviar
/// tráfico; si el servidor usa otra, solo cambia esta clase.
/// </remarks>
public static class FormatoVb
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary><c>CStr(fecha)</c>: fecha corta y, si tiene hora, la hora larga. <c>NULL</c> → «».</summary>
    public static string Fecha(DateTime? valor) => valor switch
    {
        null => string.Empty,
        { TimeOfDay.Ticks: 0 } f => f.ToString("dd/MM/yyyy", Es),
        { } f => f.ToString("dd/MM/yyyy H:mm:ss", Es),
    };

    /// <summary><c>FormatDateTime(fecha, 2)</c>: solo la fecha corta. <c>NULL</c> → «».</summary>
    public static string FechaCorta(DateTime? valor) => valor?.ToString("dd/MM/yyyy", Es) ?? string.Empty;

    /// <summary><c>FormatDateTime(f, 2) &amp; " " &amp; FormatDateTime(f, 4)</c>: fecha corta y hora corta (<c>HH:mm</c>). <c>NULL</c> → «».</summary>
    public static string FechaHoraCorta(DateTime? valor) => valor?.ToString("dd/MM/yyyy HH:mm", Es) ?? string.Empty;

    /// <summary><c>CStr(número)</c>: sin separador de miles y con coma decimal. <c>NULL</c> → «».</summary>
    public static string Numero(decimal? valor) =>
        valor is { } v ? v.ToString("0.############", Es) : string.Empty;

    /// <summary><c>FormatNumber(número, 0)</c> escrito como número JSON (redondeo «hacia fuera» en las mitades).</summary>
    public static double? SinDecimales(decimal? valor) =>
        valor is { } v ? (double)Math.Round(v, 0, MidpointRounding.AwayFromZero) : null;

    /// <summary>Número escrito tal cual en el JSON (VBScript no escribía ceros a la derecha: 12,00 → 12).</summary>
    public static double? Json(decimal? valor) => valor is { } v ? (double)v : null;

    /// <summary>Abreviatura del mes como en RankingHistorial («Ene» … «Dic»).</summary>
    public static string Mes(int mes) => mes switch
    {
        1 => "Ene", 2 => "Feb", 3 => "Mar", 4 => "Abr", 5 => "May", 6 => "Jun",
        7 => "Jul", 8 => "Ago", 9 => "Sep", 10 => "Oct", 11 => "Nov", 12 => "Dic",
        _ => throw new ArgumentOutOfRangeException(nameof(mes)),
    };
}
