using FEP.Application.Comun;

namespace FEP.Infrastructure.Comun;

/// <summary>Reloj del sistema con conversión a hora peninsular española (incluido el cambio de horario).</summary>
internal sealed class RelojMadrid(TimeProvider tiempo) : IReloj
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public DateTimeOffset AhoraUtc => tiempo.GetUtcNow();

    public DateTimeOffset AhoraMadrid => TimeZoneInfo.ConvertTime(AhoraUtc, Madrid);

    public DateOnly HoyMadrid => DateOnly.FromDateTime(AhoraMadrid.DateTime);
}
