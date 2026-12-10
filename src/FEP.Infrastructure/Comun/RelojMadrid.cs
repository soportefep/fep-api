using FEP.Application.Comun;

namespace FEP.Infrastructure.Comun;

/// <summary>Reloj del sistema con conversión a hora peninsular española (incluido el cambio de horario).</summary>
internal sealed class RelojMadrid(TimeProvider tiempo) : IReloj
{
    private static readonly TimeZoneInfo Madrid = ZonaMadrid();

    /// <summary>
    /// Hora de Madrid. El nombre IANA («Europe/Madrid») solo funciona en Windows si el sistema trae ICU; el servidor de
    /// producción (Windows Server con IIS) no lo trae y la API respondía 500 en todo lo que usa el reloj (por ejemplo
    /// <c>/competicion/torneos?inscripcion=abierta</c>). Entonces se usa el nombre de Windows («Romance Standard Time»),
    /// que tiene las mismas reglas de horario de verano.
    /// </summary>
    internal static TimeZoneInfo ZonaMadrid() =>
        TimeZoneInfo.TryFindSystemTimeZoneById("Europe/Madrid", out var iana) ? iana
        : TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time");

    public DateTimeOffset AhoraUtc => tiempo.GetUtcNow();

    public DateTimeOffset AhoraMadrid => TimeZoneInfo.ConvertTime(AhoraUtc, Madrid);

    public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
}
