using System.Text.RegularExpressions;

namespace FEP.Application.Competicion;

/// <summary>
/// Torneo cancelado. La BD no tiene una marca para eso: comunicación lo escribe en el nombre («📢CANCELADO ❌ …»,
/// «TYC 1 (cancelado)»), y con el plazo abierto se habría podido inscribir y pagar. En un torneo cancelado no se admiten
/// altas ni pagos nuevos; sí se puede eliminar lo inscrito y se da por bueno lo que el banco ya ha cobrado.
/// </summary>
internal static partial class TorneoCancelado
{
    /// <summary>Motivo que devuelve la API.</summary>
    internal const string Motivo = "cancelado";

    internal const string SinInscripciones = "Este torneo se ha cancelado: no admite inscripciones.";

    internal const string SinPagos = "Este torneo se ha cancelado: no admite pagos. Si ya has pagado, ponte en contacto con la federación.";

    /// <summary>Aunque se llegara a sortear: no se ha jugado, así que nadie ha participado (decidido el 29/12/2026).</summary>
    internal const string SinCertificado = "Este torneo se ha cancelado: no hay certificado de participación.";

    /// <summary>Si el nombre del torneo dice que está cancelado.</summary>
    internal static bool Es(string? nombre) => nombre is not null && Cancelado().IsMatch(nombre);

    [GeneratedRegex(@"\bcancelad[oa]s?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Cancelado();
}
